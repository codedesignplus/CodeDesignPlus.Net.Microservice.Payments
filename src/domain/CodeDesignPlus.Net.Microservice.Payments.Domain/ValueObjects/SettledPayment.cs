using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// A payment of this service that the provider paid out inside a settlement, with what the provider kept of it.
/// </summary>
/// <param name="PaymentId">The payment in this service.</param>
/// <param name="ProviderTransactionId">Id of its transaction at the provider.</param>
/// <param name="Module">The module that charged it.</param>
/// <param name="ReferenceId">The id of what was charged in that module.</param>
/// <param name="GrossAmount">What the payer paid.</param>
/// <param name="Fee">The commission the provider kept, without its tax.</param>
/// <param name="FeeTax">The tax on the commission.</param>
/// <param name="NetAmount">What the provider paid out of it: the gross less the commission and its tax, as the provider reports it.</param>
public sealed record SettledPayment(Guid PaymentId, string ProviderTransactionId, string Module, Guid ReferenceId, Money GrossAmount, Money Fee, Money FeeTax, Money NetAmount);
