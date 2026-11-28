namespace TakiOneWUI.Shared.Results;

public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string InactiveAccount = "INACTIVE_ACCOUNT";
    public const string SetupAlreadyCompleted = "SETUP_ALREADY_COMPLETED";
    public const string SetupRequired = "SETUP_REQUIRED";
    public const string InsufficientStock = "INSUFFICIENT_STOCK";
    public const string InsufficientCash = "INSUFFICIENT_CASH";
    public const string CashSessionClosed = "CASH_SESSION_CLOSED";
    public const string CashSessionAlreadyOpen = "CASH_SESSION_ALREADY_OPEN";
    public const string InvalidOrderState = "INVALID_ORDER_STATE";
    public const string OverpaymentNotAllowed = "OVERPAYMENT_NOT_ALLOWED";
    public const string PaymentTerminalUnavailable = "PAYMENT_TERMINAL_UNAVAILABLE";
    public const string PaymentRejected = "PAYMENT_REJECTED";
    public const string PrinterUnavailable = "PRINTER_UNAVAILABLE";
    public const string LicenseInvalid = "LICENSE_INVALID";
    public const string ExternalServiceUnavailable = "EXTERNAL_SERVICE_UNAVAILABLE";
    public const string UnexpectedError = "UNEXPECTED_ERROR";
}
