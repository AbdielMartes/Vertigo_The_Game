using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Services;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class VerifiedSessionIssuer
{
    private readonly RegisteredPlayerSessions _sessions;
    private readonly TimeProvider _clock;

    public VerifiedSessionIssuer(RegisteredPlayerSessions sessions, TimeProvider clock)
    {
        _sessions = sessions;
        _clock = clock;
    }

    internal SignInStep Issue(VerifiedAccessTransaction database, Player player)
    {
        player.LastLoginAt = _clock.GetUtcNow().UtcDateTime;
        UserSession session = AuthenticationService.ConvertSession(_sessions.Create(player, database.AddSession));
        return new SignInStep { Session = session };
    }
}
