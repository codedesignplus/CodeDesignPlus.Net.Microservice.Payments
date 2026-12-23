using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands;

/// <summary>
/// The bank account of a beneficiary as the screen or the calling product sends it, before sealing it.
/// </summary>
/// <param name="BankCode">The bank: its clearing code in the catalog of banks of the country.</param>
/// <param name="BankName">The name of the bank as sent; the catalog's name replaces it.</param>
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
public sealed record BeneficiaryAccountInput(string BankCode, string? BankName, AccountType AccountType, string AccountNumber, string DocumentType, string DocumentNumber, string HolderName, bool IsLegalEntity, string? Email, string Country, string Currency, string? SwiftBic, string? Iban, string? RoutingNumber)
{
    /// <summary>
    /// Never prints the number nor the document.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(BeneficiaryAccountInput)} {{ BankCode = {BankCode} }}";
}

/// <summary>
/// Turns the account a client sends into the one a beneficiary stores: the bank checked against the catalog of banks of
/// its country, and the number sealed.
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
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">When the bank is not an active bank of the catalog of the country.</exception>
    Task<BeneficiaryBankAccount> BuildAsync(Guid tenant, BeneficiaryAccountInput input, CancellationToken cancellationToken);
}

/// <summary>
/// Turns the account a client sends into the one a beneficiary stores.
/// </summary>
/// <remarks>
/// The bank is always one of the catalog of the country, whether the tenant pays third parties through a gateway or not:
/// the account can be registered before any gateway is connected, and whether the gateway pays to that bank is decided
/// when quoting and paying (pendings/809).
/// </remarks>
public sealed class BeneficiaryAccountBuilder(IBankRepository banks, IBeneficiaryAccountNumbers accountNumbers) : IBeneficiaryAccountBuilder
{
    /// <inheritdoc/>
    public async Task<BeneficiaryBankAccount> BuildAsync(Guid tenant, BeneficiaryAccountInput input, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(input, Errors.InvalidRequest);
        ApplicationGuard.IsNullOrEmpty(input.BankCode, Errors.BeneficiaryBankIsNotListed);
        ApplicationGuard.IsNullOrEmpty(input.Country, Errors.BeneficiaryBankIsNotListed);

        var bank = await banks.FindByCodeAsync(input.Country, input.BankCode, cancellationToken);

        ApplicationGuard.IsTrue(bank is null || !bank.IsActive, Errors.BeneficiaryBankIsNotListed);

        var (sealedNumber, hint) = await accountNumbers.SealAsync(tenant, input.AccountNumber, cancellationToken);

        return new BeneficiaryBankAccount(bank!.Code, bank.Name, input.AccountType, sealedNumber, hint, input.DocumentType, input.DocumentNumber, input.HolderName, input.IsLegalEntity, input.Email, input.Country, input.Currency, input.SwiftBic, input.Iban, input.RoutingNumber);
    }
}
