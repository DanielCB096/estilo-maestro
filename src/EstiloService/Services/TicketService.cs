using System.Globalization;
using System.Text;

namespace EstiloService.Services;

/// <summary>
/// Ticket para impresora térmica de 58 mm (32 columnas). Se genera en el
/// servidor para que el formato sea idéntico en cualquier navegador.
/// </summary>
public static class TicketService
{
    public const int Width = 32;

    public static string Build(Contracts.SaleView sale, string businessName)
    {
        var text = new StringBuilder();
        foreach (var line in Wrap(string.IsNullOrWhiteSpace(businessName) ? "Estilo Maestro" : businessName.ToUpperInvariant()))
            text.AppendLine(Center(line));
        text.AppendLine(Center("TICKET DE VENTA"));
        text.AppendLine(new string('-', Width));
        text.AppendLine($"Folio: {sale.Folio}");
        text.AppendLine($"Fecha: {sale.CreatedAt}");
        text.AppendLine($"Atendió: {sale.EmployeeName}");
        if (!string.IsNullOrWhiteSpace(sale.ClientName))
            text.AppendLine($"Cliente: {sale.ClientName}");
        text.AppendLine(new string('-', Width));

        foreach (var line in sale.Lines)
        {
            foreach (var part in Wrap(line.Description))
                text.AppendLine(part);
            if (line.Quantity > 1)
                text.AppendLine($"  {line.Quantity} x {Money(line.UnitPriceCents)}");
            text.AppendLine(Row(Money(line.AmountCents)));
        }

        text.AppendLine(new string('-', Width));
        if (sale.DiscountCents > 0 || sale.TipCents > 0)
        {
            text.AppendLine(Row($"Subtotal {Money(sale.SubtotalCents)}"));
            if (sale.DiscountCents > 0)
                text.AppendLine(Row($"Descuento -{Money(sale.DiscountCents)}"));
            if (sale.TipCents > 0)
                text.AppendLine(Row($"Propina {Money(sale.TipCents)}"));
        }
        text.AppendLine(Row($"TOTAL {Money(sale.TotalCents)}"));
        text.AppendLine($"Pago: {Method(sale.PaymentMethod)}");
        text.AppendLine(new string('-', Width));
        text.AppendLine(Center("Gracias por su visita"));
        text.AppendLine(Center("Documento interno"));
        return text.ToString();
    }

    public static IReadOnlyList<string> Wrap(string value)
    {
        var words = (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = new StringBuilder();

        foreach (var word in words)
        {
            if (word.Length > Width)
            {
                if (current.Length > 0) { lines.Add(current.ToString()); current.Clear(); }
                for (var i = 0; i < word.Length; i += Width)
                    lines.Add(word.Substring(i, Math.Min(Width, word.Length - i)));
                continue;
            }

            if (current.Length == 0)
            {
                current.Append(word);
            }
            else if (current.Length + 1 + word.Length <= Width)
            {
                current.Append(' ').Append(word);
            }
            else
            {
                lines.Add(current.ToString());
                current.Clear().Append(word);
            }
        }

        if (current.Length > 0) lines.Add(current.ToString());
        return lines.Count == 0 ? [string.Empty] : lines;
    }

    public static string Money(long cents) =>
        (cents / 100m).ToString("C2", CultureInfo.GetCultureInfo("es-MX"));

    private static string Method(string method) => method switch
    {
        "efectivo" => "Efectivo",
        "tarjeta" => "Tarjeta",
        "transferencia" => "Transferencia",
        _ => method
    };

    private static string Center(string value)
    {
        var clean = value.Length > Width ? value[..Width] : value;
        var spaces = Math.Max(0, (Width - clean.Length) / 2);
        return new string(' ', spaces) + clean;
    }

    private static string Row(string value)
    {
        var clean = value.Length > Width ? value[..Width] : value;
        return new string(' ', Math.Max(0, Width - clean.Length)) + clean;
    }
}
