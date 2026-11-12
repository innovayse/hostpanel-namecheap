using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The one place a failure of Namecheap becomes an outcome of the SDK, so every operation answers the same way.
/// </summary>
internal static class NamecheapOutcomes
{
    /// <summary>Gets the SDK's refusal reason for a failure that is a refusal.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>
    /// The reason. <see cref="NamecheapFailure.NotFound"/> is not a refusal and is answered before this is asked, so it
    /// maps to <see cref="RegistrarRefusalReason.Other"/> only as a last resort.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a failure the plugin knows.</exception>
    public static RegistrarRefusalReason ReasonOf(NamecheapFailure failure)
    {
        return failure switch
        {
            NamecheapFailure.NotFound => RegistrarRefusalReason.Other,
            NamecheapFailure.DomainUnavailable => RegistrarRefusalReason.DomainUnavailable,
            NamecheapFailure.TldNotSupported => RegistrarRefusalReason.TldNotSupported,
            NamecheapFailure.ContactInvalid => RegistrarRefusalReason.ContactInvalid,
            NamecheapFailure.NameserverInvalid => RegistrarRefusalReason.NameserverInvalid,
            NamecheapFailure.DnsRecordInvalid => RegistrarRefusalReason.DnsRecordInvalid,
            NamecheapFailure.AccessDenied => RegistrarRefusalReason.AccessDenied,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Not a failure of Namecheap."),
        };
    }

    /// <summary>Answers a value operation with what Namecheap refused.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns>Not found for a domain the account does not hold, otherwise a refusal.</returns>
    public static ValueResult<T, RegistrarRefusalReason> ValueFailure<T>(NamecheapFailure failure)
        where T : class
    {
        return failure == NamecheapFailure.NotFound
            ? ValueResult<T, RegistrarRefusalReason>.NotFound()
            : ValueResult<T, RegistrarRefusalReason>.Refused(ReasonOf(failure));
    }

    /// <summary>Answers a value operation with a refusal for a reason the plugin found itself.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    public static ValueResult<T, RegistrarRefusalReason> ValueRefused<T>(RegistrarRefusalReason reason)
        where T : class
    {
        return ValueResult<T, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>Answers a value operation on an account that is not configured.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <returns>A refusal as access denied: nothing was sent, so nothing is reported as done.</returns>
    public static ValueResult<T, RegistrarRefusalReason> ValueNoAccess<T>()
        where T : class
    {
        return ValueRefused<T>(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>Answers a change with what Namecheap refused.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>Not found for a domain the account does not hold, otherwise a refusal.</returns>
    public static OperationResult<RegistrarRefusalReason> ActionFailure(NamecheapFailure failure)
    {
        return failure == NamecheapFailure.NotFound
            ? OperationResult<RegistrarRefusalReason>.NotFound()
            : OperationResult<RegistrarRefusalReason>.Refused(ReasonOf(failure));
    }

    /// <summary>Answers a change with a refusal for a reason the plugin found itself.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    public static OperationResult<RegistrarRefusalReason> ActionRefused(RegistrarRefusalReason reason)
    {
        return OperationResult<RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>Answers a change on an account that is not configured.</summary>
    /// <returns>A refusal as access denied: nothing was sent, so nothing is reported as done.</returns>
    public static OperationResult<RegistrarRefusalReason> ActionNoAccess()
    {
        return ActionRefused(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>Answers a change from the reply of the command that made it.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>Succeeded when Namecheap did it, otherwise what it refused.</returns>
    public static OperationResult<RegistrarRefusalReason> ActionResult(NamecheapReply reply)
    {
        return reply.Failure is { } failure
            ? ActionFailure(failure)
            : OperationResult<RegistrarRefusalReason>.Done();
    }
}
