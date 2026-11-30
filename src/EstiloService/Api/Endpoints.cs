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

        api.MapGet("/backup", (BackupService backups) => Results.Ok(backups.Latest()));

        api.MapPost("/backup", (BackupService backups, HealthReportService health) =>
        {
            var info = backups.Create();
            health.Write();
            return Results.Ok(info);
        });

        api.MapGet("/settings", (SalonService salon) => Results.Ok(new
        {
            pinConfigured = salon.PinConfigured(),
            businessName = salon.BusinessName(),
            setupComplete = salon.SetupComplete(),
        }));

        api.MapPost("/setup", (SetupRequest request, SalonService salon) =>
            Results.Ok(salon.CompleteSetup(request)));

        api.MapPost("/settings/pin", (PinChangeRequest request, SalonService salon) =>
        {
            salon.SetPin(request.CurrentPin, request.NewPin);
            return Results.NoContent();
        });

        api.MapPost("/settings/pin/recover", (PinRecoveryRequest request, SalonService salon) =>
        {
            salon.ResetPinWithRecovery(request);
            return Results.NoContent();
        });

        api.MapPost("/settings/recovery", (RecoveryCodeRequest request, SalonService salon) =>
            Results.Ok(salon.GenerateRecoveryCode(request.CurrentPin)));

        api.MapPost("/settings/business", (BusinessNameRequest request, SalonService salon) =>
            Results.Ok(new { businessName = salon.SetBusinessName(request.Name) }));

        api.MapGet("/dashboard", (string? date, SalonService salon) =>
            Results.Ok(salon.Dashboard(date ?? Today())));

        api.MapGet("/clients", (string? search, SalonService salon) =>
            Results.Ok(salon.Clients(search)));
        api.MapPost("/clients", (ClientRequest request, SalonService salon) =>
            Results.Ok(salon.AddClient(request)));
        api.MapGet("/clients/{id:int}", (int id, SalonService salon) =>
            Results.Ok(salon.ClientHistory(id)));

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
        api.MapPost("/products/{id:int}/restock", (int id, RestockRequest request, SalonService salon) =>
            Results.Ok(salon.Restock(id, request)));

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
        api.MapPost("/appointments/{id:int}/cancel",
            (int id, AppointmentCancelRequest request, SalonService salon) =>
            Results.Ok(salon.CancelAppointment(id, request)));

        api.MapGet("/sales", (string? date, SalonService salon) =>
            Results.Ok(salon.Sales(date ?? Today())));
        api.MapPost("/sales", (SaleRequest request, SalonService salon) =>
            Results.Ok(salon.CreateSale(request)));

        api.MapGet("/sales/{id:int}/ticket", (int id, SalonService salon) =>
        {
            var sale = salon.Sale(id) ?? throw new NotFoundException("La venta no existe.");
            return Results.Text(TicketService.Build(sale, salon.BusinessName()), "text/plain; charset=utf-8");
        });

        api.MapGet("/commissions", (string? from, string? to, SalonService salon) =>
        {
            var start = from ?? FirstOfWeek();
            var end = to ?? Today();
            return Results.Ok(salon.Commissions(start, end));
        });
        api.MapPost("/commissions/pay", (CommissionPaymentRequest request, HttpRequest http, SalonService salon) =>
            Results.Ok(salon.PayCommission(request, http.Headers["X-Pin"])));

        api.MapGet("/cash", (string? date, SalonService salon) =>
            Results.Ok(salon.Cash(date ?? Today())));
        api.MapGet("/cash/movements", (string? date, SalonService salon) =>
            Results.Ok(salon.CashMovements(date ?? Today())));
        api.MapPost("/cash/movements", (CashMovementRequest request, SalonService salon) =>
            Results.Ok(salon.AddCashMovement(request)));
        api.MapPost("/cash/close", (string? date, CashCloseRequest request, HttpRequest http, SalonService salon) =>
            Results.Ok(salon.CloseCash(date ?? Today(), request, http.Headers["X-Pin"])));
        api.MapGet("/cash/closings", (int? limit, SalonService salon) =>
            Results.Ok(salon.Closings(limit ?? 10)));

        api.MapGet("/reports", (string? from, string? to, ReportService reports) =>
            Results.Ok(reports.Build(from ?? FirstOfWeek(), to ?? Today())));

        api.MapGet("/reports/export", (string? from, string? to, ReportService reports) =>
        {
            var report = reports.Build(from ?? FirstOfWeek(), to ?? Today());
            return Results.Text("\uFEFF" + reports.ExportCsv(report), "text/csv; charset=utf-8");
        });
    }

    private static string Today() => DateTime.Now.ToString("yyyy-MM-dd");

    private static string FirstOfWeek()
    {
        var today = DateTime.Today;
        var delta = ((int)today.DayOfWeek + 6) % 7;
        return today.AddDays(-delta).ToString("yyyy-MM-dd");
    }
}
