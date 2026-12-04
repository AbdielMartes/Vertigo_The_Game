using System.Data;
using System.Net;
using System.Security.Cryptography;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class VerifiedAccessService
{
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(30);

    private readonly AccessChallengeFlow _challenges;
    private readonly AccessCredentials _credentials;
    private readonly VerifiedSessionIssuer _sessions;

    public VerifiedAccessService(AccessChallengeFlow challenges, AccessCredentials credentials, VerifiedSessionIssuer sessions)
    {
        _challenges = challenges;
        _credentials = credentials;
        _sessions = sessions;
    }

    public AccessChallenge BeginRegistration(AccountRegistration input, IPAddress source)
    {
        AccessCredentials.ValidateRegistration(input, requireConfirmation: true);
        return AccessChallengeFlow.Execute(() =>
        {
            var password = _credentials.HashPassword(input.Password);
            PendingAccess pending = new()
            {
                OperationId = Guid.NewGuid(),
                Purpose = EmailVerificationPurpose.Registration,
                Username = input.Username.Trim(),
                Email = input.Email.Trim(),
                PasswordSalt = password.Salt,
                PasswordHash = password.Hash,
                Language = Language(input.Language),
                ExpiresAtUtc = _challenges.GetUtcNow() + PendingLifetime
            };
            return _challenges.Send(pending, source, database =>
            {
                AccessCredentials.RequireAvailable(database, pending);
                database.PendingAccess.Add(pending);
                return true;
            });
        });
    }

    public SignInStep BeginSignIn(LoginCredentials input, IPAddress source)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            Player player = _credentials.Authenticate(input);
            PendingAccess pending = new()
            {
                OperationId = Guid.NewGuid(),
                Purpose = EmailVerificationPurpose.SignIn,
                PlayerId = player.PlayerId,
                Email = player.Email,
                SecurityBinding = _credentials.BindAccount(player),
                Language = Language(input.Language),
                ExpiresAtUtc = _challenges.GetUtcNow() + PendingLifetime
            };

            SignInStep? trusted = TryTrustedSignIn(pending, input.DeviceCredential);
            return trusted ?? new SignInStep
            {
                Challenge = _challenges.Send(pending, source, database =>
                {
                    _credentials.RequireCurrentPlayer(database, pending);
                    database.PendingAccess.Add(pending);
                    return true;
                })
            };
        });
    }

    private SignInStep? TryTrustedSignIn(PendingAccess pending, string? credential)
    {
        if (!SessionTokenRules.HasValidFormat(credential))
        {
            return null;
        }

        string key = _credentials.DeviceKey(credential!);
        return _challenges.Atomically(database =>
        {
            Player player = _credentials.RequireCurrentPlayer(database, pending);
            TrustedDevice? trust = database.TrustedDevices.Find(player.PlayerId, key);
            return player.IsEmailVerified && trust is not null && trust.ExpiresAtUtc > _challenges.GetUtcNow()
                && CryptographicOperations.FixedTimeEquals(trust.SecurityBinding, pending.SecurityBinding!)
                ? _sessions.Issue(database, player, (false, pending.SecurityBinding!)) : null;
        }, IsolationLevel.Serializable);
    }

    public AccessChallenge Resend(Guid operationId, IPAddress source) =>
        _challenges.Resend(operationId, source, ValidateResend);

    public bool Cancel(Guid operationId) => _challenges.Cancel(operationId);

    private void ValidateResend(VertigoDatabaseContext database, PendingAccess pending)
    {
        if (pending.Purpose == EmailVerificationPurpose.SignIn)
        {
            _credentials.RequireCurrentPlayer(database, pending);
        }
        else
        {
            AccessCredentials.RequireAvailable(database, pending);
        }
    }

    public bool ConfirmRegistration(AccessConfirmation confirmation)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            _challenges.Confirm(confirmation, EmailVerificationPurpose.Registration, (database, pending) =>
            {
                AccessCredentials.RequireAvailable(database, pending);
                database.Players.Add(new Player
                {
                    Username = pending.Username,
                    Email = pending.Email,
                    PasswordHash = pending.PasswordHash!,
                    PasswordSalt = pending.PasswordSalt!,
                    IsEmailVerified = true,
                    Stats = new PlayerStats()
                });
            });
            return true;
        });
    }

    public SignInStep ConfirmSignIn(AccessConfirmation confirmation)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            SignInStep? step = null;
            _challenges.Confirm(confirmation, EmailVerificationPurpose.SignIn, (database, pending) =>
            {
                Player player = _credentials.RequireCurrentPlayer(database, pending);
                player.IsEmailVerified = true;
                step = _sessions.Issue(database, player, (confirmation.TrustDevice, pending.SecurityBinding!));
            });
            return step!;
        });
    }

    private static string Language(string? language) =>
        string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "es";

}
