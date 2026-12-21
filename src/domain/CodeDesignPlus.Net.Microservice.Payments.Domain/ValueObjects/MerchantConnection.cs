namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// What a merchant account keeps of the collection credentials after they were validated against the gateway. Never
/// carries a secret in clear.
/// </summary>
/// <param name="Provider">Code of the gateway the credentials belong to, one of the catalog for the tenant's country.</param>
/// <param name="Environment">Gateway environment the credentials belong to.</param>
/// <param name="MerchantName">Name the gateway has for the merchant, shown so the tenant recognizes its account.</param>
/// <param name="Credentials">The collection credentials: the public ones in clear, the secret ones sealed.</param>
public sealed record MerchantConnection(string Provider, MerchantAccountEnvironment Environment, string? MerchantName, StoredCredentials Credentials);

/// <summary>
/// What a merchant account keeps of the payouts credentials after they were validated against the gateway, and the
/// gateway account the payouts are paid from.
/// </summary>
/// <param name="Credentials">The payouts credentials: the public ones in clear, the secret ones sealed.</param>
/// <param name="SourceAccount">The gateway account the payouts are paid from, chosen among the ones the gateway lists.</param>
public sealed record PayoutsConnection(StoredCredentials Credentials, PayoutsSourceAccount SourceAccount);
