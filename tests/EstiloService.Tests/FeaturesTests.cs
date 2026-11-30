using EstiloService.Contracts;
using EstiloService.Services;

namespace EstiloService.Tests;

public sealed class FeaturesTests : IDisposable
{
    private readonly SalonFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Cliente_SeAgregaYSeBuscaSinAcentos()
    {
        var client = _f.Salon.AddClient(new ClientRequest("José Pérez", "555-123-4567", "Prefiere sábados"));

        Assert.Equal("José Pérez", client.Name);
        Assert.Equal("555-123-4567", client.Phone);
        Assert.Single(_f.Salon.Clients("jose"));
        Assert.Single(_f.Salon.Clients("555123"));
        Assert.Throws<ValidationException>(() =>
            _f.Salon.AddClient(new ClientRequest("Otro", "5551234567", "")));
    }

    [Fact]
    public void Cliente_HistorialConTurnoYVenta()
    {
        var client = _f.Salon.AddClient(new ClientRequest("Ana López", "5550001111", ""));
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "", "5550001111", 1, "2026-11-30T15:00", "", client.Id));

        var sale = _f.Salon.CreateSale(new SaleRequest(
            1, "Nombre equivocado", "efectivo", appointment.Id,
            [new SaleLineRequest("servicio", 1, 1)], client.Id));

        Assert.Equal("Ana López", sale.ClientName);
        var history = _f.Salon.ClientHistory(client.Id);
        Assert.Equal(1, history.Appointments);
        Assert.Single(history.Sales);
        Assert.Equal(15000, history.Client.TotalCents);
    }

    [Fact]
    public void Reposicion_SumaStockYRegistraMovimiento()
    {
        var product = _f.Salon.Products().First(p => p.Name == "Shampoo");
        var restocked = _f.Salon.Restock(product.Id, new RestockRequest(5, "Compra a proveedor"));

        Assert.Equal(product.Stock + 5, restocked.Stock);
        Assert.True(_f.Salon.LowStockCount() >= 0);
    }

    [Fact]
    public void StockBajo_CuentaProductosActivos()
    {
        var before = _f.Salon.LowStockCount();
        var product = _f.Salon.AddProduct(new ProductRequest("Peine", 5000, 1, 10));

        Assert.Equal(before + 1, _f.Salon.LowStockCount());
        Assert.Equal(1, product.Stock);
    }

    [Fact]
    public void Reporte_AgregaTotalesEmpleadoServicioYDia()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        var product = _f.Salon.Products().First(p => p.Name == "Cera para cabello");
        _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null,
            [new SaleLineRequest("servicio", service.Id, 1),
             new SaleLineRequest("producto", product.Id, 1)]));

        var reports = new ReportService(_f.Db);
        var report = reports.Build("2026-11-30", "2026-11-30");

        Assert.Equal(33000, report.SalesCents);
        Assert.Equal(7800, report.CommissionCents);
        Assert.Equal(1, report.SalesCount);
        Assert.Equal(33000, report.AverageTicketCents);
        Assert.Contains(report.Employees, e => e.EmployeeId == 1 && e.SalesCents == 33000);
        Assert.Contains(report.Services, s => s.Description == "Corte" && s.AmountCents == 15000);
        Assert.Contains(report.Days, d => d.Date == "2026-11-30" && d.Count == 1);
    }

    [Fact]
    public void Reporte_CsvIncluyeSeccionesYEscapaComas()
    {
        var service = _f.Salon.AddService(new ServiceRequest("Corte, barba y cejas", 25000, 40, 45));
        _f.Salon.CreateSale(new SaleRequest(
            1, "", "tarjeta", null, [new SaleLineRequest("servicio", service.Id, 1)]));

        var reports = new ReportService(_f.Db);
        var csv = reports.ExportCsv(reports.Build("2026-11-30", "2026-11-30"));

        Assert.Contains("Empleado,Servicios,Vendido,Comision", csv);
        Assert.Contains("\"Corte, barba y cejas\"", csv);
        Assert.Contains("250.00", csv);
        Assert.Contains("Dia,Tickets,Ventas", csv);
    }

    [Fact]
    public void RespaldoDiario_SeCreaUnaVezPorDia()
    {
        var now = new DateTime(2026, 11, 30, 10, 0, 0);
        var backups = new BackupService(_f.Db, Path.Combine(_f.Directory, "backups-diarios"), () => now);

        var first = backups.EnsureDaily();
        var second = backups.EnsureDaily();

        Assert.NotNull(first);
        Assert.Null(second);

        now = now.AddDays(1);
        var nextDay = backups.EnsureDaily();
        Assert.NotNull(nextDay);
        Assert.NotEqual(first!.Path, nextDay!.Path);
    }

    [Fact]
    public void Turno_Empalmado_SeRechaza()
    {
        _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-12-10T10:00", ""));

        Assert.Throws<ValidationException>(() => _f.Salon.AddAppointment(
            new AppointmentRequest(1, "Luis", "555", 1, "2026-12-10T10:15", "")));
        Assert.Throws<ValidationException>(() => _f.Salon.AddAppointment(
            new AppointmentRequest(1, "Luis", "555", 1, "2026-12-10T09:45", "")));

        var next = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Luis", "555", 1, "2026-12-10T10:30", ""));
        var other = _f.Salon.AddAppointment(new AppointmentRequest(
            2, "Pedro", "555", 1, "2026-12-10T10:15", ""));

        Assert.Equal("pendiente", next.Status);
        Assert.Equal(2, other.EmployeeId);
    }

    [Fact]
    public void TurnoCancelado_LiberaElHorario()
    {
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-12-11T10:00", ""));

        _f.Salon.CancelAppointment(appointment.Id, new AppointmentCancelRequest("Avisó que no viene", "Daniel"));

        var replacement = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Luis", "555", 1, "2026-12-11T10:15", ""));
        Assert.Equal("pendiente", replacement.Status);
    }

    [Fact]
    public void Cancelar_GuardaMotivoYQuien()
    {
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-12-12T10:00", ""));

        var cancelled = _f.Salon.CancelAppointment(appointment.Id,
            new AppointmentCancelRequest("Se enfermó", "Daniel"));

        Assert.Equal("cancelado", cancelled.Status);
        Assert.Equal("Se enfermó", cancelled.CancelReason);
        Assert.Equal("Daniel", cancelled.CancelledBy);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Throws<ValidationException>(() => _f.Salon.CancelAppointment(appointment.Id,
            new AppointmentCancelRequest("Otra vez", "Daniel")));
    }

    [Fact]
    public void Cancelar_SinMotivoOQuien_NoPermite()
    {
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-12-13T10:00", ""));

        Assert.Throws<ValidationException>(() => _f.Salon.CancelAppointment(appointment.Id,
            new AppointmentCancelRequest("", "Daniel")));
        Assert.Throws<ValidationException>(() => _f.Salon.CancelAppointment(appointment.Id,
            new AppointmentCancelRequest("Motivo", "")));
    }

    [Fact]
    public void TurnoAtendido_NoSeCancela()
    {
        var appointment = _f.Salon.AddAppointment(new AppointmentRequest(
            1, "Ana", "555", 1, "2026-12-14T10:00", ""));
        _f.Salon.SetAppointmentStatus(appointment.Id, "atendido");

        Assert.Throws<ValidationException>(() => _f.Salon.CancelAppointment(appointment.Id,
            new AppointmentCancelRequest("Motivo", "Daniel")));
    }

    [Fact]
    public void Venta_ConDescuentoYPropina_CalculaSobreElNeto()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        var sale = _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)],
            null, DiscountCents: 3000, TipCents: 2000));

        Assert.Equal(15000, sale.SubtotalCents);
        Assert.Equal(3000, sale.DiscountCents);
        Assert.Equal(2000, sale.TipCents);
        Assert.Equal(14000, sale.TotalCents);
        Assert.Equal(4800, sale.CommissionCents);
        Assert.Equal(3000, sale.Lines[0].DiscountCents);

        var reports = new ReportService(_f.Db);
        var report = reports.Build("2026-11-30", "2026-11-30");
        Assert.Equal(3000, report.DiscountCents);
        Assert.Equal(2000, report.TipCents);
        Assert.Contains("Descuentos,30.00", reports.ExportCsv(report));
    }

    [Fact]
    public void Venta_DescuentoMayorAlSubtotal_SeRechaza()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");

        Assert.Throws<ValidationException>(() => _f.Salon.CreateSale(new SaleRequest(
            1, "", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)],
            null, DiscountCents: 20000)));
    }

    [Fact]
    public void Ticket_MuestraDescuentoYPropina()
    {
        var service = _f.Salon.Services().First(s => s.Name == "Corte");
        var sale = _f.Salon.CreateSale(new SaleRequest(
            1, "Cliente", "efectivo", null, [new SaleLineRequest("servicio", service.Id, 1)],
            null, DiscountCents: 3000, TipCents: 2000));

        var ticket = TicketService.Build(sale, "Barbería El Rayo");

        Assert.Contains("Descuento", ticket);
        Assert.Contains("Propina", ticket);
        Assert.Contains("TOTAL", ticket);
        Assert.Contains("140.00", ticket);
    }

    [Fact]
    public void Recuperacion_ResetPinConCodigo()
    {
        var setup = _f.Salon.CompleteSetup(new SetupRequest(
            "Barbería El Rayo", "Daniel", "1234", UseExampleCatalog: true));

        Assert.Equal(8, setup.RecoveryCode.Length);
        Assert.Throws<UnauthorizedException>(() => _f.Salon.ResetPinWithRecovery(
            new PinRecoveryRequest("00000000", "5678")));

        _f.Salon.ResetPinWithRecovery(new PinRecoveryRequest(setup.RecoveryCode, "5678"));
        _f.Salon.RequirePin("5678");
    }

    [Fact]
    public void Recuperacion_RegenerarCodigoInvalidaElAnterior()
    {
        var setup = _f.Salon.CompleteSetup(new SetupRequest(
            "Barbería El Rayo", "Daniel", "1234", UseExampleCatalog: true));

        var regenerated = _f.Salon.GenerateRecoveryCode("1234");
        Assert.Equal(8, regenerated.Code.Length);

        Assert.Throws<UnauthorizedException>(() => _f.Salon.ResetPinWithRecovery(
            new PinRecoveryRequest(setup.RecoveryCode, "5678")));

        _f.Salon.ResetPinWithRecovery(new PinRecoveryRequest(regenerated.Code, "5678"));
        _f.Salon.RequirePin("5678");
    }
}
