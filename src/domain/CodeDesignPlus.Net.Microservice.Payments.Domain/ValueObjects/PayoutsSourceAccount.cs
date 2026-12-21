namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// The gateway account the payouts of a merchant are paid from, as the gateway listed it when the tenant chose it.
/// </summary>
/// <param name="Id">Id of the account at the gateway (Wompi calls its own balance <c>WOMPI_ACCOUNT</c>).</param>
/// <param name="AccountType">Type of the account as the gateway names it, when it says it.</param>
/// <param name="BankName">Bank of the account, when it is a bank account.</param>
/// <param name="MaskedNumber">The number as the gateway masks it (for example <c>****7890</c>); never the whole number.</param>
public sealed record PayoutsSourceAccount(string Id, string? AccountType, string? BankName, string? MaskedNumber);
