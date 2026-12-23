namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A bank of the catalog changed its name, its legal id, its kind or whether it is active (pendings/809).
/// </summary>
[EventKey<BanksAggregate>(1, "BankUpdatedDomainEvent")]
public class BankUpdatedDomainEvent(
    Guid aggregateId,
    string country,
    string code,
    string name,
    bool isElectronicDeposit,
    bool isActive,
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
    /// Whether it is offered in the forms.
    /// </summary>
    public bool IsActive { get; } = isActive;

    /// <summary>
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The bank.</param>
    /// <param name="country">The country.</param>
    /// <param name="code">The clearing code.</param>
    /// <param name="name">The name.</param>
    /// <param name="isElectronicDeposit">Whether it is an electronic deposit.</param>
    /// <param name="isActive">Whether it is active.</param>
    /// <returns>The event.</returns>
    public static BankUpdatedDomainEvent Create(Guid aggregateId, string country, string code, string name, bool isElectronicDeposit, bool isActive)
    {
        return new BankUpdatedDomainEvent(aggregateId, country, code, name, isElectronicDeposit, isActive);
    }
}
