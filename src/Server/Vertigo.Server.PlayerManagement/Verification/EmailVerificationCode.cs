using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed class EmailVerificationCode
{
    private const int ExclusiveCodeLimit = 1_000_000;
    private const int IPv6NetworkBytes = 8;
    private readonly byte[] _key;

    public EmailVerificationCode(byte[] key)
    {
        if (key.Length != EmailVerificationPolicy.DigestLength)
        {
            throw new ArgumentException("The email verification key must contain 32 bytes.", nameof(key));
        }

        _key = key.ToArray();
    }

    internal static string Generate()
    {
        return Format(RandomNumberGenerator.GetInt32(ExclusiveCodeLimit));
    }

    internal static string Format(int code)
    {
        return code.ToString($"D{VerificationCodeRules.Length}", CultureInfo.InvariantCulture);
    }

    internal bool TryBind(EmailVerificationIntent intent, [NotNullWhen(true)] out EmailVerificationScope? scope)
    {
        bool valid = intent.OperationId != Guid.Empty && IsValidIdentity(intent)
            && RegistrationRules.ValidateEmail(intent.Recipient) == FieldValidationError.None
            && EmailMessage.IsMailboxAddress(intent.Recipient);
        scope = null;
        if (valid)
        {
            scope = new EmailVerificationScope(intent.Purpose, intent.OperationId)
            {
                AccountId = intent.AccountId,
                SessionId = intent.SessionId,
                RecipientKey = Convert.ToHexString(Digest("recipient", intent.Recipient.ToUpperInvariant()))
            };
        }

        return valid;
    }

    internal string SourceKey(IPAddress address)
    {
        IPAddress canonical = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        byte[] bytes = canonical.GetAddressBytes();
        if (canonical.AddressFamily == AddressFamily.InterNetworkV6)
        {
            Array.Clear(bytes, IPv6NetworkBytes, bytes.Length - IPv6NetworkBytes);
        }

        return Convert.ToHexString(Digest("source", Convert.ToHexString(bytes)));
    }

    internal byte[] CreateVerifier(Guid id, EmailVerificationScope scope, string code)
    {
        string context = FormattableString.Invariant($"{id:N}|{(byte)scope.Purpose}|{scope.OperationId:N}");
        string recipient = FormattableString.Invariant(
            $"{scope.AccountId:N}|{scope.SessionId:N}|{scope.RecipientKey}|{code}");
        string binding = context + "|" + recipient;
        return Digest("code", binding);
    }

    internal bool IsCodeMatch(EmailVerificationChallenge challenge, EmailVerificationScope scope, string? code)
    {
        return VerificationCodeRules.HasValidFormat(code)
            && CryptographicOperations.FixedTimeEquals(
                challenge.Verifier, CreateVerifier(challenge.ChallengeId, scope, code));
    }

    internal bool IsIssuedCodeMatch(EmailVerificationChallenge challenge, string code)
    {
        return IsCodeMatch(challenge, new EmailVerificationScope(challenge.Purpose, challenge.OperationId)
            {
                AccountId = challenge.AccountId,
                SessionId = challenge.SessionId,
                RecipientKey = challenge.RecipientKey
            }, code);
    }

    internal byte[] AccessBinding(Player player)
    {
        return Digest("account-access",
            FormattableString.Invariant(
                $"{player.PlayerId:N}|{player.PasswordHash}|{player.PasswordSalt}|{player.Email}"));
    }

    internal string DeviceKey(string credential)
    {
        return Convert.ToHexString(Digest("trusted-device", credential));
    }

    private static bool IsValidIdentity(EmailVerificationIntent intent)
    {
        return intent.Purpose switch
        {
            EmailVerificationPurpose.Registration => intent.AccountId is null && intent.SessionId is null,
            EmailVerificationPurpose.SignIn => IsIdentity(intent.AccountId) && intent.SessionId is null,
            EmailVerificationPurpose.PasswordChange or EmailVerificationPurpose.CurrentEmail
                or EmailVerificationPurpose.NewEmail => IsIdentity(intent.AccountId) && IsIdentity(intent.SessionId),
            _ => false
        };
    }

    private static bool IsIdentity(Guid? id)
    {
        return id.HasValue && id != Guid.Empty;
    }

    private byte[] Digest(string domain, string payload)
    {
        return HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"Vertigo.EmailVerification.v1|{domain}|{payload}"));
    }
}
