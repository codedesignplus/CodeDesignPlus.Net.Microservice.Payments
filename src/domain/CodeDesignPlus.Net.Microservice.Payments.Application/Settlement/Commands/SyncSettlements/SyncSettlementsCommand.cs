namespace CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;

/// <summary>
/// Asks the providers which settlements they paid out of the tenants' merchant accounts and announces the new ones
/// (Kappali pendings/755).
/// </summary>
/// <param name="Tenant">Only this tenant's account, when the balance of its gateway is about to be compared with its books (Kappali pendings/660); every active account when empty.</param>
public record SyncSettlementsCommand(Guid? Tenant = null) : ICommand;
