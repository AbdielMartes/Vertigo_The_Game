using System;
using System.Threading;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;

namespace Vertigo.Client.UI.Utilities.Sessions.Services;

public sealed class SessionGuard : ISessionGuard
{
    private readonly PlayerSession _session;
    private readonly INavigator _navigation;
    private readonly ISessionTransportCleaner _transport;
    private string? _invalidationMessage;

    public SessionGuard(PlayerSession session, INavigator navigation, ISessionTransportCleaner transport)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(transport);
        _session = session;
        _navigation = navigation;
        _transport = transport;
    }

    public bool HasActiveSession()
    {
        bool isActive = _session.IsAuthenticated;
        if (!isActive)
        {
            Invalidate();
        }

        return isActive;
    }

    public bool IsCurrent(long generation)
    {
        return _session.IsCurrent(generation);
    }

    public void Invalidate(long? generation = null, string? messageKey = null)
    {
        using IDisposable? retirement = _session.TryBeginRetirement(generation, out bool wasGuest);
        if (retirement is not null)
        {
            _invalidationMessage = messageKey ?? (wasGuest && generation.HasValue ? "Access.GuestSessionEnded" : null);
            try
            {
                _transport.DisconnectAll();
            }
            finally
            {
                _navigation.NavigateTo(NavigationPage.Access);
            }
        }
    }

    public string? TakeInvalidationMessage()
    {
        return Interlocked.Exchange(ref _invalidationMessage, null);
    }
}
