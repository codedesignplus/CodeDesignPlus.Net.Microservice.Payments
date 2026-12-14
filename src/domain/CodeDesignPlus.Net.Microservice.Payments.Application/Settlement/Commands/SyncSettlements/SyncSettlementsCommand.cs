namespace CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;

/// <summary>
/// Asks the providers which settlements they paid out of the tenants' merchant accounts and announces the new ones
/// (Kappali pendings/755).
/// </summary>
public record SyncSettlementsCommand : ICommand;
