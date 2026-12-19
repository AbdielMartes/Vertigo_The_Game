using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed class EmailVerificationService
{
    private readonly EmailVerificationRepository _repository;
    private readonly EmailVerificationCode _codes;
    private readonly EmailVerificationDelivery _delivery;

    public EmailVerificationService(EmailVerificationRepository repository,
    EmailVerificationCode codes, EmailVerificationDelivery delivery)
    {
        _repository = repository;
        _codes = codes;
        _delivery = delivery;
    }

    public EmailVerificationResult Request(EmailVerificationIntent intent, IPAddress trustedSource,
        CancellationToken cancellationToken = default)
    {
        return RequestCore(intent, (trustedSource, null), cancellationToken);
    }

    internal EmailVerificationResult RequestForAccess(EmailVerificationIntent intent, IPAddress source,
        Func<VerifiedAccessTransaction, bool> prepare)
    {
        return RequestCore(intent, (source, prepare), CancellationToken.None);
    }

    public EmailVerificationResult Verify(Guid challengeId, EmailVerificationIntent intent, string? code)
    {
        return VerifyCore(intent, (challengeId, code), null);
    }

    internal EmailVerificationResult VerifyForAccess(EmailVerificationIntent intent,
        (Guid Id, string? Code) proof, Action<VerifiedAccessTransaction> finalize)
    {
        return VerifyCore(intent, proof, finalize);
    }

    public EmailVerificationResult Revoke(Guid challengeId, EmailVerificationIntent intent)
    {
        return _codes.TryBind(intent, out EmailVerificationScope? scope)
            ? WithStorageResult(() => new EmailVerificationResult(_repository.Revoke(challengeId, scope)))
            : new EmailVerificationResult(EmailVerificationOutcome.InvalidContext);
    }

    private EmailVerificationResult RequestCore(EmailVerificationIntent intent,
        (IPAddress Source, Func<VerifiedAccessTransaction, bool>? Prepare) deliveryContext,
            CancellationToken cancellationToken)
    {
        EmailVerificationResult result = new(EmailVerificationOutcome.InvalidContext);
        if (cancellationToken.IsCancellationRequested)
        {
            result = new(EmailVerificationOutcome.Cancelled);
        }
        else if (_codes.TryBind(intent, out EmailVerificationScope? scope))
        {
            result = WithStorageResult(() => RequestBound(intent,
                (scope, deliveryContext.Source, deliveryContext.Prepare), cancellationToken));
        }

        return result;
    }

    private EmailVerificationResult RequestBound(EmailVerificationIntent intent,
        (EmailVerificationScope Scope, IPAddress Source, Func<VerifiedAccessTransaction, bool>? Prepare) context,
        CancellationToken cancellationToken)
    {
        Guid id = Guid.Empty;
        string code = string.Empty;
        Guid? activeChallengeId = null;
        EmailVerificationOutcome reservation = _repository.ReserveForDelivery((context.Scope, _codes.SourceKey(
            context.Source)),
            attempt =>
            {
                id = attempt.Id;
                activeChallengeId = attempt.Previous?.State == EmailVerificationState.Active
                    ? attempt.Previous.ChallengeId : null;
                code = GenerateNewCode(context.Scope, (attempt.Previous, attempt.OtherStage));
                return _codes.CreateVerifier(id, context.Scope, code);
            }, context.Prepare);
        EmailVerificationResult result = new(reservation);
        if (reservation == EmailVerificationOutcome.Pending)
        {
            result = Dispatch(intent, (id, code, activeChallengeId), cancellationToken);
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
        while ((history.Previous is not null && _codes.IsCodeMatch(history.Previous, scope, code))
            || history.OtherStage.Any(previous => _codes.IsIssuedCodeMatch(previous, code)));

        return code;
    }

    private EmailVerificationResult Dispatch(EmailVerificationIntent intent,
        (Guid Id, string Code, Guid? ActiveChallengeId) message,
        CancellationToken cancellationToken)
    {
        EmailVerificationOutcome deliveryOutcome = SendMail(intent, message.Code, cancellationToken);
        EmailVerificationOutcome stored = _repository.CompleteDelivery(message.Id,
            deliveryOutcome == EmailVerificationOutcome.Sent, message.ActiveChallengeId);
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
            _delivery.Send(intent, code, cancellationToken);
            outcome = EmailVerificationOutcome.Sent;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = EmailVerificationOutcome.Cancelled;
        }
        catch (EmailDeliveryException)
        {
            outcome = EmailVerificationOutcome.DeliveryFailed;
        }

        return outcome;
    }

    private EmailVerificationResult VerifyCore(EmailVerificationIntent intent,
        (Guid Id, string? Code) proof, Action<VerifiedAccessTransaction>? finalize)
    {
        return _codes.TryBind(intent, out EmailVerificationScope? scope)
            ? WithStorageResult(() => new EmailVerificationResult(
                _repository.VerifyAtomically((proof.Id, scope), challenge => _codes.IsCodeMatch(challenge, scope,
                    proof.Code),
                    finalize)))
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
            result = new EmailVerificationResult(EmailVerificationOutcome.StorageUnavailable) { StorageCause = ex };
        }

        return result;
    }
}
