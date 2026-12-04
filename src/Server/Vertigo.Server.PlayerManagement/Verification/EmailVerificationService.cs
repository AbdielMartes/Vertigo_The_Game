using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.DataAccess.Contexts;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed class EmailVerificationService(EmailVerificationRepository repository,
    EmailVerificationCode codes, EmailVerificationDelivery delivery)
{
    public EmailVerificationResult Request(EmailVerificationIntent intent, IPAddress trustedSource,
        CancellationToken cancellationToken = default) => RequestCore(intent, (trustedSource, null), cancellationToken);

    internal EmailVerificationResult RequestForAccess(EmailVerificationIntent intent, IPAddress source,
        Func<VertigoDatabaseContext, bool> prepare) => RequestCore(intent, (source, prepare), CancellationToken.None);

    private EmailVerificationResult RequestCore(EmailVerificationIntent intent,
        (IPAddress Source, Func<VertigoDatabaseContext, bool>? Prepare) deliveryContext, CancellationToken cancellationToken)
    {
        EmailVerificationResult result = new(EmailVerificationOutcome.InvalidContext);
        if (cancellationToken.IsCancellationRequested)
        {
            result = new(EmailVerificationOutcome.Cancelled);
        }
        else if (codes.TryBind(intent, out EmailVerificationScope scope))
        {
            result = WithStorageResult(() => RequestBound(intent, (scope, deliveryContext.Source, deliveryContext.Prepare), cancellationToken));
        }

        return result;
    }

    private EmailVerificationResult RequestBound(EmailVerificationIntent intent,
        (EmailVerificationScope Scope, IPAddress Source, Func<VertigoDatabaseContext, bool>? Prepare) context,
        CancellationToken cancellationToken)
    {
        Guid id = Guid.Empty;
        string code = string.Empty;
        EmailVerificationOutcome reservation = repository.ReserveForDelivery((context.Scope, codes.SourceKey(context.Source)),
            attempt =>
            {
                id = attempt.Id;
                code = GenerateNewCode(context.Scope, (attempt.Previous, attempt.OtherStage));
                return codes.CreateVerifier(id, context.Scope, code);
            }, context.Prepare);
        EmailVerificationResult result = new(reservation);
        if (reservation == EmailVerificationOutcome.Pending)
        {
            result = Dispatch(intent, (id, code), cancellationToken);
        }

        return result;
    }

    private string GenerateNewCode(EmailVerificationScope scope,
        (EmailVerificationChallenge? Previous, IReadOnlyList<EmailVerificationChallenge> OtherStage) history)
    {
        string code;
        do
        {
            code = EmailVerificationCode.Generate();
        }
        while ((history.Previous is not null && codes.Matches(history.Previous, scope, code))
            || history.OtherStage.Any(previous => codes.MatchesIssuedCode(previous, code)));

        return code;
    }

    private EmailVerificationResult Dispatch(EmailVerificationIntent intent, (Guid Id, string Code) message,
        CancellationToken cancellationToken)
    {
        EmailVerificationOutcome deliveryOutcome = SendMail(intent, message.Code, cancellationToken);
        EmailVerificationOutcome stored = repository.CompleteDelivery(message.Id,
            delivered: deliveryOutcome == EmailVerificationOutcome.Sent);
        EmailVerificationOutcome outcome = deliveryOutcome == EmailVerificationOutcome.Sent ? stored : deliveryOutcome;
        return new EmailVerificationResult(outcome, outcome == EmailVerificationOutcome.Sent ? message.Id : null);
    }

    private EmailVerificationOutcome SendMail(EmailVerificationIntent intent, string code,
        CancellationToken cancellationToken)
    {
        EmailVerificationOutcome outcome;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            delivery.Send(intent, code, cancellationToken);
            outcome = EmailVerificationOutcome.Sent;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = EmailVerificationOutcome.Cancelled;
        }
        catch (EmailDeliveryException)
        {
            // The SMTP adapter records the failure category without message content or recipient.
            outcome = EmailVerificationOutcome.DeliveryFailed;
        }

        return outcome;
    }

    public EmailVerificationResult Verify(Guid challengeId, EmailVerificationIntent intent, string? code) =>
        VerifyCore(intent, (challengeId, code), null);

    internal EmailVerificationResult VerifyForAccess(EmailVerificationIntent intent,
        (Guid Id, string? Code) proof, Action<VertigoDatabaseContext> finalize) => VerifyCore(intent, proof, finalize);

    private EmailVerificationResult VerifyCore(EmailVerificationIntent intent,
        (Guid Id, string? Code) proof, Action<VertigoDatabaseContext>? finalize)
    {
        return codes.TryBind(intent, out EmailVerificationScope scope)
            ? WithStorageResult(() => new EmailVerificationResult(
                repository.VerifyAtomically((proof.Id, scope), challenge => codes.Matches(challenge, scope, proof.Code),
                    finalize)))
            : new EmailVerificationResult(EmailVerificationOutcome.InvalidContext);
    }

    public EmailVerificationResult Revoke(Guid challengeId, EmailVerificationIntent intent)
    {
        return codes.TryBind(intent, out EmailVerificationScope scope)
            ? WithStorageResult(() => new EmailVerificationResult(repository.Revoke(challengeId, scope)))
            : new EmailVerificationResult(EmailVerificationOutcome.InvalidContext);
    }

    private static EmailVerificationResult WithStorageResult(Func<EmailVerificationResult> execute)
    {
        EmailVerificationResult result;
        try
        {
            result = execute();
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException)
        {
            result = new EmailVerificationResult(EmailVerificationOutcome.StorageUnavailable);
        }

        return result;
    }
}
