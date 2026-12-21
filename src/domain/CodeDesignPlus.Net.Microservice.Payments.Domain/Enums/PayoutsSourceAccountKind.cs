namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

/// <summary>
/// What kind of account the payouts of a merchant leave from, whatever the gateway calls it.
/// </summary>
public enum PayoutsSourceAccountKind
{
    /// <summary>
    /// The gateway's own balance, where the collected money is: it has no bank, type nor number.
    /// </summary>
    GatewayWallet = 1,
    /// <summary>
    /// A bank account the merchant registered at the gateway.
    /// </summary>
    BankAccount = 2
}
