using System.Data;
using System.Net;
using System.Security.Cryptography;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class VerifiedAccessService
{
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(30);

    private readonly AccessChallengeFlow _challenges;
    private readonly AccessCredentials _credentials;
    private readonly VerifiedSessionIssuer _sessions;

    public VerifiedAccessService(AccessChallengeFlow challenges, AccessCredentials credentials,
        VerifiedSessionIssuer sessions)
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
            (string Hash, string Salt) password = _credentials.HashPassword(input.Password);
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
                database.AddPendingAccess(pending);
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
                    database.AddPendingAccess(pending);
                    return true;
                })
            };
        });
    }

    public AccessChallenge Resend(Guid operationId, IPAddress source)
    {
        return _challenges.Resend(operationId, source, ValidateResend);
    }

    public bool Cancel(Guid operationId)
    {
        return _challenges.Cancel(operationId);
    }

    public bool ConfirmRegistration(AccessConfirmation confirmation)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            _challenges.Confirm(confirmation, EmailVerificationPurpose.Registration, (database, pending) =>
            {
                AccessCredentials.RequireAvailable(database, pending);
                database.AddPlayer(new Player
                {
                    Username = pending.Username,
                    Email = pending.Email,
                    PasswordHash = pending.PasswordHash ?? throw AccessFaults.Context(),
                    PasswordSalt = pending.PasswordSalt ?? throw AccessFaults.Context(),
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
                byte[] binding = AccessCredentials.RequireBinding(pending);
                step = _sessions.Issue(database, player, (confirmation.HasDeviceTrustConsent, binding));
            });
            return step ?? throw AccessFaults.Context();
        });
    }

    private SignInStep? TryTrustedSignIn(PendingAccess pending, string? credential)
    {
        if (!SessionTokenRules.HasValidFormat(credential))
        {
            return null;
        }

        string key = _credentials.DeviceKey(credential);
        return _challenges.Atomically(database =>
        {
            Player player = _credentials.RequireCurrentPlayer(database, pending);
            byte[] binding = AccessCredentials.RequireBinding(pending);
            TrustedDevice? trust = database.FindTrustedDevice(player.PlayerId, key);
            return player.IsEmailVerified && trust is not null && trust.ExpiresAtUtc > _challenges.GetUtcNow()
                && CryptographicOperations.FixedTimeEquals(trust.SecurityBinding, binding)
                ? _sessions.Issue(database, player, (false, binding)) : null;
        }, IsolationLevel.Serializable);
    }

    private void ValidateResend(VerifiedAccessTransaction database, PendingAccess pending)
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

    private static string Language(string? language)
    {
        return string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "es";
    }

}
