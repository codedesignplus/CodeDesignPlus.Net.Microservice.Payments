using CodeDesignPlus.Net.Exceptions;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// Validates against the gateway the collection credentials a tenant registers, before they are stored.
/// </summary>
public interface IMerchantCredentialsProvider : IPaymentProvider
{
    /// <summary>
    /// Checks the collection credentials against the gateway: that they name a merchant and that the gateway accepts them.
    /// </summary>
    /// <param name="credentials">The collection credentials in clear, already checked against the declaration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the credentials work, their environment and the merchant's name.</returns>
    Task<MerchantValidation> ValidateAsync(CredentialValues credentials, CancellationToken cancellationToken);
}

/// <summary>
/// The result of validating merchant keys against the provider.
/// </summary>
/// <param name="IsValid">Whether the provider accepted the keys.</param>
/// <param name="Environment">Environment the keys belong to, when it could be told.</param>
/// <param name="MerchantName">Name the provider has for the merchant.</param>
/// <param name="Reason">Why the keys were rejected, as an error of the catalog; null when they work.</param>
public sealed record MerchantValidation(bool IsValid, MerchantAccountEnvironment? Environment, string? MerchantName, Error? Reason);
