namespace CodeDesignPlus.Net.Microservice.Payments.Application.Setup;

public static class MapsterConfigPayment
{
    public static void Configure()
    {
        TypeAdapterConfig<PaymentMethodAggregate, PaymentMethodDto>
            .NewConfig();

        TypeAdapterConfig<PaymentAggregate, PaymentDto>
            .NewConfig()
            .MapWith(src => new PaymentDto
            {
                Id = src.Id,
                Description = src.Description,
                SubTotal = src.SubTotal,
                Tax = src.Tax,
                Total = src.Total,
                Status = src.Status,
                Module = src.Module,
                Tenant = src.Tenant,
                Provider = src.Provider,
                PlatformAccount = src.PlatformAccount,
                ProviderTransactionId = src.ProviderTransactionId,
                CapturedAmount = src.CapturedAmount,
                PaymentMethodType = src.PaymentMethodType,
                InitiateResponse = src.InitiateResponse,
                FinalResponse = src.FinalResponse
            });

        // Field by field on purpose: a mapping by convention would copy whatever matches by name, and the
        // aggregate keeps the buyer's document and the provider's raw answers. Listing what goes out is what
        // keeps a new member of the aggregate from being published by itself.
        TypeAdapterConfig<PaymentAggregate, PaymentSummaryDto>
            .NewConfig()
            .MapWith(src => new PaymentSummaryDto
            {
                Id = src.Id,
                Module = src.Module,
                ReferenceId = src.ReferenceId,
                Status = src.Status,
                Total = src.Total,
                Description = src.Description,
                PaymentProvider = src.Provider,
                CreatedAt = src.CreatedAt,
                PaymentMethodType = src.PaymentMethodType,
                BuyerName = src.Buyer.Name
            });

        // Field by field for the same reason (pendings/674). The net is only known with the commission, in the currency
        // that came in: the aggregate keeps the commission only then.
        TypeAdapterConfig<PaymentAggregate, PlatformPaymentDto>
            .NewConfig()
            .MapWith(src => new PlatformPaymentDto
            {
                Id = src.Id,
                Module = src.Module,
                ReferenceId = src.ReferenceId,
                Description = src.Description,
                BuyerName = src.Buyer.Name,
                Status = src.Status,
                FailureReason = src.FailureReason,
                ProviderMessage = src.ProviderMessage,
                ApprovedLate = src.ApprovedLate,
                Provider = src.Provider,
                PaymentMethodType = src.PaymentMethodType,
                ProviderTransactionId = src.ProviderTransactionId,
                CreatedAt = src.CreatedAt,
                UpdatedAt = src.UpdatedAt,
                Total = src.Total,
                CapturedAmount = src.CapturedAmount,
                ProviderFee = src.ProviderFee,
                ProviderFeeTax = src.ProviderFeeTax,
                NetAmount = src.CapturedAmount != null && src.ProviderFee != null && src.ProviderFeeTax != null ? src.CapturedAmount - src.ProviderFee - src.ProviderFeeTax : null,
                FeeSource = src.FeeSource
            });

        // The catalog of gateways by country (pendings/792): the view is built field by field by the DTO itself.
        TypeAdapterConfig<PaymentGatewayCountryAggregate, PaymentGatewayCountry.DataTransferObjects.PaymentGatewayCountryDto>
            .NewConfig()
            .MapWith(src => PaymentGatewayCountry.DataTransferObjects.PaymentGatewayCountryDto.From(src));

        // The catalog of banks by country (pendings/809).
        TypeAdapterConfig<BanksAggregate, BankDto>
            .NewConfig()
            .MapWith(src => BankDto.From(src));

        TypeAdapterConfig<SavedCardAggregate, SavedCardDto>
            .NewConfig()
            .MapWith(src => new SavedCardDto
            {
                Id = src.Id,
                MaskedNumber = src.MaskedNumber,
                Franchise = src.Franchise,
                CardHolderName = src.CardHolderName,
                ExpirationDate = src.ExpirationDate,
                Last4Digits = src.Last4Digits,
                IsDefault = src.IsDefault,
                IsActive = src.IsActive
            });
    }
}
