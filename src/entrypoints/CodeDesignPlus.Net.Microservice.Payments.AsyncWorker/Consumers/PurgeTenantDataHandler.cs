using CodeDesignPlus.Net.Microservice.Payments.AsyncWorker.DomainEvents;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.AsyncWorker.Consumers;

/// <summary>
/// Al purgarse una copropiedad, borra sus pagos, sus dispersiones, sus pagos a terceros, los giros de la pasarela a su banco y su cuenta de recaudo, que se
/// lleva consigo el cifrado de sus llaves.
/// </summary>
/// <remarks>
/// Lo publica ms-tenants cuando vence el plazo para restaurar una copropiedad eliminada, y puede llegar más de una
/// vez: borrar lo que ya no está es inofensivo.
/// <para>
/// <b>Se conservan los pagos de la venta de licencias</b> (<see cref="PaymentAggregate.LicensesModule"/>): son
/// registro de la plataforma, no de la copropiedad, y pueden llevar su <c>Tenant</c> si se compró desde dentro de
/// ella. Por eso los pagos se borran con <c>DeleteByTenantKeepingLicensesAsync</c> y no con el borrado genérico.
/// </para>
/// <para>
/// <c>PurgeTenantDataHandlerTest</c> recorre el dominio y exige que se purgue todo tipo con <c>Tenant</c>: un
/// agregado nuevo que no se añada aquí hace fallar la prueba (regla 47).
/// </para>
/// </remarks>
[QueueName<PaymentAggregate>("PurgeTenantDataHandler")]
public class PurgeTenantDataHandler(IPaymentRepository repository, IMerchantSecretsCache cache, ILogger<PurgeTenantDataHandler> logger) : IEventHandler<TenantPurgedDomainEvent>
{
    public async Task HandleAsync(TenantPurgedDomainEvent data, CancellationToken token)
    {
        var tenant = data.AggregateId;

        var payments = await repository.DeleteByTenantKeepingLicensesAsync(tenant, token);
        var beneficiaries = await repository.DeleteByTenantAsync<BeneficiaryAggregate>(tenant, token);
        var disbursements = await repository.DeleteByTenantAsync<DisbursementAggregate>(tenant, token);
        var rules = await repository.DeleteByTenantAsync<DisbursementRuleAggregate>(tenant, token);
        var payouts = await repository.DeleteByTenantAsync<PayoutAggregate>(tenant, token);
        var settlements = await repository.DeleteByTenantAsync<SettlementAggregate>(tenant, token);

        var accounts = await repository.DeleteByTenantAsync<MerchantAccountAggregate>(tenant, token);

        cache.Forget(MerchantAccountAggregate.IdFor(tenant));

        logger.LogInformation(
            "Tenant {TenantId} purged: {Payments} payments, {Beneficiaries} beneficiaries, {Disbursements} disbursements, {Rules} disbursement rules, {Payouts} payouts, {Settlements} settlements and {Accounts} collection accounts with their keys deleted",
            tenant, payments, beneficiaries, disbursements, rules, payouts, settlements, accounts);
    }
}
