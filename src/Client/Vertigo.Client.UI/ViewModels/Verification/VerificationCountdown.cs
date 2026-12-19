using System;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Threading;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Verification;

internal sealed class VerificationCountdown
{
    private readonly ITextLocalizer _text;
    private readonly Action _tick;
    private DispatcherTimer? _timer;
    private long _receivedAt;

    internal AccessChallenge? Challenge { get; private set; }
    internal bool CanResend => Challenge is { } challenge && EstimatedServerTime >= challenge.ResendAtUtc;
    internal bool CanTryPreviousCode => Challenge is { } challenge && challenge.ChallengeId != Guid.Empty
        && EstimatedServerTime < challenge.ExpiresAtUtc;
    internal string Address => Challenge is null ? string.Empty :
        string.Format(CultureInfo.CurrentCulture, _text.Get("Access.Verification.Address"), Challenge.MaskedEmail);
    internal string ExpiryText => Challenge is null ? string.Empty :
        Format(Challenge.ExpiresAtUtc, "Access.Verification.ExpiresIn", "Access.Verification.Expired");
    internal string ResendText => Challenge is null ? string.Empty :
        Format(Challenge.ResendAtUtc, "Access.Verification.ResendIn", "Access.Verification.ResendReady");

    private DateTimeOffset EstimatedServerTime =>
        (Challenge?.ServerTimeUtc ?? DateTimeOffset.MinValue) + Stopwatch.GetElapsedTime(_receivedAt);

    internal VerificationCountdown(ITextLocalizer text, Action tick)
    {
        _text = text;
        _tick = tick;
    }
    internal bool CanVerify(string code)
    {
        return Challenge is { ChallengeId: var id } && id != Guid.Empty
            && VerificationCodeRules.HasValidFormat(code);
    }

    internal void Start(AccessChallenge challenge)
    {
        Challenge = challenge;
        _receivedAt = Stopwatch.GetTimestamp();
        _timer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => _tick());
        _timer.Start();
    }

    internal void Stop()
    {
        _timer?.Stop();
        Challenge = null;
    }

    private string Format(DateTimeOffset deadline, string pendingKey, string readyKey)
    {
        TimeSpan remaining = deadline - EstimatedServerTime;
        return remaining <= TimeSpan.Zero ? _text.Get(readyKey)
            : string.Format(CultureInfo.CurrentCulture, _text.Get(pendingKey), (int)Math.Ceiling(
                remaining.TotalSeconds));
    }
}
