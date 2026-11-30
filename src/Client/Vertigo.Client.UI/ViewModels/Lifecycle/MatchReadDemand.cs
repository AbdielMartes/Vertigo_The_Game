using System;

namespace Vertigo.Client.UI.ViewModels.Lifecycle;

internal sealed class MatchReadDemand
{
    private bool _pending;

    public long RequiredRevision { get; private set; }

    public void Require(long revision)
    {
        RequiredRevision = Math.Max(RequiredRevision, revision);
    }

    public void Defer()
    {
        _pending = true;
    }

    public bool Complete(long appliedRevision, bool hasCurrentHand)
    {
        bool followUp = _pending && (RequiredRevision > appliedRevision || !hasCurrentHand);
        _pending = false;
        return followUp;
    }

    public void ClearPending()
    {
        _pending = false;
    }

    public void Reset(long revision = 0)
    {
        RequiredRevision = revision;
        ClearPending();
    }
}
