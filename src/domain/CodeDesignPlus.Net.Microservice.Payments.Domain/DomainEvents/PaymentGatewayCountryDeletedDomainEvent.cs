namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A gateway was removed from the catalog of a country.
/// </summary>
[EventKey<PaymentGatewayCountryAggregate>(1, "PaymentGatewayCountryDeletedDomainEvent")]
public class PaymentGatewayCountryDeletedDomainEvent(
    Guid aggregateId,
    string gateway,
    string country,
    string currency,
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
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The entry.</param>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">The country.</param>
    /// <param name="currency">The currency.</param>
    /// <returns>The event.</returns>
    public static PaymentGatewayCountryDeletedDomainEvent Create(Guid aggregateId, string gateway, string country, string currency)
    {
        return new PaymentGatewayCountryDeletedDomainEvent(aggregateId, gateway, country, currency);
    }
}
