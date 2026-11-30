namespace EstiloService.Contracts;

public sealed record EmployeeView(int Id, string Name, int CommissionPercent, bool Active);

public sealed record ServiceView(
    int Id, string Name, long PriceCents, int CommissionPercent, int DurationMinutes, bool Active);

public sealed record ProductView(
    int Id, string Name, long PriceCents, int Stock, int CommissionPercent, bool Active);

public sealed record AppointmentView(
    int Id,
    int EmployeeId,
    string EmployeeName,
    string ClientName,
    string ClientPhone,
    int? ServiceId,
    string ServiceName,
    string StartsAt,
    string Status,
    string Notes);

public sealed record SaleLineView(
    int Id,
    string Kind,
    int ReferenceId,
    string Description,
    int Quantity,
    long UnitPriceCents,
    long AmountCents,
    int CommissionPercent,
    long CommissionCents);

public sealed record SaleView(
    int Id,
    string Folio,
    int EmployeeId,
    string EmployeeName,
    string ClientName,
    long TotalCents,
    long CommissionCents,
    string PaymentMethod,
    string Status,
    string CreatedAt,
    IReadOnlyList<SaleLineView> Lines);

public sealed record CommissionView(
    int EmployeeId,
    string EmployeeName,
    long SalesCents,
    int Services,
    long CommissionCents,
    long PaidCents,
    long PendingCents,
    string? LastPaidAt);

public sealed record CashMovementView(int Id, string Kind, long AmountCents, string Reason, string CreatedAt);

public sealed record CashSummary(
    string Date,
    long CashSalesCents,
    long CardSalesCents,
    long TransferSalesCents,
    long OtherIncomeCents,
    long ExpensesCents,
    long WithdrawalsCents,
    long ExpectedCents,
    int SalesCount,
    CashClosingView? Closing);

public sealed record CashClosingView(
    int Id,
    string Date,
    long ExpectedCents,
    long CountedCents,
    long DifferenceCents,
    string Notes,
    string CreatedAt);

public sealed record DashboardView(
    string Date,
    long SalesCents,
    long CommissionCents,
    long CashCents,
    int SalesCount,
    int AppointmentsPending,
    int AppointmentsDone,
    IReadOnlyList<AppointmentView> NextAppointments);

public sealed record AppointmentRequest(
    int EmployeeId,
    string ClientName,
    string? ClientPhone,
    int? ServiceId,
    string StartsAt,
    string? Notes);

public sealed record AppointmentStatusRequest(string Status);

public sealed record SaleLineRequest(string Kind, int ReferenceId, int Quantity);

public sealed record SaleRequest(
    int EmployeeId,
    string? ClientName,
    string PaymentMethod,
    int? AppointmentId,
    IReadOnlyList<SaleLineRequest> Lines);

public sealed record EmployeeRequest(string Name, int CommissionPercent);

public sealed record ServiceRequest(string Name, long PriceCents, int CommissionPercent, int DurationMinutes);

public sealed record ProductRequest(string Name, long PriceCents, int Stock, int CommissionPercent);

public sealed record ActiveRequest(bool Active);

public sealed record CashMovementRequest(string Kind, long AmountCents, string? Reason);

public sealed record CashCloseRequest(long CountedCents, string? Notes);

public sealed record CommissionPaymentRequest(int EmployeeId, string FromDate, string ToDate);

public sealed record PinChangeRequest(string? CurrentPin, string NewPin);

public sealed record SetupRequest(
    string BusinessName,
    string OwnerName,
    string Pin,
    bool UseExampleCatalog);

public sealed record SetupResult(bool SetupComplete, string BusinessName, bool PinConfigured);

public sealed record BusinessNameRequest(string Name);

public sealed class ValidationException(string message) : Exception(message);

public sealed class UnauthorizedException(string message) : Exception(message);

public sealed class NotFoundException(string message) : Exception(message);
