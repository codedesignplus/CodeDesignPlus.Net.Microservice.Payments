namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A bank was added to the catalog of a country (pendings/809).
/// </summary>
[EventKey<BanksAggregate>(1, "BankCreatedDomainEvent")]
public class BankCreatedDomainEvent(
    Guid aggregateId,
    string country,
    string code,
    string name,
    bool isElectronicDeposit,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// ISO 3166-1 alpha-2 country of the bank.
    /// </summary>
    public string Country { get; } = country;

    /// <summary>
    /// The clearing code of the bank in its country.
    /// </summary>
    public string Code { get; } = code;

    /// <summary>
    /// The name of the bank.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Whether it is an electronic deposit or a wallet.
    /// </summary>
    public bool IsElectronicDeposit { get; } = isElectronicDeposit;

    /// <summary>
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The bank.</param>
    /// <param name="country">The country.</param>
    /// <param name="code">The clearing code.</param>
    /// <param name="name">The name.</param>
    /// <param name="isElectronicDeposit">Whether it is an electronic deposit.</param>
    /// <returns>The event.</returns>
    public static BankCreatedDomainEvent Create(Guid aggregateId, string country, string code, string name, bool isElectronicDeposit)
    {
        return new BankCreatedDomainEvent(aggregateId, country, code, name, isElectronicDeposit);
    }
}
