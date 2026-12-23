using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Fees;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Vault;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;
using CodeDesignPlus.Net.Resilience.Extensions;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure;

public class Startup : IStartup
{
    public void Initialize(IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<PaymentProvidersOptions>()
            .Bind(configuration.GetSection(PaymentProvidersOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var wompiSection = configuration.GetSection(WompiOptions.Section);

        services
            .AddOptions<WompiOptions>()
            .Bind(wompiSection)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddResilience();

        services
            .AddHttpClient(WompiClient.HttpClientName)
            .AddResiliencePolicies(wompiSection.Get<WompiOptions>()?.Resilience ?? new());

        services.AddSingleton<IWompiClient, WompiClient>();
        services.AddSingleton<WompiProvider>();
        services.AddSingleton<IPaymentGateway>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<ICollectProvider>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<IMerchantCredentialsProvider>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<IPayoutProvider>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<IRefundProvider>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<ISettlementProvider>(x => x.GetRequiredService<WompiProvider>());
        services.AddSingleton<IPlatformMerchantAccount, WompiPlatformAccount>();

        services.AddSingleton<IPaymentProviderFactory, PaymentProviderFactory>();
        services.AddMemoryCache();
        services.AddSingleton<IMerchantSecretCipher, VaultMerchantSecretCipher>();
        services.AddSingleton<IMerchantSecretsCache, MerchantSecretsCache>();
        services.AddScoped<IMerchantCredentialsResolver, MerchantCredentialsResolver>();
        services.AddScoped<IMerchantAccountConnector, MerchantAccountConnector>();
        services.AddScoped<IMerchantAccountViews, MerchantAccountViews>();
        services.AddScoped<IPaymentGatewayTerms, PaymentGatewayTerms>();
        services.AddScoped<IMerchantAccountHealth, MerchantAccountHealth>();
        services.AddScoped<IProviderFeeCalculator, ProviderFeeCalculator>();
        services.AddScoped<IPayoutConnections, PayoutConnections>();
        services.AddScoped<IBeneficiaryAccountNumbers, BeneficiaryAccountNumbers>();
        services.AddScoped<IBeneficiaryAccountBuilder, BeneficiaryAccountBuilder>();
        services.AddScoped<IGatewayBanks, GatewayBanks>();
        services.AddScoped<IBeneficiaryPayability, BeneficiaryPayability>();
        services.AddScoped<IPayoutQuoter, PayoutQuoter>();
        services.AddScoped<Application.Settlement.Services.ICollectionsInTransit, Application.Settlement.Services.CollectionsInTransit>();
        services.AddScoped<IPayoutSubmitter, PayoutSubmitter>();

        // Seeds only where Seed:Country is configured: the worker (pendings/792).
        services.AddHostedService<Seeds.PaymentGatewayCountrySeedService>();
        services.AddHostedService<Seeds.BankSeedService>();
    }
}
