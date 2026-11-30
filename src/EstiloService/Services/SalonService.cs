using System.Globalization;
using System.Security.Cryptography;
using EstiloService.Contracts;
using EstiloService.Data;
using Microsoft.Data.Sqlite;

namespace EstiloService.Services;

/// <summary>
/// Reglas de la barbería: agenda, cobro atómico, comisiones y corte de caja.
/// Todo el dinero se maneja en centavos.
/// </summary>
public sealed class SalonService
{
    public static readonly string[] PaymentMethods = ["efectivo", "tarjeta", "transferencia"];
    public static readonly string[] AppointmentStatuses = ["pendiente", "atendido", "cancelado"];
    public static readonly string[] CashKinds = ["fondo", "ingreso", "gasto", "retiro"];

    private readonly Database _db;
    private readonly Func<DateTime> _now;

    public SalonService(Database db, Func<DateTime>? now = null)
    {
        _db = db;
        _now = now ?? (() => DateTime.Now);
    }

    public bool SetupComplete()
    {
        using var connection = _db.Open();
        return Database.Setting(connection, "setup_complete") == "1";
    }

    public SetupResult CompleteSetup(SetupRequest request)
    {
        var business = Clean(request.BusinessName, "El nombre del negocio es obligatorio.");
        var owner = Clean(request.OwnerName, "El nombre del dueño o encargado es obligatorio.");
        var hash = PinHasher.Hash(request.Pin);
        var recoveryCode = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8");

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            Database.SetSetting(connection, "business_name", business);
            Database.SetSetting(connection, "admin_pin_hash", hash);
            Database.SetSetting(connection, "recovery_code_hash", PinHasher.Hash(recoveryCode));

            var ownerId = Database.ScalarLong(connection, "SELECT id FROM employees ORDER BY id LIMIT 1;");
            if (ownerId == 0)
            {
                Database.Exec(connection, """
                    INSERT INTO employees (name, commission_percent, created_at)
                    VALUES (@name, 40, @now);
                    """, c =>
                {
                    c.Parameters.AddWithValue("@name", owner);
                    c.Parameters.AddWithValue("@now", Timestamp());
                });
                ownerId = Database.ScalarLong(connection, "SELECT last_insert_rowid();");
            }
            else
            {
                Database.Exec(connection, "UPDATE employees SET name = @name, active = 1 WHERE id = @id;", c =>
                {
                    c.Parameters.AddWithValue("@name", owner);
                    c.Parameters.AddWithValue("@id", ownerId);
                });
            }

            var hasSales = Database.ScalarInt(connection, "SELECT COUNT(*) FROM sales;") > 0;
            if (hasSales)
            {
                Database.Exec(connection,
                    "UPDATE employees SET active = CASE WHEN id = @owner THEN 1 ELSE 0 END;", c =>
                    {
                        c.Parameters.AddWithValue("@owner", ownerId);
                    });
            }
            else
            {
                Database.Exec(connection, "DELETE FROM employees WHERE id <> @owner;", c =>
                {
                    c.Parameters.AddWithValue("@owner", ownerId);
                });
            }

            if (!request.UseExampleCatalog)
            {
                if (hasSales)
                {
                    Database.Exec(connection, "UPDATE services SET active = 0;");
                    Database.Exec(connection, "UPDATE products SET active = 0;");
                }
                else
                {
                    Database.Exec(connection, "DELETE FROM services;");
                    Database.Exec(connection, "DELETE FROM products;");
                }
            }

            Database.SetSetting(connection, "setup_complete", "1");
            Database.Commit(connection);
            return new SetupResult(true, business, true, recoveryCode);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public bool PinConfigured()
    {
        using var connection = _db.Open();
        return !string.IsNullOrWhiteSpace(Database.Setting(connection, "admin_pin_hash"));
    }

    public void SetPin(string? currentPin, string newPin)
    {
        if (!PinHasher.IsValid(newPin))
            throw new ValidationException("El PIN debe tener de 4 a 8 dígitos.");

        using var connection = _db.Open();
        var stored = Database.Setting(connection, "admin_pin_hash");
        if (!string.IsNullOrWhiteSpace(stored) && !PinHasher.Verify(currentPin, stored))
            throw new UnauthorizedException("El PIN actual no es correcto.");

        Database.SetSetting(connection, "admin_pin_hash", PinHasher.Hash(newPin));
    }

    public void ResetPinWithRecovery(PinRecoveryRequest request)
    {
        var code = new string((request.Code ?? string.Empty).Where(char.IsDigit).ToArray());
        if (!PinHasher.IsValid(code))
            throw new ValidationException("El código de recuperación debe tener 8 dígitos.");
        if (!PinHasher.IsValid(request.NewPin))
            throw new ValidationException("El PIN nuevo debe tener de 4 a 8 dígitos.");

        using var connection = _db.Open();
        var stored = Database.Setting(connection, "recovery_code_hash");
        if (string.IsNullOrWhiteSpace(stored))
            throw new ValidationException("Esta instalación no tiene código de recuperación. Contacta a soporte.");

        if (!PinHasher.Verify(code, stored))
            throw new UnauthorizedException("Código de recuperación incorrecto.");

        Database.SetSetting(connection, "admin_pin_hash", PinHasher.Hash(request.NewPin));
    }

    public RecoveryCodeResult GenerateRecoveryCode(string? currentPin)
    {
        RequirePin(currentPin);
        var code = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8");

        using var connection = _db.Open();
        Database.SetSetting(connection, "recovery_code_hash", PinHasher.Hash(code));
        return new RecoveryCodeResult(code);
    }

    public void RequirePin(string? pin)
    {
        using var connection = _db.Open();
        var stored = Database.Setting(connection, "admin_pin_hash");
        if (string.IsNullOrWhiteSpace(stored))
            throw new ValidationException("Configura un PIN de dueño en Ajustes antes de cerrar caja o liquidar comisiones.");
        if (!PinHasher.Verify(pin, stored))
            throw new UnauthorizedException("PIN incorrecto.");
    }

    public string BusinessName()
    {
        using var connection = _db.Open();
        return Database.Setting(connection, "business_name") ?? "Estilo Maestro";
    }

    public string SetBusinessName(string? name)
    {
        var clean = Clean(name, "El nombre del negocio es obligatorio.");
        using var connection = _db.Open();
        Database.SetSetting(connection, "business_name", clean);
        return clean;
    }

    public IReadOnlyList<ClientView> Clients(string? search = null)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.id, c.name, c.phone, c.notes,
                   (SELECT COUNT(*) FROM sales s WHERE s.client_id = c.id AND s.status = 'pagada') AS visits,
                   (SELECT COALESCE(SUM(s.total_cents), 0) FROM sales s
                    WHERE s.client_id = c.id AND s.status = 'pagada') AS total,
                   (SELECT MAX(s.created_at) FROM sales s
                    WHERE s.client_id = c.id AND s.status = 'pagada') AS last_visit
            FROM clients c
            ORDER BY c.name COLLATE NOCASE;
            """;
        using var reader = command.ExecuteReader();
        var list = new List<ClientView>();
        while (reader.Read())
        {
            list.Add(new ClientView(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.GetInt32(4), reader.GetInt64(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        if (string.IsNullOrWhiteSpace(search)) return list;
        var needle = Normalize(search);
        var phoneNeedle = new string(search.Where(char.IsDigit).ToArray());
        return list.Where(c =>
            Normalize(c.Name).Contains(needle) ||
            (phoneNeedle.Length > 0 &&
             new string(c.Phone.Where(char.IsDigit).ToArray()).Contains(phoneNeedle))).ToList();
    }

    public ClientView AddClient(ClientRequest request)
    {
        var name = Clean(request.Name, "El nombre del cliente es obligatorio.");
        var phone = request.Phone?.Trim() ?? string.Empty;
        var digits = new string(phone.Where(char.IsDigit).ToArray());

        using var connection = _db.Open();
        if (digits.Length > 0)
        {
            var exists = Database.ScalarInt(connection,
                "SELECT COUNT(*) FROM clients WHERE phone_digits = @phone;", c =>
                {
                    c.Parameters.AddWithValue("@phone", digits);
                });
            if (exists > 0)
                throw new ValidationException("Ya existe un cliente con ese teléfono.");
        }

        Database.Exec(connection, """
            INSERT INTO clients (name, phone, phone_digits, notes, created_at)
            VALUES (@name, @phone, @digits, @notes, @now);
            """, c =>
        {
            c.Parameters.AddWithValue("@name", name);
            c.Parameters.AddWithValue("@phone", phone);
            c.Parameters.AddWithValue("@digits", digits);
            c.Parameters.AddWithValue("@notes", request.Notes?.Trim() ?? string.Empty);
            c.Parameters.AddWithValue("@now", Timestamp());
        });

        var id = (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();");
        return Clients().First(c => c.Id == id);
    }

    public ClientHistoryView ClientHistory(int id)
    {
        var client = Clients().FirstOrDefault(c => c.Id == id)
            ?? throw new NotFoundException("El cliente no existe.");

        using var connection = _db.Open();
        var appointments = Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM appointments WHERE client_id = @id;", c =>
            {
                c.Parameters.AddWithValue("@id", id);
            });

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id FROM sales WHERE client_id = @id AND status = 'pagada'
            ORDER BY id DESC LIMIT 30;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        var ids = new List<int>();
        while (reader.Read()) ids.Add(reader.GetInt32(0));

        return new ClientHistoryView(
            client, appointments,
            ids.Select(saleId => ReadSale(connection, saleId)!).ToList());
    }

    public IReadOnlyList<EmployeeView> Employees()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, commission_percent, active FROM employees ORDER BY active DESC, name;";
        using var reader = command.ExecuteReader();
        var list = new List<EmployeeView>();
        while (reader.Read())
        {
            list.Add(new EmployeeView(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3) == 1));
        }
        return list;
    }

    public EmployeeView AddEmployee(EmployeeRequest request)
    {
        var name = Clean(request.Name, "El nombre del empleado es obligatorio.");
        var percent = CheckPercent(request.CommissionPercent);
        using var connection = _db.Open();
        Database.Exec(connection,
            "INSERT INTO employees (name, commission_percent, created_at) VALUES (@name, @pct, @now);",
            c =>
            {
                c.Parameters.AddWithValue("@name", name);
                c.Parameters.AddWithValue("@pct", percent);
                c.Parameters.AddWithValue("@now", Timestamp());
            });
        return new EmployeeView((int)Database.ScalarLong(connection, "SELECT last_insert_rowid();"), name, percent, true);
    }

    public void SetEmployeeActive(int id, bool active)
    {
        using var connection = _db.Open();
        Database.Exec(connection, "UPDATE employees SET active = @active WHERE id = @id;", c =>
        {
            c.Parameters.AddWithValue("@active", active ? 1 : 0);
            c.Parameters.AddWithValue("@id", id);
        });
    }

    public IReadOnlyList<ServiceView> Services()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, price_cents, commission_percent, duration_minutes, active
            FROM services ORDER BY active DESC, name;
            """;
        using var reader = command.ExecuteReader();
        var list = new List<ServiceView>();
        while (reader.Read())
        {
            list.Add(new ServiceView(
                reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2),
                reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5) == 1));
        }
        return list;
    }

    public ServiceView AddService(ServiceRequest request)
    {
        var name = Clean(request.Name, "El nombre del servicio es obligatorio.");
        if (request.PriceCents < 0) throw new ValidationException("El precio no puede ser negativo.");
        var percent = CheckPercent(request.CommissionPercent);
        if (request.DurationMinutes is < 5 or > 480)
            throw new ValidationException("La duración debe estar entre 5 y 480 minutos.");

        using var connection = _db.Open();
        Database.Exec(connection, """
            INSERT INTO services (name, price_cents, commission_percent, duration_minutes)
            VALUES (@name, @price, @pct, @minutes);
            """, c =>
        {
            c.Parameters.AddWithValue("@name", name);
            c.Parameters.AddWithValue("@price", request.PriceCents);
            c.Parameters.AddWithValue("@pct", percent);
            c.Parameters.AddWithValue("@minutes", request.DurationMinutes);
        });
        return new ServiceView(
            (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();"),
            name, request.PriceCents, percent, request.DurationMinutes, true);
    }

    public void SetServiceActive(int id, bool active)
    {
        using var connection = _db.Open();
        Database.Exec(connection, "UPDATE services SET active = @active WHERE id = @id;", c =>
        {
            c.Parameters.AddWithValue("@active", active ? 1 : 0);
            c.Parameters.AddWithValue("@id", id);
        });
    }

    public IReadOnlyList<ProductView> Products()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, price_cents, stock, commission_percent, active
            FROM products ORDER BY active DESC, name;
            """;
        using var reader = command.ExecuteReader();
        var list = new List<ProductView>();
        while (reader.Read())
        {
            list.Add(new ProductView(
                reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2),
                reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5) == 1));
        }
        return list;
    }

    public ProductView AddProduct(ProductRequest request)
    {
        var name = Clean(request.Name, "El nombre del producto es obligatorio.");
        if (request.PriceCents < 0) throw new ValidationException("El precio no puede ser negativo.");
        if (request.Stock < 0) throw new ValidationException("El stock no puede ser negativo.");
        var percent = CheckPercent(request.CommissionPercent);

        using var connection = _db.Open();
        Database.Exec(connection, """
            INSERT INTO products (name, price_cents, stock, commission_percent)
            VALUES (@name, @price, @stock, @pct);
            """, c =>
        {
            c.Parameters.AddWithValue("@name", name);
            c.Parameters.AddWithValue("@price", request.PriceCents);
            c.Parameters.AddWithValue("@stock", request.Stock);
            c.Parameters.AddWithValue("@pct", percent);
        });
        return new ProductView(
            (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();"),
            name, request.PriceCents, request.Stock, percent, true);
    }

    public void SetProductActive(int id, bool active)
    {
        using var connection = _db.Open();
        Database.Exec(connection, "UPDATE products SET active = @active WHERE id = @id;", c =>
        {
            c.Parameters.AddWithValue("@active", active ? 1 : 0);
            c.Parameters.AddWithValue("@id", id);
        });
    }

    public IReadOnlyList<AppointmentView> Appointments(string date)
    {
        var day = ParseDate(date);
        using var connection = _db.Open();
        return ReadAppointments(connection, day.ToString("yyyy-MM-dd"));
    }

    public AppointmentView AddAppointment(AppointmentRequest request)
    {
        var starts = ParseLocalDateTime(request.StartsAt);
        using var connection = _db.Open();
        var name = ResolveClientName(connection, request.ClientId, request.ClientName);
        if (name.Length == 0)
            throw new ValidationException("El nombre del cliente es obligatorio.");

        var employee = Database.ScalarText(connection,
            "SELECT name FROM employees WHERE id = @id AND active = 1;", c =>
            {
                c.Parameters.AddWithValue("@id", request.EmployeeId);
            }) ?? throw new ValidationException("El empleado no existe o está inactivo.");

        if (request.ServiceId is not { } serviceId)
            throw new ValidationException("Elige un servicio para el turno.");

        var service = ReadService(connection, serviceId)
            ?? throw new ValidationException("El servicio no existe o está inactivo.");
        var serviceName = service.Name;
        var startText = starts.ToString("yyyy-MM-dd HH:mm:ss");
        var endText = starts.AddMinutes(service.DurationMinutes).ToString("yyyy-MM-dd HH:mm:ss");

        var overlap = Database.ScalarInt(connection, """
            SELECT COUNT(*) FROM appointments a
            LEFT JOIN services s ON s.id = a.service_id
            WHERE a.employee_id = @employee AND a.status <> 'cancelado'
              AND a.starts_at < @end
              AND datetime(a.starts_at, '+' || COALESCE(s.duration_minutes, 30) || ' minutes') > @start;
            """, c =>
        {
            c.Parameters.AddWithValue("@employee", request.EmployeeId);
            c.Parameters.AddWithValue("@start", startText);
            c.Parameters.AddWithValue("@end", endText);
        });
        if (overlap > 0)
            throw new ValidationException($"Ese horario se empalma con otro turno de {employee}.");

        Database.Exec(connection, """
            INSERT INTO appointments
                (employee_id, client_name, client_phone, service_id, starts_at, status, notes, created_at, client_id)
            VALUES (@employee, @client, @phone, @service, @starts, 'pendiente', @notes, @now, @clientId);
            """, c =>
        {
            c.Parameters.AddWithValue("@employee", request.EmployeeId);
            c.Parameters.AddWithValue("@client", name);
            c.Parameters.AddWithValue("@clientId", (object?)request.ClientId ?? DBNull.Value);
            c.Parameters.AddWithValue("@phone", request.ClientPhone?.Trim() ?? string.Empty);
            c.Parameters.AddWithValue("@service", serviceId);
            c.Parameters.AddWithValue("@starts", startText);
            c.Parameters.AddWithValue("@notes", request.Notes?.Trim() ?? string.Empty);
            c.Parameters.AddWithValue("@now", Timestamp());
        });

        var id = (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();");
        return new AppointmentView(
            id, request.EmployeeId, employee, name, request.ClientPhone?.Trim() ?? string.Empty,
            serviceId, serviceName,
            starts.ToString("yyyy-MM-dd HH:mm:ss"), "pendiente",
            request.Notes?.Trim() ?? string.Empty, request.ClientId);
    }

    public void SetAppointmentStatus(int id, string status)
    {
        var clean = (status ?? string.Empty).Trim().ToLowerInvariant();
        if (clean == "cancelado")
            throw new ValidationException("Para cancelar un turno indica el motivo y quién cancela.");
        if (clean is not ("pendiente" or "atendido"))
            throw new ValidationException("El estado del turno no es válido.");

        using var connection = _db.Open();
        var affected = 0;
        Database.Exec(connection,
            "UPDATE appointments SET status = @status WHERE id = @id;", c =>
            {
                c.Parameters.AddWithValue("@status", clean);
                c.Parameters.AddWithValue("@id", id);
                affected = c.ExecuteNonQuery();
            });
        if (affected == 0) throw new NotFoundException("El turno no existe.");
    }

    public AppointmentView CancelAppointment(int id, AppointmentCancelRequest request)
    {
        var reason = Clean(request.Reason, "El motivo de cancelación es obligatorio.");
        var by = Clean(request.CancelledBy, "Indica quién cancela el turno.");

        using var connection = _db.Open();
        var status = Database.ScalarText(connection, "SELECT status FROM appointments WHERE id = @id;", c =>
        {
            c.Parameters.AddWithValue("@id", id);
        }) ?? throw new NotFoundException("El turno no existe.");

        if (status == "atendido")
            throw new ValidationException("Un turno atendido no se cancela; anula la venta si hace falta.");
        if (status == "cancelado")
            throw new ValidationException("El turno ya está cancelado.");

        var startsAt = Database.ScalarText(connection,
            "SELECT starts_at FROM appointments WHERE id = @id;", c =>
            {
                c.Parameters.AddWithValue("@id", id);
            })!;

        Database.Exec(connection, """
            UPDATE appointments
            SET status = 'cancelado', cancel_reason = @reason,
                cancelled_by = @by, cancelled_at = @now
            WHERE id = @id;
            """, c =>
        {
            c.Parameters.AddWithValue("@reason", reason);
            c.Parameters.AddWithValue("@by", by);
            c.Parameters.AddWithValue("@now", Timestamp());
            c.Parameters.AddWithValue("@id", id);
        });

        return ReadAppointments(connection, startsAt[..10]).First(a => a.Id == id);
    }

    public SaleView CreateSale(SaleRequest request)
    {
        var method = (request.PaymentMethod ?? string.Empty).Trim().ToLowerInvariant();
        if (!PaymentMethods.Contains(method))
            throw new ValidationException("El método de pago no es válido.");
        if (request.Lines is null || request.Lines.Count == 0)
            throw new ValidationException("La venta necesita al menos un servicio o producto.");

        var created = Timestamp();
        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var employeeName = Database.ScalarText(connection,
                "SELECT name FROM employees WHERE id = @id AND active = 1;", c =>
                {
                    c.Parameters.AddWithValue("@id", request.EmployeeId);
                }) ?? throw new ValidationException("El empleado no existe o está inactivo.");

            var clientName = ResolveClientName(connection, request.ClientId, request.ClientName);

            var lines = new List<PreparedLine>();
            foreach (var line in request.Lines)
            {
                var kind = (line.Kind ?? string.Empty).Trim().ToLowerInvariant();
                if (line.Quantity <= 0) throw new ValidationException("La cantidad debe ser mayor a cero.");

                if (kind == "servicio")
                {
                    if (line.Quantity != 1)
                        throw new ValidationException("Un servicio se cobra una vez por venta.");
                    var service = ReadService(connection, line.ReferenceId)
                        ?? throw new ValidationException("El servicio no existe o está inactivo.");
                    lines.Add(new PreparedLine(
                        "servicio", service.Id, service.Name, 1, service.Price,
                        service.CommissionPercent));
                }
                else if (kind == "producto")
                {
                    var product = ReadProduct(connection, line.ReferenceId)
                        ?? throw new ValidationException("El producto no existe o está inactivo.");
                    if (line.Quantity > product.Stock)
                        throw new ValidationException($"No hay stock suficiente de {product.Name}.");
                    lines.Add(new PreparedLine(
                        "producto", product.Id, product.Name, line.Quantity, product.Price,
                        product.CommissionPercent));
                }
                else
                {
                    throw new ValidationException("El tipo de línea no es válido.");
                }
            }

            var subtotal = lines.Sum(l => l.AmountCents);
            var discount = request.DiscountCents;
            var tip = request.TipCents;
            if (discount < 0 || tip < 0)
                throw new ValidationException("El descuento y la propina no pueden ser negativos.");
            if (discount > subtotal)
                throw new ValidationException("El descuento no puede superar el subtotal.");
            if (subtotal <= 0)
                throw new ValidationException("El total debe ser mayor a cero.");

            var finals = new List<FinalLine>(lines.Count);
            var pendingDiscount = discount;
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                var lineDiscount = index == lines.Count - 1
                    ? pendingDiscount
                    : (long)Math.Round((decimal)discount * line.AmountCents / subtotal,
                        MidpointRounding.AwayFromZero);
                lineDiscount = Math.Clamp(lineDiscount, 0, line.AmountCents);
                pendingDiscount -= lineDiscount;
                finals.Add(new FinalLine(
                    line,
                    lineDiscount,
                    Commission(line.AmountCents - lineDiscount, line.CommissionPercent)));
            }

            var total = subtotal - discount + tip;
            var commission = finals.Sum(f => f.CommissionCents);
            if (total <= 0) throw new ValidationException("El total debe ser mayor a cero.");

            Database.Exec(connection, """
                INSERT INTO sales
                    (employee_id, client_name, subtotal_cents, discount_cents, tip_cents,
                     total_cents, commission_cents, payment_method, status, appointment_id,
                     created_at, client_id)
                VALUES (@employee, @client, @subtotal, @discount, @tip, @total, @commission,
                        @method, 'pagada', @appointment, @now, @clientId);
                """, c =>
            {
                c.Parameters.AddWithValue("@employee", request.EmployeeId);
                c.Parameters.AddWithValue("@client", clientName);
                c.Parameters.AddWithValue("@clientId", (object?)request.ClientId ?? DBNull.Value);
                c.Parameters.AddWithValue("@subtotal", subtotal);
                c.Parameters.AddWithValue("@discount", discount);
                c.Parameters.AddWithValue("@tip", tip);
                c.Parameters.AddWithValue("@total", total);
                c.Parameters.AddWithValue("@commission", commission);
                c.Parameters.AddWithValue("@method", method);
                c.Parameters.AddWithValue("@appointment", (object?)request.AppointmentId ?? DBNull.Value);
                c.Parameters.AddWithValue("@now", created);
            });

            var saleId = (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();");
            var folio = $"E-{saleId:D6}";
            Database.Exec(connection, "UPDATE sales SET folio = @folio WHERE id = @id;", c =>
            {
                c.Parameters.AddWithValue("@folio", folio);
                c.Parameters.AddWithValue("@id", saleId);
            });

            foreach (var final in finals)
            {
                var line = final.Line;
                Database.Exec(connection, """
                    INSERT INTO sale_lines
                        (sale_id, kind, reference_id, description, quantity, unit_price_cents,
                         amount_cents, discount_cents, commission_percent, commission_cents)
                    VALUES (@sale, @kind, @reference, @description, @quantity, @price,
                            @amount, @discount, @percent, @commission);
                    """, c =>
                {
                    c.Parameters.AddWithValue("@sale", saleId);
                    c.Parameters.AddWithValue("@kind", line.Kind);
                    c.Parameters.AddWithValue("@reference", line.ReferenceId);
                    c.Parameters.AddWithValue("@description", line.Description);
                    c.Parameters.AddWithValue("@quantity", line.Quantity);
                    c.Parameters.AddWithValue("@price", line.UnitPriceCents);
                    c.Parameters.AddWithValue("@amount", line.AmountCents);
                    c.Parameters.AddWithValue("@discount", final.DiscountCents);
                    c.Parameters.AddWithValue("@percent", line.CommissionPercent);
                    c.Parameters.AddWithValue("@commission", final.CommissionCents);
                });

                if (line.Kind == "producto")
                {
                    Database.Exec(connection, "UPDATE products SET stock = stock - @qty WHERE id = @id;", c =>
                    {
                        c.Parameters.AddWithValue("@qty", line.Quantity);
                        c.Parameters.AddWithValue("@id", line.ReferenceId);
                    });
                    Database.Exec(connection, """
                        INSERT INTO stock_movements (product_id, quantity, kind, reason, created_at)
                        VALUES (@product, @quantity, 'venta', @reason, @now);
                        """, c =>
                    {
                        c.Parameters.AddWithValue("@product", line.ReferenceId);
                        c.Parameters.AddWithValue("@quantity", -line.Quantity);
                        c.Parameters.AddWithValue("@reason", $"Venta {folio}");
                        c.Parameters.AddWithValue("@now", created);
                    });
                }
            }

            if (request.AppointmentId is { } appointmentId)
            {
                Database.Exec(connection,
                    "UPDATE appointments SET status = 'atendido' WHERE id = @id;", c =>
                    {
                        c.Parameters.AddWithValue("@id", appointmentId);
                    });
            }

            Database.Commit(connection);
            return ReadSale(connection, saleId)
                ?? throw new InvalidOperationException("La venta se guardó pero no se pudo leer.");
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public SaleView? Sale(int id)
    {
        using var connection = _db.Open();
        return ReadSale(connection, id);
    }

    public IReadOnlyList<SaleView> Sales(string date)
    {
        var day = ParseDate(date);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id FROM sales
            WHERE created_at >= @from AND created_at < @to
            ORDER BY id DESC;
            """;
        command.Parameters.AddWithValue("@from", day.ToString("yyyy-MM-dd") + " 00:00:00");
        command.Parameters.AddWithValue("@to", day.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00");
        using var reader = command.ExecuteReader();
        var ids = new List<int>();
        while (reader.Read()) ids.Add(reader.GetInt32(0));
        return ids.Select(id => ReadSale(connection, id)!).ToList();
    }

    public DashboardView Dashboard(string date)
    {
        var day = ParseDate(date);
        using var connection = _db.Open();
        var summary = ReadCash(connection, day);
        var appointments = ReadAppointments(connection, day.ToString("yyyy-MM-dd"));

        return new DashboardView(
            day.ToString("yyyy-MM-dd"),
            summary.CashSalesCents + summary.CardSalesCents + summary.TransferSalesCents,
            Database.ScalarLong(connection, """
                SELECT COALESCE(SUM(commission_cents), 0) FROM sales
                WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
                """, c =>
            {
                c.Parameters.AddWithValue("@from", day.ToString("yyyy-MM-dd") + " 00:00:00");
                c.Parameters.AddWithValue("@to", day.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00");
            }),
            summary.CashSalesCents,
            summary.SalesCount,
            appointments.Count(a => a.Status == "pendiente"),
            appointments.Count(a => a.Status == "atendido"),
            appointments.Where(a => a.Status == "pendiente").Take(5).ToList(),
            LowStockCount());
    }

    public IReadOnlyList<CommissionView> Commissions(string from, string to)
    {
        var start = ParseDate(from);
        var end = ParseDate(to);
        if (end < start) throw new ValidationException("La fecha final no puede ser menor a la inicial.");

        using var connection = _db.Open();
        var result = new List<CommissionView>();
        foreach (var employee in Employees())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COALESCE(SUM(l.amount_cents), 0),
                       COALESCE(SUM(CASE WHEN l.kind = 'servicio' THEN 1 ELSE 0 END), 0),
                       COALESCE(SUM(l.commission_cents), 0)
                FROM sale_lines l
                JOIN sales s ON s.id = l.sale_id
                WHERE s.status = 'pagada'
                  AND s.employee_id = @employee
                  AND s.created_at >= @from AND s.created_at < @to;
                """;
            command.Parameters.AddWithValue("@employee", employee.Id);
            command.Parameters.AddWithValue("@from", start.ToString("yyyy-MM-dd") + " 00:00:00");
            command.Parameters.AddWithValue("@to", end.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00");
            using var reader = command.ExecuteReader();
            reader.Read();
            var sales = reader.GetInt64(0);
            var services = reader.GetInt32(1);
            var commission = reader.GetInt64(2);
            reader.Close();

            var paid = Database.ScalarLong(connection, """
                SELECT COALESCE(SUM(amount_cents), 0) FROM commission_payments
                WHERE employee_id = @employee AND paid_at >= @from AND paid_at < @to;
                """, c =>
            {
                c.Parameters.AddWithValue("@employee", employee.Id);
                c.Parameters.AddWithValue("@from", start.ToString("yyyy-MM-dd") + " 00:00:00");
                c.Parameters.AddWithValue("@to", end.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00");
            });

            var lastPaid = Database.ScalarText(connection,
                "SELECT MAX(paid_at) FROM commission_payments WHERE employee_id = @employee;", c =>
                {
                    c.Parameters.AddWithValue("@employee", employee.Id);
                });

            result.Add(new CommissionView(
                employee.Id, employee.Name, sales, services, commission, paid,
                Math.Max(0, commission - paid), lastPaid));
        }
        return result;
    }

    public CommissionView PayCommission(CommissionPaymentRequest request, string? pin)
    {
        RequirePin(pin);
        var start = ParseDate(request.FromDate);
        var end = ParseDate(request.ToDate);
        if (end < start) throw new ValidationException("La fecha final no puede ser menor a la inicial.");

        var report = Commissions(request.FromDate, request.ToDate)
            .FirstOrDefault(c => c.EmployeeId == request.EmployeeId)
            ?? throw new ValidationException("El empleado no existe.");
        if (report.PendingCents <= 0)
            throw new ValidationException("No hay comisión pendiente en ese periodo.");

        using var connection = _db.Open();
        Database.Exec(connection, """
            INSERT INTO commission_payments (employee_id, from_date, to_date, amount_cents, paid_at)
            VALUES (@employee, @from, @to, @amount, @now);
            """, c =>
        {
            c.Parameters.AddWithValue("@employee", request.EmployeeId);
            c.Parameters.AddWithValue("@from", start.ToString("yyyy-MM-dd"));
            c.Parameters.AddWithValue("@to", end.ToString("yyyy-MM-dd"));
            c.Parameters.AddWithValue("@amount", report.PendingCents);
            c.Parameters.AddWithValue("@now", Timestamp());
        });

        return Commissions(request.FromDate, request.ToDate)
            .First(c => c.EmployeeId == request.EmployeeId);
    }

    public int LowStockCount()
    {
        using var connection = _db.Open();
        return Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM products WHERE active = 1 AND stock <= 3;");
    }

    public ProductView Restock(int productId, RestockRequest request)
    {
        if (request.Quantity <= 0)
            throw new ValidationException("La cantidad a reponer debe ser mayor a cero.");

        using var connection = _db.Open();
        var product = ReadProduct(connection, productId)
            ?? throw new ValidationException("El producto no existe o está inactivo.");

        Database.BeginImmediate(connection);
        try
        {
            Database.Exec(connection, "UPDATE products SET stock = stock + @quantity WHERE id = @id;", c =>
            {
                c.Parameters.AddWithValue("@quantity", request.Quantity);
                c.Parameters.AddWithValue("@id", productId);
            });
            Database.Exec(connection, """
                INSERT INTO stock_movements (product_id, quantity, kind, reason, created_at)
                VALUES (@product, @quantity, 'reposicion', @reason, @now);
                """, c =>
            {
                c.Parameters.AddWithValue("@product", productId);
                c.Parameters.AddWithValue("@quantity", request.Quantity);
                c.Parameters.AddWithValue("@reason", request.Reason?.Trim() ?? string.Empty);
                c.Parameters.AddWithValue("@now", Timestamp());
            });
            Database.Commit(connection);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }

        return Products().First(p => p.Id == productId);
    }

    public CashSummary Cash(string date)
    {
        var day = ParseDate(date);
        using var connection = _db.Open();
        return ReadCash(connection, day);
    }

    public CashMovementView AddCashMovement(CashMovementRequest request)
    {
        var kind = (request.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (!CashKinds.Contains(kind)) throw new ValidationException("El movimiento de caja no es válido.");
        if (request.AmountCents <= 0) throw new ValidationException("El monto debe ser mayor a cero.");

        using var connection = _db.Open();
        Database.Exec(connection, """
            INSERT INTO cash_movements (kind, amount_cents, reason, created_at)
            VALUES (@kind, @amount, @reason, @now);
            """, c =>
        {
            c.Parameters.AddWithValue("@kind", kind);
            c.Parameters.AddWithValue("@amount", request.AmountCents);
            c.Parameters.AddWithValue("@reason", request.Reason?.Trim() ?? string.Empty);
            c.Parameters.AddWithValue("@now", Timestamp());
        });

        return new CashMovementView(
            (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();"),
            kind, request.AmountCents, request.Reason?.Trim() ?? string.Empty, Timestamp());
    }

    public CashClosingView CloseCash(string date, CashCloseRequest request, string? pin)
    {
        RequirePin(pin);
        var day = ParseDate(date);
        if (request.CountedCents < 0) throw new ValidationException("El efectivo contado no puede ser negativo.");

        using var connection = _db.Open();
        var summary = ReadCash(connection, day);
        if (summary.Closing is not null)
            throw new ValidationException("Ese día ya tiene un corte cerrado.");

        var difference = request.CountedCents - summary.ExpectedCents;
        Database.Exec(connection, """
            INSERT INTO cash_closings
                (business_date, expected_cents, counted_cents, difference_cents, notes, created_at)
            VALUES (@date, @expected, @counted, @difference, @notes, @now);
            """, c =>
        {
            c.Parameters.AddWithValue("@date", day.ToString("yyyy-MM-dd"));
            c.Parameters.AddWithValue("@expected", summary.ExpectedCents);
            c.Parameters.AddWithValue("@counted", request.CountedCents);
            c.Parameters.AddWithValue("@difference", difference);
            c.Parameters.AddWithValue("@notes", request.Notes?.Trim() ?? string.Empty);
            c.Parameters.AddWithValue("@now", Timestamp());
        });

        return new CashClosingView(
            (int)Database.ScalarLong(connection, "SELECT last_insert_rowid();"),
            day.ToString("yyyy-MM-dd"), summary.ExpectedCents, request.CountedCents,
            difference, request.Notes?.Trim() ?? string.Empty, Timestamp());
    }

    public IReadOnlyList<CashClosingView> Closings(int limit = 10)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, business_date, expected_cents, counted_cents, difference_cents, notes, created_at
            FROM cash_closings ORDER BY business_date DESC LIMIT @limit;
            """;
        command.Parameters.AddWithValue("@limit", Math.Clamp(limit, 1, 100));
        using var reader = command.ExecuteReader();
        var list = new List<CashClosingView>();
        while (reader.Read())
        {
            list.Add(new CashClosingView(
                reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2),
                reader.GetInt64(3), reader.GetInt64(4), reader.GetString(5), reader.GetString(6)));
        }
        return list;
    }

    public IReadOnlyList<CashMovementView> CashMovements(string date)
    {
        var day = ParseDate(date);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, amount_cents, reason, created_at FROM cash_movements
            WHERE created_at >= @from AND created_at < @to ORDER BY id DESC;
            """;
        command.Parameters.AddWithValue("@from", day.ToString("yyyy-MM-dd") + " 00:00:00");
        command.Parameters.AddWithValue("@to", day.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00");
        using var reader = command.ExecuteReader();
        var list = new List<CashMovementView>();
        while (reader.Read())
        {
            list.Add(new CashMovementView(
                reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2),
                reader.GetString(3), reader.GetString(4)));
        }
        return list;
    }

    private CashSummary ReadCash(SqliteConnection connection, DateTime day)
    {
        var from = day.ToString("yyyy-MM-dd") + " 00:00:00";
        var to = day.AddDays(1).ToString("yyyy-MM-dd") + " 00:00:00";

        long Sales(string method) => Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(total_cents), 0) FROM sales
            WHERE status = 'pagada' AND payment_method = @method
              AND created_at >= @from AND created_at < @to;
            """, c =>
        {
            c.Parameters.AddWithValue("@method", method);
            c.Parameters.AddWithValue("@from", from);
            c.Parameters.AddWithValue("@to", to);
        });

        long Movements(string kind) => Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(amount_cents), 0) FROM cash_movements
            WHERE kind = @kind AND created_at >= @from AND created_at < @to;
            """, c =>
        {
            c.Parameters.AddWithValue("@kind", kind);
            c.Parameters.AddWithValue("@from", from);
            c.Parameters.AddWithValue("@to", to);
        });

        var cash = Sales("efectivo");
        var card = Sales("tarjeta");
        var transfer = Sales("transferencia");
        var fund = Movements("fondo");
        var income = Movements("ingreso");
        var expenses = Movements("gasto");
        var withdrawals = Movements("retiro");
        var expected = cash + fund + income - expenses - withdrawals;

        var count = (int)Database.ScalarLong(connection, """
            SELECT COUNT(*) FROM sales
            WHERE status = 'pagada' AND created_at >= @from AND created_at < @to;
            """, c =>
        {
            c.Parameters.AddWithValue("@from", from);
            c.Parameters.AddWithValue("@to", to);
        });

        CashClosingView? closing = null;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, business_date, expected_cents, counted_cents, difference_cents, notes, created_at
                FROM cash_closings WHERE business_date = @date;
                """;
            command.Parameters.AddWithValue("@date", day.ToString("yyyy-MM-dd"));
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                closing = new CashClosingView(
                    reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2),
                    reader.GetInt64(3), reader.GetInt64(4), reader.GetString(5), reader.GetString(6));
            }
        }

        return new CashSummary(
            day.ToString("yyyy-MM-dd"), cash, card, transfer, income, expenses,
            withdrawals, expected, count, closing);
    }

    private static IReadOnlyList<AppointmentView> ReadAppointments(SqliteConnection connection, string day)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.id, a.employee_id, e.name, a.client_name, a.client_phone, a.service_id,
                   COALESCE(s.name, ''), a.starts_at, a.status, a.notes, a.client_id,
                   a.cancel_reason, a.cancelled_by, a.cancelled_at
            FROM appointments a
            JOIN employees e ON e.id = a.employee_id
            LEFT JOIN services s ON s.id = a.service_id
            WHERE a.starts_at >= @from AND a.starts_at < @to
            ORDER BY a.starts_at, a.id;
            """;
        command.Parameters.AddWithValue("@from", day + " 00:00:00");
        command.Parameters.AddWithValue("@to", day + " 23:59:59");
        using var reader = command.ExecuteReader();
        var list = new List<AppointmentView>();
        while (reader.Read())
        {
            list.Add(new AppointmentView(
                reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.GetString(6), reader.GetString(7), reader.GetString(8), reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetInt32(10),
                reader.GetString(11), reader.GetString(12),
                reader.IsDBNull(13) ? null : reader.GetString(13)));
        }
        return list;
    }

    private static SaleView? ReadSale(SqliteConnection connection, int id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.id, s.folio, s.employee_id, e.name, s.client_name,
                   s.subtotal_cents, s.discount_cents, s.tip_cents, s.total_cents,
                   s.commission_cents, s.payment_method, s.status, s.created_at
            FROM sales s JOIN employees e ON e.id = s.employee_id
            WHERE s.id = @id;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        var sale = new SaleView(
            reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3),
            reader.GetString(4), reader.GetInt64(5), reader.GetInt64(6), reader.GetInt64(7),
            reader.GetInt64(8), reader.GetInt64(9), reader.GetString(10),
            reader.GetString(11), reader.GetString(12), []);
        reader.Close();

        using var linesCommand = connection.CreateCommand();
        linesCommand.CommandText = """
            SELECT id, kind, reference_id, description, quantity, unit_price_cents,
                   amount_cents, discount_cents, commission_percent, commission_cents
            FROM sale_lines WHERE sale_id = @id ORDER BY id;
            """;
        linesCommand.Parameters.AddWithValue("@id", id);
        using var linesReader = linesCommand.ExecuteReader();
        var lines = new List<SaleLineView>();
        while (linesReader.Read())
        {
            lines.Add(new SaleLineView(
                linesReader.GetInt32(0), linesReader.GetString(1), linesReader.GetInt32(2),
                linesReader.GetString(3), linesReader.GetInt32(4), linesReader.GetInt64(5),
                linesReader.GetInt64(6), linesReader.GetInt32(8), linesReader.GetInt64(9),
                linesReader.GetInt64(7)));
        }

        return sale with { Lines = lines };
    }

    private static (int Id, string Name, long Price, int CommissionPercent, int DurationMinutes)? ReadService(
        SqliteConnection connection, int id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, price_cents, commission_percent, duration_minutes FROM services
            WHERE id = @id AND active = 1;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? (reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt32(3), reader.GetInt32(4))
            : null;
    }

    private static (int Id, string Name, long Price, int Stock, int CommissionPercent)? ReadProduct(
        SqliteConnection connection, int id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, price_cents, stock, commission_percent FROM products
            WHERE id = @id AND active = 1;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? (reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt32(3), reader.GetInt32(4))
            : null;
    }

    private static long Commission(long amount, int percent) => (amount * percent + 50) / 100;

    private static string ResolveClientName(SqliteConnection connection, int? clientId, string? fallback)
    {
        if (clientId is not { } id) return fallback?.Trim() ?? string.Empty;
        return Database.ScalarText(connection, "SELECT name FROM clients WHERE id = @id;", c =>
        {
            c.Parameters.AddWithValue("@id", id);
        }) ?? throw new ValidationException("El cliente no existe.");
    }

    private static string Normalize(string value)
    {
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        var builder = new System.Text.StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character)
                != System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }
        return builder.ToString();
    }

    private static int CheckPercent(int percent) =>
        percent is >= 0 and <= 100
            ? percent
            : throw new ValidationException("La comisión debe estar entre 0 y 100.");

    private static string Clean(string? value, string message)
    {
        var clean = value?.Trim() ?? string.Empty;
        return clean.Length > 0 ? clean : throw new ValidationException(message);
    }

    private string Timestamp() => _now().ToString("yyyy-MM-dd HH:mm:ss");

    private static DateTime ParseDate(string value)
    {
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            throw new ValidationException("La fecha debe tener el formato yyyy-MM-dd.");
        }
        return date;
    }

    private static DateTime ParseLocalDateTime(string value)
    {
        string[] formats = ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss"];
        return DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)
            ? date
            : throw new ValidationException("La fecha y hora del turno no son válidas.");
    }

    private sealed record FinalLine(PreparedLine Line, long DiscountCents, long CommissionCents);

    private sealed record PreparedLine(
        string Kind, int ReferenceId, string Description, int Quantity,
        long UnitPriceCents, int CommissionPercent)
    {
        public long AmountCents => UnitPriceCents * Quantity;
        public long CommissionCents => Commission(AmountCents, CommissionPercent);
    }
}
