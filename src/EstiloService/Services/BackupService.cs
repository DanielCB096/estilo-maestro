using System.Globalization;
using Microsoft.Data.Sqlite;

namespace EstiloService.Services;

public sealed record BackupInfo(string Path, long Bytes, string CreatedAt);

/// <summary>
/// Copia la base con la API de SQLite (no copia el archivo con WAL abierto)
/// y verifica la integridad antes de darla por buena.
/// </summary>
public sealed class BackupService
{
    private readonly Data.Database _db;
    private readonly string _directory;
    private readonly Func<DateTime> _now;

    public BackupService(Data.Database db, string? directory = null, Func<DateTime>? now = null)
    {
        _db = db;
        _directory = directory ?? Path.Combine(Path.GetDirectoryName(db.Path)!, "backups");
        _now = now ?? (() => DateTime.Now);
    }

    /// <summary>
    /// Crea un respaldo solo si todavía no hay uno del día. Devuelve null si ya
    /// existe el respaldo de hoy.
    /// </summary>
    public BackupInfo? EnsureDaily()
    {
        var latest = Latest();
        if (latest is not null &&
            DateTime.TryParse(latest.CreatedAt, out var created) &&
            created.Date == _now().Date)
        {
            return null;
        }

        return Create();
    }

    public BackupInfo Create()
    {
        Directory.CreateDirectory(_directory);
        var stamp = _now().ToString("yyyyMMdd-HHmmss");
        var name = $"estilo-{stamp}.db";
        var path = Path.Combine(_directory, name);
        var suffix = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(_directory, $"estilo-{stamp}-{suffix++}.db");
        }

        _db.BackupTo(path);
        Verify(path);

        var info = new FileInfo(path);
        return new BackupInfo(
            info.FullName,
            info.Length,
            info.LastWriteTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
    }

    public BackupInfo? Latest()
    {
        if (!Directory.Exists(_directory)) return null;
        var file = new DirectoryInfo(_directory)
            .GetFiles("estilo-*.db")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();
        if (file is null) return null;

        return new BackupInfo(
            file.FullName,
            file.Length,
            file.LastWriteTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
    }

    private static void Verify(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false,
        }.ToString());
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        var result = Convert.ToString(command.ExecuteScalar());
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new InvalidOperationException("La copia de seguridad no pasó la verificación de integridad.");
        }
    }
}
