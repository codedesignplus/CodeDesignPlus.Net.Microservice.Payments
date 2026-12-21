using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

/// <summary>
/// Seals and opens the account number of a beneficiary with the tenant's Transit context, the same one that keeps the
/// secrets of its collection account (pendings/660, D9).
/// </summary>
public interface IBeneficiaryAccountNumbers
{
    /// <summary>
    /// Seals a number.
    /// </summary>
    /// <param name="tenant">The tenant: its context seals it, so it cannot be opened as another tenant's.</param>
    /// <param name="accountNumber">The number in clear.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ciphertext and the masked last four characters.</returns>
    Task<(string Sealed, string Hint)> SealAsync(Guid tenant, string accountNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a sealed number, only to send it to the gateway.
    /// </summary>
    /// <param name="tenant">The tenant that sealed it.</param>
    /// <param name="sealedNumber">The ciphertext.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number in clear.</returns>
    Task<string> OpenAsync(Guid tenant, string sealedNumber, CancellationToken cancellationToken);
}

/// <summary>
/// Seals and opens the account number of a beneficiary with <see cref="IMerchantSecretCipher"/>.
/// </summary>
public sealed class BeneficiaryAccountNumbers(IMerchantSecretCipher cipher) : IBeneficiaryAccountNumbers
{
    /// <summary>
    /// The key the number travels under in the batch the cipher seals.
    /// </summary>
    private const string Key = "accountNumber";

    /// <inheritdoc/>
    public async Task<(string Sealed, string Hint)> SealAsync(Guid tenant, string accountNumber, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountNumber);

        var number = accountNumber.Trim();
        var sealedNumbers = await cipher.SealAsync(tenant, new Dictionary<string, string> { [Key] = number }, cancellationToken);

        return (sealedNumbers[Key], PayoutsSourceAccount.MaskNumber(number)!);
    }

    /// <inheritdoc/>
    public async Task<string> OpenAsync(Guid tenant, string sealedNumber, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sealedNumber);

        var opened = await cipher.OpenAsync(tenant, new Dictionary<string, string> { [Key] = sealedNumber }, cancellationToken);

        return opened.Find(Key) ?? throw new InvalidOperationException("The account number of the beneficiary could not be opened.");
    }
}
