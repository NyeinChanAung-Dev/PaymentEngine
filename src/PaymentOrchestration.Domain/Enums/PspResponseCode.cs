namespace PaymentOrchestration.Domain.Enums;

public enum PspResponseCode
{
    Approved,
    Declined_InsufficientFunds,
    Declined_CardExpired,
    Declined_Other,
    Error_Timeout,
    Error_ServerError,
    Error_NetworkError
}
