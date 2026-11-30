using EstiloService.Api;
using EstiloService.Contracts;
using EstiloService.Data;
using EstiloService.Services;
using Microsoft.AspNetCore.Diagnostics;
using SistemaMaestro.Core.Health;

var builder = WebApplication.CreateBuilder(args);

var configuredPath = builder.Configuration["Estilo:DatabasePath"];
var dataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "EstiloMaestro");
var databasePath = string.IsNullOrWhiteSpace(configuredPath)
    ? Path.Combine(dataDirectory, "estilo.db")
    : configuredPath;

builder.WebHost.UseUrls(builder.Configuration["Estilo:Urls"] ?? "http://127.0.0.1:5190");

var licenseDirectory = Path.GetDirectoryName(databasePath)!;
var licensePath = builder.Configuration["Estilo:LicensePath"]
    ?? Path.Combine(licenseDirectory, "licencia.sml");
var licenseStatePath = builder.Configuration["Estilo:LicenseStatePath"]
    ?? Path.Combine(licenseDirectory, "licencia-estado.json");
var publicKeyPath = builder.Configuration["Estilo:PublicKeyPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "licencia-publica.pem");
var publicKey = File.Exists(publicKeyPath) ? File.ReadAllText(publicKeyPath) : string.Empty;

var healthPath = builder.Configuration["Estilo:HealthPath"]
    ?? Path.Combine(licenseDirectory, "health.json");
var healthPublishDirectory = builder.Configuration["Estilo:HealthPublishDirectory"]
    ?? HealthPublisher.DefaultDirectory;

builder.Services.AddSingleton(new Database(databasePath));
builder.Services.AddSingleton<SalonService>();
builder.Services.AddSingleton(new LicenseService(licensePath, licenseStatePath, publicKey));
builder.Services.AddSingleton<BackupService>(provider =>
{
    var database = provider.GetRequiredService<Database>();
    var backupDirectory = builder.Configuration["Estilo:BackupDirectory"];
    return new BackupService(
        database,
        string.IsNullOrWhiteSpace(backupDirectory)
            ? Path.Combine(Path.GetDirectoryName(database.Path)!, "backups")
            : backupDirectory);
});
builder.Services.AddSingleton(provider => new HealthReportService(
    provider.GetRequiredService<Database>(),
    provider.GetRequiredService<LicenseService>(),
    provider.GetRequiredService<BackupService>(),
    healthPath,
    healthPublishDirectory));

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

var database = app.Services.GetRequiredService<Database>();
database.Initialize();

var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("EstiloService");
logger.LogInformation("Base de datos: {Path}", database.Path);

var backups = app.Services.GetRequiredService<BackupService>();
if (File.Exists(database.Path) && new FileInfo(database.Path).Length > 0)
{
    try
    {
        var backup = backups.Create();
        logger.LogInformation("Copia de arranque: {Path}", backup.Path);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "No se pudo crear la copia de arranque.");
    }
}

try
{
    app.Services.GetRequiredService<HealthReportService>().Write();
}
catch (Exception ex)
{
    logger.LogWarning(ex, "No se pudo escribir el reporte de salud.");
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var (status, message) = exception switch
        {
            ValidationException validation => (StatusCodes.Status400BadRequest, validation.Message),
            NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Message),
            _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error inesperado."),
        };

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = message });
    });
});

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

Endpoints.Map(app);

app.Run();

public partial class Program;
