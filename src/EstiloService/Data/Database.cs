using Microsoft.Data.Sqlite;

namespace EstiloService.Data;

/// <summary>
/// SQLite con WAL, una conexión por operación y migraciones simples.
/// Todo el dinero se guarda en centavos enteros y las fechas en hora local.
/// </summary>
public sealed class Database
{
    public const int SchemaVersion = 5;

    public Database(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
    }

    public string Path { get; }

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = Path,
        Pooling = false,
        ForeignKeys = true,
    }.ToString();

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        Exec(connection, "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000; PRAGMA synchronous = NORMAL;");
        return connection;
    }

    public void Initialize()
    {
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        using var connection = Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA journal_mode = WAL;";
            command.ExecuteScalar();
        }

        Migrate(connection);
        Seed(connection);
    }

    public void BackupTo(string destinationPath)
    {
        var directory = System.IO.Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        using var source = Open();
        using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Pooling = false,
        }.ToString());
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static void Migrate(SqliteConnection connection)
    {
        Exec(connection, "CREATE TABLE IF NOT EXISTS schema_version (version INTEGER NOT NULL);");

        var version = ScalarInt(connection, "SELECT COALESCE(MAX(version), 0) FROM schema_version;");
        if (version >= SchemaVersion) return;

        BeginImmediate(connection);
        try
        {
            if (version < 1)
            {
                Exec(connection, """
                    CREATE TABLE employees (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        name TEXT NOT NULL,
                        commission_percent INTEGER NOT NULL DEFAULT 40 CHECK (commission_percent BETWEEN 0 AND 100),
                        active INTEGER NOT NULL DEFAULT 1,
                        created_at TEXT NOT NULL
                    );

                    CREATE TABLE services (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        name TEXT NOT NULL,
                        price_cents INTEGER NOT NULL CHECK (price_cents >= 0),
                        commission_percent INTEGER NOT NULL DEFAULT 40 CHECK (commission_percent BETWEEN 0 AND 100),
                        duration_minutes INTEGER NOT NULL DEFAULT 30,
                        active INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE products (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        name TEXT NOT NULL,
                        price_cents INTEGER NOT NULL CHECK (price_cents >= 0),
                        stock INTEGER NOT NULL DEFAULT 0 CHECK (stock >= 0),
                        commission_percent INTEGER NOT NULL DEFAULT 10 CHECK (commission_percent BETWEEN 0 AND 100),
                        active INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE appointments (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        employee_id INTEGER NOT NULL REFERENCES employees(id),
                        client_name TEXT NOT NULL,
                        client_phone TEXT NOT NULL DEFAULT '',
                        service_id INTEGER REFERENCES services(id),
                        starts_at TEXT NOT NULL,
                        status TEXT NOT NULL DEFAULT 'pendiente',
                        notes TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_appointments_starts ON appointments(starts_at);
                    CREATE INDEX idx_appointments_employee ON appointments(employee_id);

                    CREATE TABLE sales (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        folio TEXT NOT NULL DEFAULT '',
                        employee_id INTEGER NOT NULL REFERENCES employees(id),
                        client_name TEXT NOT NULL DEFAULT '',
                        total_cents INTEGER NOT NULL CHECK (total_cents >= 0),
                        commission_cents INTEGER NOT NULL CHECK (commission_cents >= 0),
                        payment_method TEXT NOT NULL,
                        status TEXT NOT NULL DEFAULT 'pagada',
                        appointment_id INTEGER REFERENCES appointments(id),
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_sales_created ON sales(created_at);
                    CREATE INDEX idx_sales_employee ON sales(employee_id);

                    CREATE TABLE sale_lines (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        sale_id INTEGER NOT NULL REFERENCES sales(id) ON DELETE CASCADE,
                        kind TEXT NOT NULL,
                        reference_id INTEGER NOT NULL,
                        description TEXT NOT NULL,
                        quantity INTEGER NOT NULL CHECK (quantity > 0),
                        unit_price_cents INTEGER NOT NULL CHECK (unit_price_cents >= 0),
                        amount_cents INTEGER NOT NULL CHECK (amount_cents >= 0),
                        commission_percent INTEGER NOT NULL,
                        commission_cents INTEGER NOT NULL CHECK (commission_cents >= 0)
                    );
                    CREATE INDEX idx_sale_lines_sale ON sale_lines(sale_id);

                    CREATE TABLE cash_movements (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        kind TEXT NOT NULL,
                        amount_cents INTEGER NOT NULL CHECK (amount_cents > 0),
                        reason TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_cash_created ON cash_movements(created_at);

                    CREATE TABLE cash_closings (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        business_date TEXT NOT NULL UNIQUE,
                        expected_cents INTEGER NOT NULL,
                        counted_cents INTEGER NOT NULL,
                        difference_cents INTEGER NOT NULL,
                        notes TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );

                    CREATE TABLE commission_payments (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        employee_id INTEGER NOT NULL REFERENCES employees(id),
                        from_date TEXT NOT NULL,
                        to_date TEXT NOT NULL,
                        amount_cents INTEGER NOT NULL CHECK (amount_cents >= 0),
                        paid_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_commission_employee ON commission_payments(employee_id);
                    """);
            }

            if (version < 2)
            {
                Exec(connection, """
                    CREATE TABLE settings (
                        key TEXT PRIMARY KEY,
                        value TEXT NOT NULL
                    );
                    """);
            }

            if (version < 3)
            {
                Exec(connection, """
                    CREATE TABLE clients (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        name TEXT NOT NULL,
                        phone TEXT NOT NULL DEFAULT '',
                        phone_digits TEXT NOT NULL DEFAULT '',
                        notes TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX idx_clients_phone ON clients(phone_digits) WHERE phone_digits <> '';

                    ALTER TABLE appointments ADD COLUMN client_id INTEGER;
                    ALTER TABLE sales ADD COLUMN client_id INTEGER;

                    CREATE TABLE stock_movements (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        product_id INTEGER NOT NULL REFERENCES products(id),
                        quantity INTEGER NOT NULL,
                        kind TEXT NOT NULL,
                        reason TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_stock_product ON stock_movements(product_id);
                    CREATE INDEX idx_stock_created ON stock_movements(created_at);
                    """);
            }

            if (version < 4)
            {
                Exec(connection, """
                    ALTER TABLE appointments ADD COLUMN cancel_reason TEXT NOT NULL DEFAULT '';
                    ALTER TABLE appointments ADD COLUMN cancelled_by TEXT NOT NULL DEFAULT '';
                    ALTER TABLE appointments ADD COLUMN cancelled_at TEXT NULL;
                    """);
            }

            if (version < 5)
            {
                Exec(connection, """
                    ALTER TABLE sales ADD COLUMN subtotal_cents INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE sales ADD COLUMN discount_cents INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE sales ADD COLUMN tip_cents INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE sale_lines ADD COLUMN discount_cents INTEGER NOT NULL DEFAULT 0;
                    UPDATE sales SET subtotal_cents = total_cents WHERE subtotal_cents = 0;
                    """);
            }

            Exec(connection, $"INSERT INTO schema_version (version) VALUES ({SchemaVersion});");
            Commit(connection);
        }
        catch
        {
            Rollback(connection);
            throw;
        }
    }

    private static void Seed(SqliteConnection connection)
    {
        var created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        Exec(connection, """
            INSERT OR IGNORE INTO settings (key, value) VALUES
            ('business_name', 'Estilo Maestro'),
            ('setup_complete', '0');
            """);

        if (ScalarInt(connection, "SELECT COUNT(*) FROM employees;") == 0)
        {
            Exec(connection, $"""
                INSERT INTO employees (name, commission_percent, created_at) VALUES
                ('Dueño', 40, '{created}'),
                ('Estilista 1', 40, '{created}');
                """);
        }

        if (ScalarInt(connection, "SELECT COUNT(*) FROM services;") == 0)
        {
            Exec(connection, """
                INSERT INTO services (name, price_cents, commission_percent, duration_minutes) VALUES
                ('Corte', 15000, 40, 30),
                ('Barba', 10000, 40, 20),
                ('Corte y barba', 22000, 40, 45),
                ('Tinte', 35000, 45, 90),
                ('Uñas', 18000, 45, 45);
                """);
        }

        if (ScalarInt(connection, "SELECT COUNT(*) FROM products;") == 0)
        {
            Exec(connection, """
                INSERT INTO products (name, price_cents, stock, commission_percent) VALUES
                ('Cera para cabello', 18000, 8, 10),
                ('Shampoo', 16000, 10, 10),
                ('Aceite para barba', 15000, 6, 10);
                """);
        }
    }

    public static void BeginImmediate(SqliteConnection connection) => Exec(connection, "BEGIN IMMEDIATE;");
    public static void Commit(SqliteConnection connection) => Exec(connection, "COMMIT;");

    public static void Rollback(SqliteConnection connection)
    {
        try { Exec(connection, "ROLLBACK;"); }
        catch { /* la transacción ya pudo haberse cerrado */ }
    }

    public static void Exec(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        command.ExecuteNonQuery();
    }

    public static long ScalarLong(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? 0 : Convert.ToInt64(value);
    }

    public static int ScalarInt(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null) =>
        (int)ScalarLong(connection, sql, configure);

    public static string? Setting(SqliteConnection connection, string key) =>
        ScalarText(connection, "SELECT value FROM settings WHERE key = @key;", c =>
            c.Parameters.AddWithValue("@key", key));

    public static void SetSetting(SqliteConnection connection, string key, string value)
    {
        Exec(connection, """
            INSERT INTO settings (key, value) VALUES (@key, @value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """, c =>
        {
            c.Parameters.AddWithValue("@key", key);
            c.Parameters.AddWithValue("@value", value);
        });
    }

    public static string? ScalarText(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? null : Convert.ToString(value);
    }
}
