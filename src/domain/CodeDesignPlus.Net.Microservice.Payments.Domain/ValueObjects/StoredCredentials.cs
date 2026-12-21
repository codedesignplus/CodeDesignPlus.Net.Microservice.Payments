namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// A group of credentials of a gateway as the merchant account keeps them, by the key the gateway declares for each one
/// (for example <c>publicKey</c>).
/// </summary>
/// <remarks>
/// A secret is never stored in clear: <paramref name="Sealed"/> keeps only its ciphertext from the Vault's Transit engine,
/// bound to the tenant, and <paramref name="Hints"/> its last four characters, so the tenant can tell which one is
/// connected without the platform ever showing it again. A credential that is not secret (a public key) is kept whole in
/// <paramref name="Values"/>. Each ciphertext carries the version of the Transit key it was encrypted with, so rotating the
/// key keeps it readable.
/// </remarks>
/// <param name="Values">The credentials that are not secret, in clear.</param>
/// <param name="Sealed">The ciphertext of each secret credential.</param>
/// <param name="Hints">The last four characters of each secret credential.</param>
public sealed record StoredCredentials(Dictionary<string, string> Values, Dictionary<string, string> Sealed, Dictionary<string, string> Hints)
{
    /// <summary>
    /// Creates the stored form of a group of credentials after checking it.
    /// </summary>
    /// <param name="values">The credentials that are not secret, in clear.</param>
    /// <param name="sealedSecrets">The ciphertext of each secret credential.</param>
    /// <param name="hints">The last four characters of each secret credential.</param>
    /// <returns>The stored credentials.</returns>
    public static StoredCredentials Create(IReadOnlyDictionary<string, string>? values, IReadOnlyDictionary<string, string>? sealedSecrets, IReadOnlyDictionary<string, string>? hints)
    {
        var clear = new Dictionary<string, string>(values ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        var ciphertexts = new Dictionary<string, string>(sealedSecrets ?? new Dictionary<string, string>(), StringComparer.Ordinal);

        DomainGuard.IsTrue(clear.Count + ciphertexts.Count == 0, Errors.MerchantSecretsAreRequired);
        DomainGuard.IsTrue(ciphertexts.Values.Any(string.IsNullOrWhiteSpace) || clear.Values.Any(string.IsNullOrWhiteSpace), Errors.MerchantSecretsAreRequired);

        return new StoredCredentials(clear, ciphertexts, new Dictionary<string, string>(hints ?? new Dictionary<string, string>(), StringComparer.Ordinal));
    }

    /// <summary>
    /// Every key of the group, public and secret.
    /// </summary>
    public IEnumerable<string> Keys => (Values ?? []).Keys.Concat((Sealed ?? []).Keys);
}
