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

    public BackupService(Data.Database db, string? directory = null)
    {
        _db = db;
        _directory = directory ?? Path.Combine(Path.GetDirectoryName(db.Path)!, "backups");
    }

    public BackupInfo Create()
    {
        Directory.CreateDirectory(_directory);
        var name = $"estilo-{DateTime.Now:yyyyMMdd-HHmmss}.db";
        var path = Path.Combine(_directory, name);
        var suffix = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(_directory, $"estilo-{DateTime.Now:yyyyMMdd-HHmmss}-{suffix++}.db");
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
