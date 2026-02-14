namespace PaymentOrchestration.Domain.Enums;

/// <summary>
/// Unified error code enumeration for the Payment Orchestration Engine.
/// Maps PSP-specific error codes to a standard set of error categories.
/// </summary>
public enum PoeErrorCode
{
    None,
    InsufficientFunds,
    CardExpired,
    CardDeclined,
    Timeout,
    ServerError,
    NetworkError,
    InvalidRequest,
    AuthenticationFailed,
    Unknown
}
