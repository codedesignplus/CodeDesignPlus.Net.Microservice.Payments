namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

public interface IPaymentRepository : IRepositoryBase
{
    /// <summary>
    /// Los cobros que siguen en curso y ya son mas viejos que el corte.
    /// </summary>
    /// <remarks>
    /// Mira <c>CreatedAt</c> y no <c>UpdatedAt</c>: lo que importa es cuanto lleva el cobro sin resolverse
    /// desde que nacio, y las actualizaciones intermedias —anotar la respuesta de la pasarela al
    /// iniciarlo— no son senales de vida del comprador. Con <c>UpdatedAt</c>, un cobro cuya redireccion
    /// se anoto tarde se libraria del barrido sin motivo.
    /// </remarks>
    /// <param name="cutoff">La frontera: se devuelven los creados antes de este instante.</param>
    /// <param name="limit">Cuantos como mucho, para que el barrido no se lea la coleccion entera de golpe.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    Task<List<PaymentAggregate>> GetInProgressOlderThanAsync(Instant cutoff, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// The payments awaiting a retry whose window already ended at <paramref name="now"/>, whatever their age (pendings/622).
    /// </summary>
    /// <remarks>
    /// The reconciliation only asks about payments older than its minimum age, which is longer than the retry window: without
    /// this, a declined payment would wait for that age instead of closing when its window ends.
    /// </remarks>
    /// <param name="now">The instant the windows are checked against.</param>
    /// <param name="limit">How many at most.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns>The payments to close, oldest window first.</returns>
    Task<List<PaymentAggregate>> GetRetryWindowsEndedAsync(Instant now, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Borra los pagos de una copropiedad purgada, salvo los de la venta de licencias.
    /// </summary>
    /// <remarks>
    /// Un pago de <see cref="PaymentAggregate.LicensesModule"/> es la venta de la plataforma, no un dato de la
    /// copropiedad, y puede llevar su <c>Tenant</c> si se compró desde dentro de ella. Por eso no basta con
    /// <c>DeleteByTenantAsync</c>.
    /// </remarks>
    /// <param name="tenant">La copropiedad purgada.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns>Cuántos pagos se borraron.</returns>
    Task<long> DeleteByTenantKeepingLicensesAsync(Guid tenant, CancellationToken cancellationToken);

    /// <summary>
    /// The payment a provider's transaction collected, for the events that name the transaction and not the payment.
    /// </summary>
    /// <param name="provider">Code of the provider.</param>
    /// <param name="providerTransactionId">Id of the transaction at the provider.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns>The payment, or null when no payment of that provider has that transaction.</returns>
    Task<PaymentAggregate?> FindByProviderTransactionAsync(string provider, string providerTransactionId, CancellationToken cancellationToken);

    /// <summary>
    /// The payments with the given ids, whatever their tenant: the settlement run reads the references a provider paid out
    /// and keeps the ones that are the tenant's (Kappali pendings/755).
    /// </summary>
    /// <param name="ids">The ids of the payments.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payments found; an id that is not a payment of this service is left out.</returns>
    Task<List<PaymentAggregate>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// The tenant's own payments a provider captured since an instant: the ones that may still be waiting for the provider
    /// to settle them (Kappali pendings/660). The platform's sales are left out.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="provider">Code of the provider.</param>
    /// <param name="since">Created since.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The captured payments.</returns>
    Task<List<PaymentAggregate>> GetCapturedSinceAsync(Guid tenant, string provider, Instant since, CancellationToken cancellationToken);
}
