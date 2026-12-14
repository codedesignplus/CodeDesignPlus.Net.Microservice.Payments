using CodeDesignPlus.Net.Hangfire.Abstractions;
using CodeDesignPlus.Net.Hangfire.Abstractions.Attributes;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;
using Hangfire;
using Mediator;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.AsyncWorker.Jobs;

/// <summary>
/// Pregunta a la pasarela, una vez al día, qué giros hizo de la cuenta de recaudo de cada copropiedad a su banco y anuncia los
/// nuevos (Kappali pendings/755).
/// </summary>
/// <remarks>
/// <para>
/// La pasarela no avisa cuando gira: el giro solo se ve consultándolo. Contabilidad registra cada giro como un traslado de la
/// cuenta de la pasarela al banco, con la fecha real del giro que trae el evento, así que la hora a la que corre este barrido
/// no cambia ninguna fecha de los libros: solo decide cuánto tarda en verse. No es un trabajo a la hora local de cada
/// copropiedad, y por eso corre una vez para todas.
/// </para>
/// <para>
/// A las 12:00 UTC, fuera de los barridos nocturnos de este servicio (los cobros vencidos a las 3:00). Una pasada repetida no
/// registra nada dos veces: cada giro tiene un id derivado de la copropiedad, la pasarela y el id del giro.
/// </para>
/// </remarks>
[RecurringJobOptions("0 12 * * *", jobId: "sync-settlements-job")]
public class SyncSettlementsJob(IMediator mediator, ILogger<SyncSettlementsJob> logger) : IRecurrentJob
{
    /// <inheritdoc/>
    [DisableConcurrentExecution(timeoutInSeconds: 30 * 60)]
    public async Task ExecuteAsync(IJobCancellationToken cancellationToken)
    {
        logger.LogInformation("SyncSettlementsJob: asking the providers which settlements they paid out.");

        await mediator.Send(new SyncSettlementsCommand(), cancellationToken.ShutdownToken);
    }
}
