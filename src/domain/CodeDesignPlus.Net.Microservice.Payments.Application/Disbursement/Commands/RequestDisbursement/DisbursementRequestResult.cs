using CodeDesignPlus.Net.Exceptions;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;

/// <summary>
/// Why a disbursement was not created.
/// </summary>
/// <remarks>
/// It is an enum and not a catalog because it is the closed answer of a protocol: the caller branches on it to know
/// whether repeating the request can succeed. The text the user reads comes from the error catalog, in four languages.
/// </remarks>
public enum DisbursementRejection
{
    /// <summary>
    /// The disbursement exists.
    /// </summary>
    None = 0,

    /// <summary>
    /// The user has no active beneficiary in the tenant. Repeating the request succeeds once it is registered.
    /// </summary>
    NoBeneficiary = 1,

    /// <summary>
    /// The request cannot succeed as it is.
    /// </summary>
    InvalidRequest = 2
}

/// <summary>
/// What happened with a disbursement request: the disbursement, new or already created, or why there is none.
/// </summary>
/// <param name="DisbursementId">The disbursement, or <c>null</c> when rejected.</param>
/// <param name="Commission">Commission kept by the platform, in minor units.</param>
/// <param name="DisbursedAmount">What is left for the beneficiary, in minor units.</param>
/// <param name="Currency">ISO 4217 currency of both amounts.</param>
/// <param name="AlreadyExisted">Whether the reference already had its disbursement.</param>
/// <param name="Rejection">Why there is no disbursement.</param>
/// <param name="Error">The error that explains the rejection.</param>
public record DisbursementRequestResult(Guid? DisbursementId, long Commission, long DisbursedAmount, string Currency, bool AlreadyExisted, DisbursementRejection Rejection, Error? Error)
{
    /// <summary>
    /// The answer for a disbursement that exists.
    /// </summary>
    /// <param name="disbursement">The disbursement.</param>
    /// <param name="alreadyExisted">Whether it was created before this request.</param>
    /// <returns>The result.</returns>
    public static DisbursementRequestResult From(DisbursementAggregate disbursement, bool alreadyExisted) => new(disbursement.Id, disbursement.CommissionAmount, disbursement.DisbursedAmount, disbursement.Currency, alreadyExisted, DisbursementRejection.None, null);

    /// <summary>
    /// The answer for a request that was rejected.
    /// </summary>
    /// <param name="rejection">Why.</param>
    /// <param name="error">The error that explains it.</param>
    /// <param name="currency">The currency of the request.</param>
    /// <returns>The result.</returns>
    public static DisbursementRequestResult Rejected(DisbursementRejection rejection, Error error, string currency) => new(null, 0, 0, currency, false, rejection, error);
}
