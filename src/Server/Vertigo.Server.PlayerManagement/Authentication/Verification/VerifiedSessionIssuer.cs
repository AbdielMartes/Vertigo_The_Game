using System.Security.Cryptography;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Services;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class VerifiedSessionIssuer
{
    private static readonly TimeSpan TrustLifetime = TimeSpan.FromDays(7);

    private readonly RegisteredPlayerSessions _sessions;
    private readonly AccessCredentials _credentials;
    private readonly TimeProvider _clock;

    public VerifiedSessionIssuer(RegisteredPlayerSessions sessions, AccessCredentials credentials, TimeProvider clock)
    {
        _sessions = sessions;
        _credentials = credentials;
        _clock = clock;
    }

    internal SignInStep Issue(VertigoDatabaseContext database, Player player, (bool Remember, byte[] Binding) device)
    {
        player.LastLoginAt = _clock.GetUtcNow().UtcDateTime;
        UserSession session = AuthenticationService.ConvertSession(_sessions.Create(player, token => database.SessionTokens.Add(token)));
        string? credential = null;
        if (device.Remember)
        {
            credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(SessionTokenRules.ByteLength));
            database.TrustedDevices.Add(new TrustedDevice
            {
                PlayerId = player.PlayerId,
                CredentialKey = _credentials.DeviceKey(credential),
                SecurityBinding = device.Binding,
                ExpiresAtUtc = _clock.GetUtcNow() + TrustLifetime
            });
        }

        return new SignInStep { Session = session, DeviceCredential = credential };
    }

}
