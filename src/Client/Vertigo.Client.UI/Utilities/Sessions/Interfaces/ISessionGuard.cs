namespace Vertigo.Client.UI.Utilities.Sessions.Interfaces;

public interface ISessionGuard
{
    bool HasActiveSession();
    bool IsCurrent(long generation);
    void Invalidate(long? generation = null, string? messageKey = null);
    string? TakeInvalidationMessage();
}
