namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A gateway was changed in the catalog of a country: its rates, its minimums or whether it is offered.
/// </summary>
[EventKey<PaymentGatewayCountryAggregate>(1, "PaymentGatewayCountryUpdatedDomainEvent")]
public class PaymentGatewayCountryUpdatedDomainEvent(
    Guid aggregateId,
    string gateway,
    string country,
    string currency,
    bool isOffered,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Code of the gateway.
    /// </summary>
    public string Gateway { get; } = gateway;

    /// <summary>
    /// ISO 3166-1 alpha-2 country.
    /// </summary>
    public string Country { get; } = country;

    /// <summary>
    /// ISO 4217 currency of the amounts.
    /// </summary>
    public string Currency { get; } = currency;

    /// <summary>
    /// Whether the tenants of the country can connect it.
    /// </summary>
    public bool IsOffered { get; } = isOffered;

    /// <summary>
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The entry.</param>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">The country.</param>
    /// <param name="currency">The currency.</param>
    /// <param name="isOffered">Whether it is offered.</param>
    /// <returns>The event.</returns>
    public static PaymentGatewayCountryUpdatedDomainEvent Create(Guid aggregateId, string gateway, string country, string currency, bool isOffered)
    {
        return new PaymentGatewayCountryUpdatedDomainEvent(aggregateId, gateway, country, currency, isOffered);
    }
}
