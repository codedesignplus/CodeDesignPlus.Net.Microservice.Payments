namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

/// <summary>
/// Where the money of a settlement went: out of the gateway to the tenant's bank, or into the gateway's own wallet.
/// </summary>
public enum SettlementDestination
{
    /// <summary>
    /// Out of the gateway, to the tenant's bank account: the settlement is announced, because the money left the gateway.
    /// </summary>
    BankAccount = 1,
    /// <summary>
    /// Into the gateway's own wallet of the tenant (the one its payouts leave from): the money never left the gateway, so the
    /// settlement is only recorded and not announced (Kappali pendings/660, B3.0).
    /// </summary>
    GatewayWallet = 2
}
