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
}
