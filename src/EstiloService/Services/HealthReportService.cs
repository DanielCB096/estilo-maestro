using SistemaMaestro.Core.Health;

namespace EstiloService.Services;

/// <summary>
/// Escribe health.json junto a la base y publica una copia en la carpeta común
/// del panel del dueño.
/// </summary>
public sealed class HealthReportService
{
    private readonly Data.Database _db;
    private readonly LicenseService _licenses;
    private readonly BackupService _backups;
    private readonly string _path;
    private readonly string _publishDirectory;

    public HealthReportService(
        Data.Database db,
        LicenseService licenses,
        BackupService backups,
        string path,
        string? publishDirectory = null)
    {
        _db = db;
        _licenses = licenses;
        _backups = backups;
        _path = path;
        _publishDirectory = publishDirectory ?? string.Empty;
    }

    public HealthReport Write()
    {
        var license = _licenses.GetInfo();
        var warnings = new List<string>();

        BackupSummary? backup = null;
        var latest = _backups.Latest();
        if (latest is not null && File.Exists(latest.Path))
        {
            var created = DateTimeOffset.TryParse(latest.CreatedAt, out var parsed)
                ? parsed
                : DateTimeOffset.Now;
            backup = HealthCodec.DescribeBackup(latest.Path, verified: true, created);
        }
        else
        {
            warnings.Add("Todavía no hay un respaldo.");
        }

        if (license.Status.ShowWarning) warnings.Add(license.Status.Detail);
        if (!license.PublicKeyConfigured) warnings.Add("No se encontró la llave pública de Estilo Maestro.");

        var report = new HealthReport
        {
            Product = "estilo",
            AppVersion = typeof(HealthReportService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            SchemaVersion = Data.Database.SchemaVersion,
            GeneratedAt = DateTimeOffset.Now,
            License = LicenseSummary.FromStatus(license.Status),
            LastBackup = backup,
            Warnings = warnings,
        };

        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_path, HealthCodec.Create(report));

        if (!string.IsNullOrWhiteSpace(_publishDirectory))
        {
            HealthPublisher.Publish(report, _publishDirectory);
        }

        return report;
    }
}
