using System.Text.Json;
using System.Text.RegularExpressions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

internal static class SmokeVerifiedAccess
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    internal static string Mailbox(string username)
    {
        return username.ToLowerInvariant() + "@example.test";
    }

    internal static UserSession CreateRegistered(ISessionCoordinator sessions, IAccountClient accounts)
    {
        string suffix = Guid.NewGuid().ToString("N")[..10];
        LoginCredentials credentials = new() { Username = "smoke" + suffix, Password = "Smoke1!" + suffix };
        ClientResult<bool> registration = Register(accounts, credentials);
        if (!registration.IsSuccess || !registration.Value)
        {
            throw new InvalidOperationException($"Smoke registration did not complete ({registration}).");
        }

        ClientResult<UserSession> login = Login(sessions, credentials);
        return login.Value ?? throw new InvalidOperationException($"Smoke sign-in did not complete ({login}).");
    }

    internal static ClientResult<bool> Register(IAccountClient accounts, LoginCredentials credentials)
    {
        using HttpClient mailpit = OpenMailpit();
        string recipient = Mailbox(credentials.Username);
        HashSet<string> seen = ReadMessageIds(mailpit, recipient);
        ClientResult<AccessChallenge> start = accounts.BeginRegistration(new AccountRegistration
        {
            Username = credentials.Username,
            Email = recipient,
            Password = credentials.Password,
            PasswordConfirmation = credentials.Password
        });
        return start.IsSuccess && start.Value is { } challenge
            ? accounts.ConfirmRegistration(Proof(challenge, ReadCode(mailpit, recipient, seen)))
            : ConvertFailure<AccessChallenge, bool>(start);
    }

    internal static ClientResult<UserSession> Login(ISessionCoordinator sessions, LoginCredentials credentials)
    {
        using HttpClient mailpit = OpenMailpit();
        string recipient = Mailbox(credentials.Username);
        HashSet<string> seen = ReadMessageIds(mailpit, recipient);
        ClientResult<SignInStep> start = sessions.BeginSignIn(credentials);
        if (start.IsSuccess && start.Value?.Challenge is { } challenge)
        {
            start = sessions.ConfirmSignIn(Proof(challenge, ReadCode(mailpit, recipient, seen)));
        }

        return start.IsSuccess && start.Value?.Session is UserSession session
            ? ClientResult<UserSession>.Success(session) : ConvertFailure<SignInStep, UserSession>(start);
    }

    private static HttpClient OpenMailpit()
    {
        if (Environment.GetEnvironmentVariable("VERTIGO_TEST_MAILPIT") != "1")
        {
            throw new InvalidOperationException(
                "Set VERTIGO_TEST_MAILPIT=1 to use isolated Mailpit for registered Smoke accounts.");
        }

        return new HttpClient { BaseAddress = new Uri("http://127.0.0.1:8025"), Timeout = Deadline };
    }

    private static AccessConfirmation Proof(AccessChallenge challenge, string code)
    {
        return new()
        {
            OperationId = challenge.OperationId,
            ChallengeId = challenge.ChallengeId,
            Code = code
        };
    }

    private static string ReadCode(HttpClient mailpit, string email, HashSet<string> seen)
    {
        using CancellationTokenSource deadline = new(Deadline);
        string id = WaitForMessage(mailpit, email, seen, deadline.Token);
        using JsonDocument message = JsonDocument.Parse(mailpit.GetStringAsync($"/api/v1/message/{id}", deadline.Token)
            .GetAwaiter().GetResult());
        string body = message.RootElement.GetProperty("Text").GetString() ?? string.Empty;
        Match code = Regex.Match(body.ReplaceLineEndings("\n"), @"(?m)^[0-9]{6}$", RegexOptions.CultureInvariant,
            Deadline);
        return code.Success ? code.Value : throw new InvalidOperationException(
            "Mailpit did not receive a verification code.");
    }

    private static string WaitForMessage(HttpClient mailpit, string email, HashSet<string> seen,
        CancellationToken cancellationToken)
    {
        string? id = null;
        while (id is null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            id = ReadMessageIds(mailpit, email, cancellationToken).FirstOrDefault(value => !seen.Contains(value));
            if (id is null)
            {
                Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).GetAwaiter().GetResult();
            }
        }

        return id;
    }

    private static HashSet<string> ReadMessageIds(HttpClient mailpit, string email,
        CancellationToken cancellationToken = default)
    {
        string query = Uri.EscapeDataString($"to:{email}");
        using JsonDocument messages = JsonDocument.Parse(
            mailpit.GetStringAsync($"/api/v1/search?query={query}", cancellationToken).GetAwaiter().GetResult());
        return messages.RootElement.GetProperty("messages").EnumerateArray()
            .Select(message => message.GetProperty("ID").GetString() ?? string.Empty).ToHashSet(StringComparer.Ordinal);
    }

    private static ClientResult<TResult> ConvertFailure<TSource, TResult>(ClientResult<TSource> source)
    {
        return source.Failure == FailureKind.Business ? ClientResult<TResult>.BusinessFailure(source.ErrorCode,
            source.MessageKey)
                : ClientResult<TResult>.TechnicalFailure(source.IsSuccess ? FailureKind.Unexpected : source.Failure);
    }
}
