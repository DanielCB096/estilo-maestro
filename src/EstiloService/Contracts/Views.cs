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
    string Notes,
    int? ClientId = null,
    string CancelReason = "",
    string CancelledBy = "",
    string? CancelledAt = null);

public sealed record SaleLineView(
    int Id,
    string Kind,
    int ReferenceId,
    string Description,
    int Quantity,
    long UnitPriceCents,
    long AmountCents,
    int CommissionPercent,
    long CommissionCents,
    long DiscountCents = 0);

public sealed record SaleView(
    int Id,
    string Folio,
    int EmployeeId,
    string EmployeeName,
    string ClientName,
    long SubtotalCents,
    long DiscountCents,
    long TipCents,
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
    IReadOnlyList<AppointmentView> NextAppointments,
    int LowStockCount);

public sealed record ClientView(
    int Id,
    string Name,
    string Phone,
    string Notes,
    int Visits,
    long TotalCents,
    string? LastVisit);

public sealed record ClientHistoryView(
    ClientView Client,
    int Appointments,
    IReadOnlyList<SaleView> Sales);

public sealed record ClientRequest(string Name, string? Phone, string? Notes);

public sealed record RestockRequest(int Quantity, string? Reason);

public sealed record EmployeeReport(int EmployeeId, string Name, int Services, long SalesCents, long CommissionCents);

public sealed record ServiceReport(string Description, int Quantity, long AmountCents, long CommissionCents);

public sealed record DayReport(string Date, int Count, long SalesCents);

public sealed record ReportView(
    string From,
    string To,
    long SalesCents,
    long CommissionCents,
    long CashCents,
    long CardCents,
    long TransferCents,
    long DiscountCents,
    long TipCents,
    int SalesCount,
    long AverageTicketCents,
    int LowStockCount,
    IReadOnlyList<EmployeeReport> Employees,
    IReadOnlyList<ServiceReport> Services,
    IReadOnlyList<DayReport> Days);

public sealed record AppointmentRequest(
    int EmployeeId,
    string ClientName,
    string? ClientPhone,
    int? ServiceId,
    string StartsAt,
    string? Notes,
    int? ClientId = null);

public sealed record AppointmentStatusRequest(string Status);

public sealed record AppointmentCancelRequest(string? Reason, string? CancelledBy);

public sealed record SaleLineRequest(string Kind, int ReferenceId, int Quantity);

public sealed record SaleRequest(
    int EmployeeId,
    string? ClientName,
    string PaymentMethod,
    int? AppointmentId,
    IReadOnlyList<SaleLineRequest> Lines,
    int? ClientId = null,
    long DiscountCents = 0,
    long TipCents = 0);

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

public sealed record SetupResult(
    bool SetupComplete,
    string BusinessName,
    bool PinConfigured,
    string RecoveryCode = "");

public sealed record PinRecoveryRequest(string? Code, string NewPin);

public sealed record RecoveryCodeResult(string Code);

public sealed record RecoveryCodeRequest(string? CurrentPin);

public sealed record BusinessNameRequest(string Name);

public sealed class ValidationException(string message) : Exception(message);

public sealed class UnauthorizedException(string message) : Exception(message);

public sealed class NotFoundException(string message) : Exception(message);
