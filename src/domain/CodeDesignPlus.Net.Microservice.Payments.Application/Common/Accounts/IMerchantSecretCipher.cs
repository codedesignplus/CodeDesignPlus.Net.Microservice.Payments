using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;

/// <summary>
/// Encrypts and decrypts the secrets of the tenants' merchant accounts with the Vault. Only ciphertext is stored, and
/// the plain secrets live in memory for the one operation that needs them.
/// </summary>
public interface IMerchantSecretCipher
{
    /// <summary>
    /// Encrypts the secrets of a tenant's account in one batch, bound to that tenant.
    /// </summary>
    /// <param name="tenant">The tenant that owns the account; a ciphertext of one tenant cannot be decrypted as another's.</param>
    /// <param name="secrets">The secrets in clear, by the key the gateway declares.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ciphertext of each secret, by the same key.</returns>
    Task<Dictionary<string, string>> SealAsync(Guid tenant, IReadOnlyDictionary<string, string> secrets, CancellationToken cancellationToken);

    /// <summary>
    /// Decrypts the secrets of a tenant's account in one batch for the operation at hand. Never log the result.
    /// </summary>
    /// <param name="tenant">The tenant that owns the account.</param>
    /// <param name="ciphertexts">The ciphertext stored in the account, by key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The secrets in clear, by the same key.</returns>
    Task<CredentialValues> OpenAsync(Guid tenant, IReadOnlyDictionary<string, string> ciphertexts, CancellationToken cancellationToken);
}

/// <summary>
/// The platform's own merchant account, configured for the deployment instead of connected by a tenant.
/// </summary>
public interface IPlatformMerchantAccount
{
    /// <summary>
    /// The credentials of the platform's account.
    /// </summary>
    /// <returns>The credentials, or null when the deployment has no platform account configured.</returns>
    MerchantCredentials? Get();
}
