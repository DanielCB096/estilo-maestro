using EstiloService.Contracts;
using EstiloService.Services;

namespace EstiloService.Api;

public sealed record LicenseImportRequest(string? Content);

public static class Endpoints
{
    public static void Map(WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", () => Results.Ok(new
        {
            ok = true,
            product = "estilo",
            version = typeof(Endpoints).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            schemaVersion = Data.Database.SchemaVersion,
        }));

        api.MapGet("/license", (LicenseService license) => Results.Ok(license.GetInfo()));

        api.MapPost("/license", (LicenseImportRequest request, LicenseService license, HealthReportService health) =>
        {
            var info = license.Import(request.Content ?? string.Empty);
            health.Write();
            return Results.Ok(info);
        });

        api.MapGet("/health/report", (HealthReportService health) => Results.Ok(health.Write()));

        api.MapPost("/backup", (BackupService backups, HealthReportService health) =>
        {
            var info = backups.Create();
            health.Write();
            return Results.Ok(info);
        });

        api.MapGet("/dashboard", (string? date, SalonService salon) =>
            Results.Ok(salon.Dashboard(date ?? Today())));

        api.MapGet("/employees", (SalonService salon) => Results.Ok(salon.Employees()));
        api.MapPost("/employees", (EmployeeRequest request, SalonService salon) =>
            Results.Ok(salon.AddEmployee(request)));
        api.MapPost("/employees/{id:int}/active", (int id, ActiveRequest request, SalonService salon) =>
        {
            salon.SetEmployeeActive(id, request.Active);
            return Results.NoContent();
        });

        api.MapGet("/services", (SalonService salon) => Results.Ok(salon.Services()));
        api.MapPost("/services", (ServiceRequest request, SalonService salon) =>
            Results.Ok(salon.AddService(request)));
        api.MapPost("/services/{id:int}/active", (int id, ActiveRequest request, SalonService salon) =>
        {
            salon.SetServiceActive(id, request.Active);
            return Results.NoContent();
        });

        api.MapGet("/products", (SalonService salon) => Results.Ok(salon.Products()));
        api.MapPost("/products", (ProductRequest request, SalonService salon) =>
            Results.Ok(salon.AddProduct(request)));
        api.MapPost("/products/{id:int}/active", (int id, ActiveRequest request, SalonService salon) =>
        {
            salon.SetProductActive(id, request.Active);
            return Results.NoContent();
        });

        api.MapGet("/appointments", (string? date, SalonService salon) =>
            Results.Ok(salon.Appointments(date ?? Today())));
        api.MapPost("/appointments", (AppointmentRequest request, SalonService salon) =>
            Results.Ok(salon.AddAppointment(request)));
        api.MapPost("/appointments/{id:int}/status",
            (int id, AppointmentStatusRequest request, SalonService salon) =>
            {
                salon.SetAppointmentStatus(id, request.Status);
                return Results.NoContent();
            });

        api.MapGet("/sales", (string? date, SalonService salon) =>
            Results.Ok(salon.Sales(date ?? Today())));
        api.MapPost("/sales", (SaleRequest request, SalonService salon) =>
            Results.Ok(salon.CreateSale(request)));

        api.MapGet("/commissions", (string? from, string? to, SalonService salon) =>
        {
            var start = from ?? FirstOfWeek();
            var end = to ?? Today();
            return Results.Ok(salon.Commissions(start, end));
        });
        api.MapPost("/commissions/pay", (CommissionPaymentRequest request, SalonService salon) =>
            Results.Ok(salon.PayCommission(request)));

        api.MapGet("/cash", (string? date, SalonService salon) =>
            Results.Ok(salon.Cash(date ?? Today())));
        api.MapGet("/cash/movements", (string? date, SalonService salon) =>
            Results.Ok(salon.CashMovements(date ?? Today())));
        api.MapPost("/cash/movements", (CashMovementRequest request, SalonService salon) =>
            Results.Ok(salon.AddCashMovement(request)));
        api.MapPost("/cash/close", (string? date, CashCloseRequest request, SalonService salon) =>
            Results.Ok(salon.CloseCash(date ?? Today(), request)));
        api.MapGet("/cash/closings", (int? limit, SalonService salon) =>
            Results.Ok(salon.Closings(limit ?? 10)));
    }

    private static string Today() => DateTime.Now.ToString("yyyy-MM-dd");

    private static string FirstOfWeek()
    {
        var today = DateTime.Today;
        var delta = ((int)today.DayOfWeek + 6) % 7;
        return today.AddDays(-delta).ToString("yyyy-MM-dd");
    }
}
