using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Extensions;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Logging;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

/// <summary>
/// The calls this service makes to Wompi's APIs.
/// </summary>
public interface IWompiClient
{
    /// <summary>
    /// The merchant a public key belongs to.
    /// </summary>
    /// <param name="publicKey">The merchant's public key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The merchant, or null when Wompi does not recognize the key.</returns>
    Task<WompiMerchant?> GetMerchantAsync(string publicKey, CancellationToken cancellationToken);

    /// <summary>
    /// Whether Wompi accepts a private key, asking for the transactions of a reference nobody used.
    /// </summary>
    /// <param name="privateKey">The merchant's private key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the key was accepted.</returns>
    Task<bool> IsPrivateKeyAcceptedAsync(string privateKey, CancellationToken cancellationToken);

    /// <summary>
    /// The transactions of a reference.
    /// </summary>
    /// <param name="privateKey">The private key of the merchant that collected them.</param>
    /// <param name="reference">The reference: the id of the payment in this service.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transactions, possibly none.</returns>
    Task<IReadOnlyList<WompiTransaction>> GetTransactionsByReferenceAsync(string privateKey, string reference, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a payouts batch.
    /// </summary>
    /// <param name="credentials">The payouts credentials of the merchant that pays.</param>
    /// <param name="request">The batch.</param>
    /// <param name="idempotencyKey">Repeating the call with the same key does not pay twice.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The batch as Wompi registered it.</returns>
    Task<WompiPayoutCreation> CreatePayoutAsync(MerchantCredentials credentials, WompiPayoutRequest request, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>
    /// Reads a batch of payouts (<c>GET /payouts/{id}</c>).
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="batchId">Id of the batch.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The batch.</returns>
    Task<WompiPayout> GetPayoutAsync(MerchantCredentials credentials, string batchId, CancellationToken cancellationToken);

    /// <summary>
    /// Reads every transaction of a batch (<c>GET /payouts/{id}/transactions</c>), page after page.
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="batchId">Id of the batch.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transactions.</returns>
    Task<IReadOnlyList<WompiPayoutTransactionState>> GetPayoutTransactionsAsync(MerchantCredentials credentials, string batchId, CancellationToken cancellationToken);

    /// <summary>
    /// Finds the transactions sent with a reference (<c>GET /transactions/{reference}</c>): the way back to a batch whose
    /// creation answered a timeout or a repeated idempotency key.
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="reference">Our reference: the id of the payout.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transactions, with their batch.</returns>
    Task<IReadOnlyList<WompiPayoutTransactionState>> GetPayoutTransactionsByReferenceAsync(MerchantCredentials credentials, string reference, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the daily limit of payouts and what is left of it (<c>GET /limits</c>).
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The limits.</returns>
    Task<WompiPayoutLimits?> GetPayoutLimitsAsync(MerchantCredentials credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The banks Wompi can pay to.
    /// </summary>
    /// <param name="credentials">The payouts credentials of a merchant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The banks.</returns>
    Task<IReadOnlyList<WompiBank>> GetBanksAsync(MerchantCredentials credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The accounts «Pagos a terceros» can pay from, asked in one environment with the payouts credentials.
    /// </summary>
    /// <param name="environment">The environment whose API is asked.</param>
    /// <param name="credentials">The payouts credentials in clear.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The accounts, or null when that environment rejects the credentials.</returns>
    Task<IReadOnlyList<WompiPayoutAccount>?> GetPayoutAccountsAsync(MerchantAccountEnvironment environment, CredentialValues credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The settlements of the merchant created between two days, every page (<c>GET /disbursements</c>, not documented;
    /// Kappali pendings/755).
    /// </summary>
    /// <param name="privateKey">The merchant's private key.</param>
    /// <param name="from">First day, in UTC.</param>
    /// <param name="until">Last day, in UTC.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The settlements.</returns>
    Task<IReadOnlyList<WompiDisbursement>> GetDisbursementsAsync(string privateKey, LocalDate from, LocalDate until, CancellationToken cancellationToken);

    /// <summary>
    /// The transactions of the merchant created between two days, every page, with the settlement each went out in.
    /// </summary>
    /// <param name="privateKey">The merchant's private key.</param>
    /// <param name="from">First day, in UTC.</param>
    /// <param name="until">Last day, in UTC.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transactions.</returns>
    Task<IReadOnlyList<WompiTransaction>> GetTransactionsAsync(string privateKey, LocalDate from, LocalDate until, CancellationToken cancellationToken);

    /// <summary>
    /// One transaction with what it left in the merchant's account (its <c>entries</c>).
    /// </summary>
    /// <param name="privateKey">The merchant's private key.</param>
    /// <param name="transactionId">Id of the transaction at Wompi.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transaction.</returns>
    Task<WompiTransaction> GetTransactionAsync(string privateKey, string transactionId, CancellationToken cancellationToken);
}

/// <summary>
/// Reaches Wompi's APIs. The base URL follows the environment of the key, so one client serves sandbox and production
/// merchants at once.
/// </summary>
/// <remarks>
/// Keys travel only in headers and are never logged: a log line records the method, the path without query and the
/// status. A payouts body is logged through <see cref="ProviderLogPayload"/>, which leaves out what is marked
/// <see cref="NotLoggedAttribute"/>.
/// </remarks>
public sealed class WompiClient(IHttpClientFactory httpClientFactory, IOptions<WompiOptions> options, ILogger<WompiClient> logger) : IWompiClient
{
    /// <summary>
    /// Name of the HTTP client registered for Wompi.
    /// </summary>
    public const string HttpClientName = "Wompi";

    // A batch of Kappali carries one transaction; these bound the reading of a batch that would not.
    private const int PayoutTransactionsPageSize = 50;
    private const int MaxPayoutTransactionPages = 20;

    /// <inheritdoc/>
    public async Task<WompiMerchant?> GetMerchantAsync(string publicKey, CancellationToken cancellationToken)
    {
        var environment = WompiKeys.EnvironmentOf(publicKey);

        if (environment is null)
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Collect(environment.Value, $"merchants/{Uri.EscapeDataString(publicKey)}"));

        using var response = await SendAsync(request, cancellationToken);

        if (IsRejection(response.StatusCode))
        {
            return null;
        }

        await EnsureAvailableAsync(response, cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return JsonSerializer.Deserialize<WompiResponse<WompiMerchant>>(body)?.Data;
    }

    /// <inheritdoc/>
    public async Task<bool> IsPrivateKeyAcceptedAsync(string privateKey, CancellationToken cancellationToken)
    {
        var environment = WompiKeys.EnvironmentOf(privateKey);

        if (environment is null)
        {
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Collect(environment.Value, $"transactions?reference={Guid.NewGuid()}"));

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", privateKey);

        using var response = await SendAsync(request, cancellationToken);

        if (IsRejection(response.StatusCode))
        {
            return false;
        }

        await EnsureAvailableAsync(response, cancellationToken);

        return true;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WompiTransaction>> GetTransactionsByReferenceAsync(string privateKey, string reference, CancellationToken cancellationToken)
    {
        var environment = WompiKeys.EnvironmentOf(privateKey);

        InfrastructureGuard.IsNull(environment, Errors.PaymentProviderKeyIsNotRecognized);

        using var request = new HttpRequestMessage(HttpMethod.Get, Collect(environment!.Value, $"transactions?reference={Uri.EscapeDataString(reference)}"));

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", privateKey);

        using var response = await SendAsync(request, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);
        EnsureKeysAccepted(response);

        InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return JsonSerializer.Deserialize<WompiResponse<List<WompiTransaction>>>(body)?.Data ?? [];
    }

    /// <inheritdoc/>
    public async Task<WompiPayoutCreation> CreatePayoutAsync(MerchantCredentials credentials, WompiPayoutRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        logger.LogInformation("Sending payouts batch {Reference} to Wompi: {Batch}", request.Reference, ProviderLogPayload.Serialize(request));

        using var message = new HttpRequestMessage(HttpMethod.Post, Payouts(credentials, "payouts"))
        {
            Content = new StringContent(JsonSerializer.Serialize(request), System.Text.Encoding.UTF8, "application/json")
        };

        AddPayoutsHeaders(message, credentials);
        message.Headers.Add("idempotency-key", idempotencyKey);

        using var response = await SendAsync(message, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);
        EnsureKeysAccepted(response);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        // The idempotency key was used: the batch exists and is found by its reference (EXC_022, sandbox 21-dic-2026).
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return new WompiPayoutCreation(null, true, null);
        }

        if (!response.IsSuccessStatusCode)
        {
            var error = TryDeserialize<WompiPayoutError>(body);

            logger.LogWarning("Wompi refused the payouts batch {Reference}: {Status} {Code} {Message}", request.Reference, (int)response.StatusCode, error?.Code, error?.Message);

            return new WompiPayoutCreation(null, false, string.Join(" ", new[] { error?.Code, error?.Message }.Where(x => !string.IsNullOrWhiteSpace(x))).Trim() is { Length: > 0 } reason ? reason : ((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        var batch = JsonSerializer.Deserialize<WompiResponse<WompiPayoutBatch>>(body)?.Data;

        InfrastructureGuard.IsNullOrEmpty(batch?.Id, Errors.PaymentGatewayRejectedTheRequest);

        return new WompiPayoutCreation(batch!.Id, false, null);
    }

    /// <inheritdoc/>
    public async Task<WompiPayout> GetPayoutAsync(MerchantCredentials credentials, string batchId, CancellationToken cancellationToken)
    {
        var body = await GetPayoutsAsync(credentials, $"payouts/{Uri.EscapeDataString(batchId)}", cancellationToken);

        var payout = JsonSerializer.Deserialize<WompiResponse<WompiPayout>>(body)?.Data;

        InfrastructureGuard.IsNull(payout, Errors.PaymentGatewayRejectedTheRequest);

        return payout!;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<WompiPayoutTransactionState>> GetPayoutTransactionsAsync(MerchantCredentials credentials, string batchId, CancellationToken cancellationToken) => GetTransactionPagesAsync(credentials, $"payouts/{Uri.EscapeDataString(batchId)}/transactions", cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<WompiPayoutTransactionState>> GetPayoutTransactionsByReferenceAsync(MerchantCredentials credentials, string reference, CancellationToken cancellationToken) => GetTransactionPagesAsync(credentials, $"transactions/{Uri.EscapeDataString(reference)}", cancellationToken);

    /// <inheritdoc/>
    public async Task<WompiPayoutLimits?> GetPayoutLimitsAsync(MerchantCredentials credentials, CancellationToken cancellationToken)
    {
        var body = await GetPayoutsAsync(credentials, "limits", cancellationToken);

        return JsonSerializer.Deserialize<WompiResponse<WompiPayoutLimits>>(body)?.Data;
    }

    private async Task<IReadOnlyList<WompiPayoutTransactionState>> GetTransactionPagesAsync(MerchantCredentials credentials, string path, CancellationToken cancellationToken)
    {
        var transactions = new List<WompiPayoutTransactionState>();

        // A batch of Kappali has one transaction; the pages are read anyway, with a stop against a page that never ends.
        for (var page = 1; page <= MaxPayoutTransactionPages; page++)
        {
            var body = await GetPayoutsAsync(credentials, $"{path}?page={page}&limit={PayoutTransactionsPageSize}", cancellationToken);

            var data = JsonSerializer.Deserialize<WompiResponse<WompiPayoutTransactionPage>>(body)?.Data;

            if (data is null || data.Records.Count == 0)
            {
                break;
            }

            transactions.AddRange(data.Records);

            if (page >= data.Pages)
            {
                break;
            }
        }

        return transactions;
    }

    private async Task<string> GetPayoutsAsync(MerchantCredentials credentials, string path, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, Payouts(credentials, path));

        AddPayoutsHeaders(message, credentials);

        using var response = await SendAsync(message, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);
        EnsureKeysAccepted(response);

        InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static T? TryDeserialize<T>(string body) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WompiBank>> GetBanksAsync(MerchantCredentials credentials, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, Payouts(credentials, "banks"));

        AddPayoutsHeaders(message, credentials);

        using var response = await SendAsync(message, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);

        InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return JsonSerializer.Deserialize<WompiResponse<List<WompiBank>>>(body)?.Data ?? [];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WompiPayoutAccount>?> GetPayoutAccountsAsync(MerchantAccountEnvironment environment, CredentialValues credentials, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, Payouts(environment, "accounts"));

        AddPayoutsHeaders(message, credentials);

        using var response = await SendAsync(message, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return null;
        }

        InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return JsonSerializer.Deserialize<WompiResponse<List<WompiPayoutAccount>>>(body)?.Data ?? [];
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<WompiDisbursement>> GetDisbursementsAsync(string privateKey, LocalDate from, LocalDate until, CancellationToken cancellationToken)
        => GetAllPagesAsync<WompiDisbursement>(privateKey, "disbursements", from, until, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<WompiTransaction>> GetTransactionsAsync(string privateKey, LocalDate from, LocalDate until, CancellationToken cancellationToken)
        => GetAllPagesAsync<WompiTransaction>(privateKey, "transactions", from, until, cancellationToken);

    /// <inheritdoc/>
    public async Task<WompiTransaction> GetTransactionAsync(string privateKey, string transactionId, CancellationToken cancellationToken)
    {
        var environment = WompiKeys.EnvironmentOf(privateKey);

        InfrastructureGuard.IsNull(environment, Errors.PaymentProviderKeyIsNotRecognized);

        using var request = new HttpRequestMessage(HttpMethod.Get, Collect(environment!.Value, $"transactions/{Uri.EscapeDataString(transactionId)}"));

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", privateKey);

        using var response = await SendAsync(request, cancellationToken);

        await EnsureAvailableAsync(response, cancellationToken);
        EnsureKeysAccepted(response);

        InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        var transaction = JsonSerializer.Deserialize<WompiResponse<WompiTransaction>>(body)?.Data;

        InfrastructureGuard.IsNull(transaction, Errors.PaymentGatewayRejectedTheRequest);

        return transaction!;
    }

    /// <summary>
    /// Reads a list of Wompi page by page until it has as many items as <c>meta.total_results</c> says, or a page comes empty.
    /// </summary>
    private async Task<IReadOnlyList<T>> GetAllPagesAsync<T>(string privateKey, string path, LocalDate from, LocalDate until, CancellationToken cancellationToken)
    {
        var environment = WompiKeys.EnvironmentOf(privateKey);

        InfrastructureGuard.IsNull(environment, Errors.PaymentProviderKeyIsNotRecognized);

        var items = new List<T>();
        var fromText = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var untilText = until.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        for (var page = 1; ; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Collect(environment!.Value, $"{path}?from_date={fromText}&until_date={untilText}&page={page}&page_size={options.Value.ListPageSize}"));

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", privateKey);

            using var response = await SendAsync(request, cancellationToken);

            await EnsureAvailableAsync(response, cancellationToken);
            EnsureKeysAccepted(response);

            InfrastructureGuard.IsFalse(response.IsSuccessStatusCode, Errors.PaymentGatewayRejectedTheRequest);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            var result = JsonSerializer.Deserialize<WompiPage<T>>(body);
            var data = result?.Data ?? [];

            items.AddRange(data);

            if (data.Count == 0 || items.Count >= (result?.Meta?.TotalResults ?? 0))
            {
                return items;
            }
        }
    }

    private Uri Collect(MerchantAccountEnvironment environment, string path)
    {
        var root = environment == MerchantAccountEnvironment.Production ? options.Value.ProductionUrl : options.Value.SandboxUrl;

        return Combine(root, path);
    }

    private Uri Payouts(MerchantCredentials credentials, string path) => Payouts(credentials.Environment, path);

    private Uri Payouts(MerchantAccountEnvironment environment, string path)
    {
        var root = environment == MerchantAccountEnvironment.Production ? options.Value.PayoutsProductionUrl : options.Value.PayoutsSandboxUrl;

        return Combine(root, path);
    }

    private static Uri Combine(Uri root, string path) => new($"{root.ToString().TrimEnd('/')}/{path}");

    private static void AddPayoutsHeaders(HttpRequestMessage message, MerchantCredentials credentials) => AddPayoutsHeaders(message, credentials.Values);

    private static void AddPayoutsHeaders(HttpRequestMessage message, CredentialValues credentials)
    {
        InfrastructureGuard.IsFalse(credentials.Has(WompiCredentialKeys.PayoutsUserPrincipalId, WompiCredentialKeys.PayoutsApiKey), Errors.PaymentProviderKeyIsNotRecognized);

        message.Headers.Add("user-principal-id", credentials.Find(WompiCredentialKeys.PayoutsUserPrincipalId));
        message.Headers.Add("x-api-key", credentials.Find(WompiCredentialKeys.PayoutsApiKey));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);

        var response = await client.SendAsync(request, cancellationToken);

        logger.LogInformation("Wompi {Method} {Path} answered {Status}", request.Method, request.RequestUri?.AbsolutePath, (int)response.StatusCode);

        return response;
    }

    // Wompi answers 401 to a key it does not accept and 404 or 422 to a public key it does not know.
    private static bool IsRejection(HttpStatusCode status) => status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity;

    // A rejected key is told apart from any other refusal: repeated, it invalidates the collection account.
    private static void EnsureKeysAccepted(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            var error = Application.Errors.MerchantKeysRejectedByProvider;

            throw new CodeDesignPlusException(Layer.Infrastructure, error.GetCode(), error.GetMessage());
        }
    }

    private async Task EnsureAvailableAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if ((int)response.StatusCode < 500)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        logger.LogWarning("Wompi is not available: {Status} {Body}", (int)response.StatusCode, body.Length > 500 ? body[..500] : body);

        throw new CodeDesignPlusException(Layer.Infrastructure, Errors.PaymentProviderIsUnavailable.GetCode(), Errors.PaymentProviderIsUnavailable.GetMessage());
    }
}
