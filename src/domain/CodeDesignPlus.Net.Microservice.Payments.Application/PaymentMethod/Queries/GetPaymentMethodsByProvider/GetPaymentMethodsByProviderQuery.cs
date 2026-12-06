using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentMethod.Queries.GetPaymentMethodsByProvider;

public record GetPaymentMethodsByProviderQuery(string Provider, List<TypePaymentMethod> Methods) : IQuery<List<PaymentMethodDto>>;

