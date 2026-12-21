using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands;

/// <summary>
/// The bank account of a beneficiary as the screen or the calling product sends it, before sealing it.
/// </summary>
/// <param name="BankCode">The bank: the gateway's id when the tenant pays third parties through it.</param>
/// <param name="BankName">The name of the bank.</param>
/// <param name="AccountType">Savings or checking.</param>
/// <param name="AccountNumber">The number, in clear.</param>
/// <param name="DocumentType">The type of the holder's document.</param>
/// <param name="DocumentNumber">The number of the holder's document.</param>
/// <param name="HolderName">The holder.</param>
/// <param name="IsLegalEntity">Whether the holder is a company.</param>
/// <param name="Email">Where the gateway notifies the holder; optional.</param>
/// <param name="Country">ISO 3166-1 alpha-2 country.</param>
/// <param name="Currency">ISO 4217 currency.</param>
/// <param name="SwiftBic">SWIFT/BIC, optional.</param>
/// <param name="Iban">IBAN, optional.</param>
/// <param name="RoutingNumber">Routing number, optional.</param>
public sealed record BeneficiaryAccountInput(string BankCode, string BankName, AccountType AccountType, string AccountNumber, string DocumentType, string DocumentNumber, string HolderName, bool IsLegalEntity, string? Email, string Country, string Currency, string? SwiftBic, string? Iban, string? RoutingNumber)
{
    /// <summary>
    /// Never prints the number nor the document.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(BeneficiaryAccountInput)} {{ BankCode = {BankCode} }}";
}

/// <summary>
/// Turns the account a client sends into the one a beneficiary stores: the bank checked against the list of the gateway
/// the tenant pays through, and the number sealed.
/// </summary>
public interface IBeneficiaryAccountBuilder
{
    /// <summary>
    /// Builds the account.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="input">The account as sent.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The account to store.</returns>
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">When the tenant pays through a gateway and the bank is not in its list.</exception>
    Task<BeneficiaryBankAccount> BuildAsync(Guid tenant, BeneficiaryAccountInput input, CancellationToken cancellationToken);
}

/// <summary>
/// Turns the account a client sends into the one a beneficiary stores.
/// </summary>
/// <remarks>
/// When the tenant has payments to third parties connected, the bank must be one of the gateway's list (its id is what
/// the gateway takes) and the beneficiary remembers the gateway; otherwise the bank is stored as written and the
/// beneficiary cannot be paid through a gateway until it is edited (pendings/660, B2.1).
/// </remarks>
public sealed class BeneficiaryAccountBuilder(IPayoutConnections connections, IBeneficiaryAccountNumbers accountNumbers) : IBeneficiaryAccountBuilder
{
    /// <inheritdoc/>
    public async Task<BeneficiaryBankAccount> BuildAsync(Guid tenant, BeneficiaryAccountInput input, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(input, Errors.InvalidRequest);

        var connection = await connections.FindAsync(tenant, cancellationToken);

        string? provider = null;
        var bankName = input.BankName;

        if (connection is not null)
        {
            var banks = await connection.Gateway.GetBanksAsync(connection.Credentials, cancellationToken);
            var bank = banks.FirstOrDefault(x => string.Equals(x.Id, input.BankCode?.Trim(), StringComparison.OrdinalIgnoreCase));

            ApplicationGuard.IsNull(bank, Errors.BeneficiaryBankIsNotListed);

            provider = connection.Gateway.Code;
            bankName = bank!.Name;
        }

        var (sealedNumber, hint) = await accountNumbers.SealAsync(tenant, input.AccountNumber, cancellationToken);

        return new BeneficiaryBankAccount(input.BankCode!, bankName, input.AccountType, sealedNumber, hint, input.DocumentType, input.DocumentNumber, input.HolderName, input.IsLegalEntity, input.Email, provider, input.Country, input.Currency, input.SwiftBic, input.Iban, input.RoutingNumber);
    }
}
