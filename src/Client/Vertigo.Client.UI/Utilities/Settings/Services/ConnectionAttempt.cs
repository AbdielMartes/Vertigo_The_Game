using Vertigo.Client.Networking.Results;

namespace Vertigo.Client.UI.Utilities.Settings.Services;

internal sealed record ConnectionAttempt(ConnectionOutcome Outcome, FailureKind Failure = FailureKind.None);
