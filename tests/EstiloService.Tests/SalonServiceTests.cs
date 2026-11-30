using EstiloService.Contracts;
using EstiloService.Data;
using EstiloService.Services;

namespace EstiloService.Tests;

public sealed class SalonFixture : IDisposable
{
    public SalonFixture()
    {
        Directory = Path.Combine(Path.GetTempPath(), "estilo-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        Db = new Database(Path.Combine(Directory, "estilo.db"));
        Db.Initialize();
        Now = new DateTime(2026, 11, 30, 12, 0, 0);
        Salon = new SalonService(Db, () => Now);
    }

    public string Directory { get; }
    public Database Db { get; }
    public DateTime Now { get; set; }
    public SalonService Salon { get; }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { System.IO.Directory.Delete(Directory, true); } catch { }
    }
}

public sealed class SalonServiceTests : IDisposable
{
    private readonly SalonFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Semilla_TieneEmpleadosServiciosYProductos()
    {
        Assert.NotEmpty(_f.Salon.Employees());
        Assert.NotEmpty(_f.Salon.Services());
        Assert.NotEmpty(_f.Salon.Products());
    }

    [Fact]
    public void Venta_CalculaTotalYComision()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        var product = _f.Salon.Products().First(p => p.Name == "Cera para cabello");

        var sale = _f.Salon.CreateSale(new SaleRequest(
            1, "Cliente", "efectivo", null,
            [new SaleLineRequest("servicio", service.Id, 1),
             new SaleLineRequest("producto", product.Id, 1)]));

        Assert.Equal(service.PriceCents + product.PriceCents, sale.TotalCents);
        Assert.Equal(6000 + 1800, sale.CommissionCents);
        Assert.StartsWith("E-", sale.Folio);
        Assert.Equal(2, sale.Lines.Count);
    }

    [Fact]
    public void Venta_DescuentaStock()
    {
        var product = _f.Salon.Products().First(p => p.Name == "Shampoo");
        var before = product.Stock;

        _f.Salon.CreateSale(new SaleRequest(
            2, "", "tarjeta", null, [new SaleLineRequest("producto", product.Id, 2)]));

        var after = _f.Salon.Products().First(p => p.Id == product.Id);
        Assert.Equal(before - 2, after.Stock);
    }

    [Fact]
    public void Venta_SinStock_NoGuardaNada()
    {
        var product = _f.Salon.Products().First(p => p.Name == "Aceite para barba");
        var before = product.Stock;
        var salesBefore = _f.Salon.Sales("2026-11-30").Count;

        Assert.Throws<ValidationException>(() => _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("producto", product.Id, before + 1)])));

        Assert.Equal(salesBefore, _f.Salon.Sales("2026-11-30").Count);
        Assert.Equal(before, _f.Salon.Products().First(p => p.Id == product.Id).Stock);
    }

    [Fact]
    public void Venta_ConMetodoInvalido_NoGuarda()
    {
        var service = _f.Salon.Services().First();

        Assert.Throws<ValidationException>(() => _f.Salon.CreateSale(new SaleRequest(
            1, "", "bitcoin", null, [new SaleLineRequest("servicio", service.Id, 1)])));
    }

    [Fact]
    public void Turno_AlCobrar_QuedaAtendido()
    {
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-11-30T13:00", ""));

        _f.Salon.CreateSale(new SaleRequest(
            1, "Ana", "efectivo", appointment.Id,
            [new SaleLineRequest("servicio", 1, 1)]));

        var updated = _f.Salon.Appointments("2026-11-30").First(a => a.Id == appointment.Id);
        Assert.Equal("atendido", updated.Status);
    }

    [Fact]
    public void Turno_SinServicio_NoSeGuarda()
    {
        Assert.Throws<ValidationException>(() => _f.Salon.AddAppointment(
            new AppointmentRequest(1, "Ana", "555", null, "2026-11-30T13:00", "")));
    }

    [Fact]
    public void Comisiones_AgrupaPorEmpleado()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Barba");
        _f.Salon.CreateSale(new SaleRequest(
            2, "", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)]));

        var report = _f.Salon.Commissions("2026-11-30", "2026-11-30");
        var employee = report.First(c => c.EmployeeId == 2);

        Assert.True(employee.CommissionCents >= 4000);
        Assert.True(employee.PendingCents >= 4000);
    }

    [Fact]
    public void Corte_CalculaEsperadoYDiferencia()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)]));
        _f.Salon.AddCashMovement(new CashMovementRequest("fondo", 50000, "Cambio"));
        _f.Salon.AddCashMovement(new CashMovementRequest("gasto", 5000, "Toallas"));

        var cash = _f.Salon.Cash("2026-11-30");
        Assert.Equal(50000 + service.PriceCents - 5000, cash.ExpectedCents);

        _f.Salon.SetPin(null, "1234");
        var closing = _f.Salon.CloseCash("2026-11-30", new CashCloseRequest(cash.ExpectedCents - 2000, "Faltó"), "1234");
        Assert.Equal(-2000, closing.DifferenceCents);
    }

    [Fact]
    public void Corte_DosVeces_NoPermite()
    {
        var date = "2026-12-01";
        _f.Salon.SetPin(null, "1234");
        _f.Salon.CloseCash(date, new CashCloseRequest(0, ""), "1234");

        Assert.Throws<ValidationException>(() => _f.Salon.CloseCash(date, new CashCloseRequest(0, ""), "1234"));
    }

    [Fact]
    public void Setup_ConfiguraNegocioDuennoPinYDejaLimpio()
    {
        var result = _f.Salon.CompleteSetup(new SetupRequest(
            "Barbería El Rayo", "Daniel", "1234", UseExampleCatalog: false));

        Assert.True(result.SetupComplete);
        Assert.Equal("Barbería El Rayo", _f.Salon.BusinessName());
        Assert.True(_f.Salon.PinConfigured());
        _f.Salon.RequirePin("1234");

        var active = _f.Salon.Employees().Where(e => e.Active).ToList();
        Assert.Single(active);
        Assert.Equal("Daniel", active[0].Name);
        Assert.Empty(_f.Salon.Services().Where(s => s.Active));
        Assert.Empty(_f.Salon.Products().Where(p => p.Active));
    }

    [Fact]
    public void Setup_ConEjemplos_ConservaServiciosYProductos()
    {
        _f.Salon.CompleteSetup(new SetupRequest(
            "Barbería El Rayo", "Daniel", "5678", UseExampleCatalog: true));

        Assert.NotEmpty(_f.Salon.Services().Where(s => s.Active));
        Assert.NotEmpty(_f.Salon.Products().Where(p => p.Active));
    }

    [Fact]
    public void Pin_SeConfiguraYProtege()
    {
        _f.Salon.SetPin(null, "1234");

        Assert.True(_f.Salon.PinConfigured());
        _f.Salon.RequirePin("1234");
        Assert.Throws<UnauthorizedException>(() => _f.Salon.RequirePin("9999"));
        Assert.Throws<UnauthorizedException>(() => _f.Salon.SetPin("0000", "5678"));

        _f.Salon.SetPin("1234", "5678");
        _f.Salon.RequirePin("5678");
    }

    [Fact]
    public void Corte_SinPinConfigurado_NoCierra()
    {
        Assert.Throws<ValidationException>(() =>
            _f.Salon.CloseCash("2026-12-05", new CashCloseRequest(0, ""), "1234"));
    }

    [Fact]
    public void Comision_SinPin_NoLiquida()
    {
        var service = _f.Salon.Services().First();
        _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)]));

        Assert.Throws<ValidationException>(() => _f.Salon.PayCommission(
            new CommissionPaymentRequest(1, "2026-11-30", "2026-11-30"), "1234"));

        _f.Salon.SetPin(null, "1234");
        Assert.Throws<UnauthorizedException>(() => _f.Salon.PayCommission(
            new CommissionPaymentRequest(1, "2026-11-30", "2026-11-30"), "9999"));

        var paid = _f.Salon.PayCommission(
            new CommissionPaymentRequest(1, "2026-11-30", "2026-11-30"), "1234");
        Assert.Equal(0, paid.PendingCents);
    }

    [Fact]
    public void Ticket_TieneFolioTotalYAnchoDePapel()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        var sale = _f.Salon.CreateSale(new SaleRequest(
            1, "Cliente", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)]));

        var ticket = TicketService.Build(sale, "Barbería El Rayo");

        Assert.Contains("BARBERÍA EL RAYO", ticket);
        Assert.Contains(sale.Folio, ticket);
        Assert.Contains("150.00", ticket);
        Assert.Contains("Efectivo", ticket);
        Assert.All(ticket.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None), line => Assert.True(line.Length <= TicketService.Width, line));
    }

    [Fact]
    public void Ticket_EnvuelveDescripcionesLargas()
    {
        var lines = TicketService.Wrap("Corte con lavado y peinado especial para cabello largo");

        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.True(line.Length <= TicketService.Width));
    }

    [Fact]
    public void Tablero_ResumeElDia()
    {
        _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("servicio", 1, 1)]));

        var dashboard = _f.Salon.Dashboard("2026-11-30");

        Assert.Equal("2026-11-30", dashboard.Date);
        Assert.Equal(1, dashboard.SalesCount);
        Assert.Equal(15000, dashboard.SalesCents);
        Assert.Equal(6000, dashboard.CommissionCents);
    }
}
