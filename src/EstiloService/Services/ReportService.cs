using System.Globalization;
using System.Text;
using EstiloService.Contracts;
using EstiloService.Data;

namespace EstiloService.Services;

/// <summary>
/// Reporte por rango de fechas: totales, empleados, servicios y días.
/// Solo lectura; no modifica ventas ni comisiones.
/// </summary>
public sealed class ReportService
{
    private readonly Database _db;

    public ReportService(Database db) => _db = db;

    public ReportView Build(string from, string to)
    {
        var start = ParseDate(from);
        var end = ParseDate(to);
        if (end < start) throw new ValidationException("La fecha final no puede ser menor a la inicial.");

        var fromStamp = start.ToString("yyyy-MM-dd") + " 00:00:00";
        var toStamp = end.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00";

        using var connection = _db.Open();

        var total = Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(total_cents), 0) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c => Bind(c, "@from", fromStamp, "@to", toStamp));

        var commission = Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(commission_cents), 0) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c => Bind(c, "@from", fromStamp, "@to", toStamp));

        var discounts = Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(discount_cents), 0) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c => Bind(c, "@from", fromStamp, "@to", toStamp));

        var tips = Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(tip_cents), 0) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c => Bind(c, "@from", fromStamp, "@to", toStamp));

        long Method(string method) => Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(total_cents), 0) FROM sales
            WHERE status = 'pagada' AND payment_method = @method
              AND created_at >= @from AND created_at < @to;
            """, c =>
        {
            c.Parameters.AddWithValue("@method", method);
            Bind(c, "@from", fromStamp, "@to", toStamp);
        });

        var count = Database.ScalarInt(connection, """
            SELECT COUNT(*) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c => Bind(c, "@from", fromStamp, "@to", toStamp));

        var lowStock = Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM products WHERE active = 1 AND stock <= 3;");

        var employees = new List<EmployeeReport>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT e.id, e.name,
                    (SELECT COALESCE(SUM(s.total_cents), 0) FROM sales s
                     WHERE s.employee_id = e.id AND s.status = 'pagada'
                       AND s.created_at >= @from AND s.created_at < @to),
                    (SELECT COUNT(*) FROM sale_lines l
                     JOIN sales s2 ON s2.id = l.sale_id
                     WHERE s2.employee_id = e.id AND s2.status = 'pagada' AND l.kind = 'servicio'
                       AND s2.created_at >= @from AND s2.created_at < @to),
                    (SELECT COALESCE(SUM(s.commission_cents), 0) FROM sales s
                     WHERE s.employee_id = e.id AND s.status = 'pagada'
                       AND s.created_at >= @from AND s.created_at < @to)
                FROM employees e
                ORDER BY e.name COLLATE NOCASE;
                """;
            Bind(command, "@from", fromStamp, "@to", toStamp);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                employees.Add(new EmployeeReport(
                    reader.GetInt32(0), reader.GetString(1), reader.GetInt32(3),
                    reader.GetInt64(2), reader.GetInt64(4)));
            }
        }

        var services = new List<ServiceReport>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT l.description, SUM(l.quantity), SUM(l.amount_cents), SUM(l.commission_cents)
                FROM sale_lines l
                JOIN sales s ON s.id = l.sale_id
                WHERE s.status = 'pagada' AND l.kind = 'servicio'
                  AND s.created_at >= @from AND s.created_at < @to
                GROUP BY l.description
                ORDER BY SUM(l.amount_cents) DESC;
                """;
            Bind(command, "@from", fromStamp, "@to", toStamp);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                services.Add(new ServiceReport(
                    reader.GetString(0), reader.GetInt32(1),
                    reader.GetInt64(2), reader.GetInt64(3)));
            }
        }

        var days = new List<DayReport>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT substr(created_at, 1, 10), COUNT(*), SUM(total_cents)
                FROM sales
                WHERE status = 'pagada' AND created_at >= @from AND created_at < @to
                GROUP BY substr(created_at, 1, 10)
                ORDER BY 1;
                """;
            Bind(command, "@from", fromStamp, "@to", toStamp);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                days.Add(new DayReport(
                    reader.GetString(0), reader.GetInt32(1), reader.GetInt64(2)));
            }
        }

        return new ReportView(
            start.ToString("yyyy-MM-dd"), end.ToString("yyyy-MM-dd"),
            total, commission, Method("efectivo"), Method("tarjeta"), Method("transferencia"),
            discounts, tips, count, count == 0 ? 0 : total / count, lowStock,
            employees, services, days);
    }

    public string ExportCsv(ReportView report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Reporte Estilo Maestro");
        csv.AppendLine($"Desde,{report.From},Hasta,{report.To}");
        csv.AppendLine($"Ventas,{Money(report.SalesCents)}");
        csv.AppendLine($"Comision,{Money(report.CommissionCents)}");
        csv.AppendLine($"Efectivo,{Money(report.CashCents)}");
        csv.AppendLine($"Tarjeta,{Money(report.CardCents)}");
        csv.AppendLine($"Transferencia,{Money(report.TransferCents)}");
        csv.AppendLine($"Descuentos,{Money(report.DiscountCents)}");
        csv.AppendLine($"Propinas,{Money(report.TipCents)}");
        csv.AppendLine($"Tickets,{report.SalesCount}");
        csv.AppendLine($"Ticket promedio,{Money(report.AverageTicketCents)}");
        csv.AppendLine($"Productos con stock bajo,{report.LowStockCount}");
        csv.AppendLine();

        csv.AppendLine("Empleado,Servicios,Vendido,Comision");
        foreach (var employee in report.Employees)
        {
            csv.AppendLine($"{Escape(employee.Name)},{employee.Services},{Money(employee.SalesCents)},{Money(employee.CommissionCents)}");
        }
        csv.AppendLine();

        csv.AppendLine("Servicio,Cantidad,Importe,Comision");
        foreach (var service in report.Services)
        {
            csv.AppendLine($"{Escape(service.Description)},{service.Quantity},{Money(service.AmountCents)},{Money(service.CommissionCents)}");
        }
        csv.AppendLine();

        csv.AppendLine("Dia,Tickets,Ventas");
        foreach (var day in report.Days)
        {
            csv.AppendLine($"{day.Date},{day.Count},{Money(day.SalesCents)}");
        }

        return csv.ToString();
    }

    private static void Bind(Microsoft.Data.Sqlite.SqliteCommand command, string fromName, string from, string toName, string to)
    {
        command.Parameters.AddWithValue(fromName, from);
        command.Parameters.AddWithValue(toName, to);
    }

    private static string Money(long cents) =>
        (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private static string Escape(string value)
    {
        var clean = value ?? string.Empty;
        return clean.Contains(',') || clean.Contains('"') || clean.Contains('\n')
            ? '"' + clean.Replace("\"", "\"\"") + '"'
            : clean;
    }

    private static DateTime ParseDate(string value)
    {
        return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)
            ? date
            : throw new ValidationException("La fecha debe tener el formato yyyy-MM-dd.");
    }
}
