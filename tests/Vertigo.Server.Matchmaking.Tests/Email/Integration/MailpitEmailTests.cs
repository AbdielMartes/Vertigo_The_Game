using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using static Vertigo.Server.Matchmaking.Tests.Email.Verification.VerificationTestFixture;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Verification;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

public sealed class MailpitEmailTests
{
    private const string MailpitHttpAddress = "http://127.0.0.1:8025";
    private const int MailpitSmtpPort = 1025;
    private const string SenderAddress = "vertigo@example.test";
    private const string SenderName = "Vértigo";
    private const string SampleCode = "012345";

    [MailpitFact]
    public void Send_AllTemplatesInBothLanguages_CapturesBothUtf8BodiesAndInlineIllustration()
    {
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(45));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        SmtpEmailSender sender = CreateSender();
        EmailTemplates templates = new();

        foreach (string language in new[] { "es-MX", "en-US" })
        {
            foreach (EmailTemplate template in Enum.GetValues<EmailTemplate>().Where(value => value
                != EmailTemplate.None))
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(language);
                bool notice = template is EmailTemplate.PasswordChanged or EmailTemplate.EmailChanged;
                EmailContent content = notice ? templates.Render(template, culture)
                    : templates.RenderVerification(template, culture, (SampleCode, 7));
                EmailMessage message = new($"player-{Guid.NewGuid():N}@example.test", content);
                sender.Send(message, deadline.Token);
                using JsonDocument stored = ReadCaptured(mailpit, message.Recipient, deadline.Token);

                AssertCaptured(stored.RootElement, message);
                AssertMimeLayout(mailpit, (stored.RootElement, culture, notice), deadline.Token);
            }
        }
    }

    [VerificationMailpitFact]
    public void Request_WithMailpit_DeliversLocalizedChallengeThatCanBeConsumed()
    {
        using VerificationTestFixture fixture = new();
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        EmailVerificationService service = fixture.Open(CreateSender());

        AssertVerificationDelivery(
            ("es-MX", EmailVerificationPurpose.SignIn, "Verifica tu inicio de sesión", "vence en 5 min"));
        AssertVerificationDelivery(
            ("en-US", EmailVerificationPurpose.NewEmail, "Verify your new email address", "expires 5 min"));

        void AssertVerificationDelivery(
            (string Language, EmailVerificationPurpose Purpose, string Subject, string Expiry) expected)
        {
            EmailVerificationIntent intent = Start(expected.Purpose) with { Culture = CultureInfo.GetCultureInfo(
                expected.Language) };
            Guid id = SentId(service.Request(intent, Source, deadline.Token));
            using JsonDocument captured = ReadCaptured(mailpit, intent.Recipient, deadline.Token);
            JsonElement stored = captured.RootElement;
            Assert.Equal(intent.Recipient, Assert.Single(stored.GetProperty("To").EnumerateArray())
                .GetProperty("Address").GetString());
            Assert.Equal(expected.Subject, stored.GetProperty("Subject").GetString());
            string plain = Assert.IsType<string>(stored.GetProperty("Text").GetString());
            string html = Assert.IsType<string>(stored.GetProperty("HTML").GetString());
            string code = ReadCode(plain);
            Assert.Contains(expected.Expiry, plain);
            Assert.Contains(expected.Expiry, html);
            Assert.True(html.Contains(code, StringComparison.Ordinal));
            Assert.Equal(EmailVerificationOutcome.Verified, service.Verify(id, intent, code).Outcome);
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        }
    }

    [VerificationMailpitFact]
    public async Task VerifiedAccess_ThroughNetTcpAndMailpit_RegistersVerifiesAndRevokesDeviceTrust()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        VerificationTestClock clock = new(DateTimeOffset.UtcNow);
        await using LobbyHarness host = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (clock, null, null), CreateSender());
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(host, mailpit);
        AccountRegistration registration = NewRegistration();

        Assert.True(access.Register(registration));
        SignInStep registered = access.VerifySignIn(registration, trust: true);
        UserSession session = Assert.IsType<UserSession>(registered.Session);
        string trust = Assert.IsType<string>(registered.DeviceCredential);
        Assert.True(access.Auth.ResumeSession(session.Token).IsSuccess);
        Assert.False(access.Accounts.RevokeDeviceTrust(Guid.NewGuid().ToString("N")).IsSuccess);
        Assert.True(access.Auth.DiscardSession(session.Token).Value);
        Assert.NotNull(access.Auth.BeginSignIn(Credentials(registration, trust)).Value?.Session);

        clock.Advance(TimeSpan.FromDays(7));
        AccessChallenge expired = Assert.IsType<AccessChallenge>(access.Auth.BeginSignIn(
            Credentials(registration, trust)).Value?.Challenge);
        Assert.True(access.Auth.CancelAccess(expired.OperationId).Value);
        clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep renewed = access.VerifySignIn(registration, trust: true);
        UserSession authorized = Assert.IsType<UserSession>(renewed.Session);
        string newTrust = Assert.IsType<string>(renewed.DeviceCredential);
        string password = NewRegistration().Password;
        PasswordChange change = new()
        {
            CurrentPassword = registration.Password, NewPassword = password, NewPasswordConfirmation = password,
                Language = "en"
        };
        Assert.Equal(ServiceErrorCodes.AccessVerificationRequired, access.Accounts.ChangePassword(change,
            authorized.Token).ErrorCode);
        AccessChallenge passwordChallenge = Assert.IsType<AccessChallenge>(
            access.Accounts.BeginPasswordChange(change, authorized.Token).Value?.Challenge);
        Assert.Equal(AccountSecurityStage.Completed,
            access.Confirm(passwordChallenge, registration.Email, authorized.Token).Stage);
        Assert.False(access.Auth.ResumeSession(authorized.Token).IsSuccess);
        Assert.Equal(ServiceErrorCodes.InvalidCredentials,
            access.Auth.BeginSignIn(Credentials(registration, newTrust)).ErrorCode);
        clock.Advance(TimeSpan.FromMinutes(1));
        registration.Password = password;
        Assert.NotNull(access.Auth.BeginSignIn(Credentials(registration, newTrust)).Value?.Challenge);

        AccountRegistration historical = NewRegistration();
        SeedHistorical(database, historical);
        SignInStep historicalAccess = access.VerifySignIn(historical, trust: true);
        UserSession verified = Assert.IsType<UserSession>(historicalAccess.Session);
        Assert.True(access.Accounts.RevokeDeviceTrust(verified.Token).Value);
        Assert.True(access.Auth.ResumeSession(verified.Token).IsSuccess);
        using VertigoDatabaseContext persisted = database.Open(runtime: true);
        Assert.True(persisted.Players.AsNoTracking().Single(player => player.PlayerId
            == verified.PlayerId).IsEmailVerified);
        Assert.True(access.Auth.CreateGuestSession().Value?.IsGuest);
    }

    [VerificationMailpitFact]
    public async Task Security_ThroughNetTcpAndMailpit_ChangesCredentialsAndRevokesOldSessions()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        VerificationTestClock clock = new(DateTimeOffset.UtcNow);
        await using LobbyHarness host = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (clock, null, null), CreateSender());
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(host, mailpit);
        AccountRegistration account = NewRegistration();
        Assert.True(access.Register(account));
        SignInStep signIn = access.VerifySignIn(account, trust: true);
        UserSession first = Assert.IsType<UserSession>(signIn.Session);
        Guid friend = SeedRelationships(database, first.PlayerId);
        string trusted = Assert.IsType<string>(signIn.DeviceCredential);
        UserSession second = Assert.IsType<UserSession>(access.Auth.BeginSignIn(Credentials(account,
            trusted)).Value?.Session);
        string oldAddress = account.Email;
        VerifyPasswordChange(access, account, first.Token);

        Assert.False(access.Auth.ResumeSession(first.Token).IsSuccess);
        Assert.False(access.Auth.ResumeSession(second.Token).IsSuccess);
        Assert.False(access.Accounts.UpdateProfile(new ProfileUpdate { Username = account.Username },
            second.Token).IsSuccess);
        Assert.Equal("Your password was changed", access.LatestSubject(oldAddress));
        clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep afterPassword = access.VerifySignIn(account, trust: true);
        UserSession third = Assert.IsType<UserSession>(afterPassword.Session);
        string newAddress = NewRegistration().Email;
        VerifyEmailChange(access, account, (third.Token, newAddress));

        Assert.False(access.Auth.ResumeSession(third.Token).IsSuccess);
        Assert.Equal("Your email address was changed", access.LatestSubject(oldAddress));
        Assert.Equal("Your email address was changed", access.LatestSubject(newAddress));
        clock.Advance(TimeSpan.FromMinutes(1));
        account.Email = newAddress;
        SignInStep afterEmail = access.VerifySignIn(account, trust: false);
        UserSession recovered = Assert.IsType<UserSession>(afterEmail.Session);
        Assert.Equal(first.PlayerId, recovered.PlayerId);
        Assert.True(access.Accounts.GetAccountSecurity(recovered.Token).Value?.IsEmailVerified);
        Assert.True(access.Accounts.UpdateProfile(new ProfileUpdate { Username = account.Username },
            recovered.Token).Value);
        Assert.Contains(TestValue.Require(access.Friends.GetFriends(recovered.Token).Value), row => row.PlayerId
            == friend);
        Assert.Equal(4, access.Statistics.GetMyRecord(recovered.Token).Value?.MatchesWon);
    }

    [VerificationMailpitFact]
    public async Task Security_CoreWcfRestart_PreservesApprovalAndFinalCode()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        var security = (new VerificationTestClock(DateTimeOffset.UtcNow), RandomNumberGenerator.GetBytes(32));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccountRegistration account = NewRegistration();
        string updatedEmail = NewRegistration().Email;
        UserSession before;
        AccessChallenge next;

        await using (LobbyHarness host = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (security.Item1, security.Item2, null), CreateSender()))
        {
            AccessNetworkFixture access = new(host, mailpit);
            Assert.True(access.Register(account));
            before = Assert.IsType<UserSession>(access.VerifySignIn(account, trust: false).Session);
            AccessChallenge first = Assert.IsType<AccessChallenge>(access.Accounts.BeginEmailChange(new EmailChange
            {
                CurrentPassword = account.Password, NewEmail = updatedEmail
            }, before.Token).Value?.Challenge);
            next = Assert.IsType<AccessChallenge>(access.Confirm(first, account.Email, before.Token).Challenge);
        }

        await using LobbyHarness restarted = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (security.Item1, security.Item2, null), CreateSender());
        AccessNetworkFixture after = new(restarted, mailpit);
        Assert.Equal(AccountSecurityStage.Completed, after.Confirm(next, updatedEmail, before.Token).Stage);
        Assert.False(after.Auth.ResumeSession(before.Token).IsSuccess);
    }

    private static Guid SeedRelationships(MigrationDatabase lab, Guid playerId)
    {
        using VertigoDatabaseContext database = lab.Open(runtime: true);
        AccountRegistration registration = NewRegistration();
        PasswordHasher hasher = new();
        string salt = hasher.GenerateSalt();
        Player contact = new()
        {
            Username = registration.Username, Email = registration.Email, PasswordSalt = salt,
            PasswordHash = hasher.HashPassword(registration.Password, salt)
        };
        database.Players.Add(contact);
        database.Friendships.Add(new Friendship
        {
            PlayerRequesterId = playerId, PlayerAddressee = contact, Status = FriendshipStatus.Accepted
        });
        PlayerStats stats = TestValue.Require(database.PlayerStats.Find(playerId));
        stats.MatchesPlayed = 6;
        stats.MatchesWon = 4;
        database.SaveChanges();
        return contact.PlayerId;
    }

    private static void VerifyPasswordChange(AccessNetworkFixture access, AccountRegistration account, string token)
    {
        string proposed = NewRegistration().Password;
        AccessChallenge challenge = Assert.IsType<AccessChallenge>(access.Accounts.BeginPasswordChange(
            new PasswordChange
        {
            CurrentPassword = account.Password, NewPassword = proposed, NewPasswordConfirmation = proposed,
                Language = "en"
        }, token).Value?.Challenge);
        Assert.Equal(AccountSecurityStage.Completed, access.Confirm(challenge, account.Email, token).Stage);
        Assert.Equal(ServiceErrorCodes.InvalidCredentials, access.Auth.BeginSignIn(Credentials(account)).ErrorCode);
        account.Password = proposed;
    }

    private static void VerifyEmailChange(AccessNetworkFixture access, AccountRegistration account,
        (string Token, string Address) change)
    {
        AccountSecurityStep first = Assert.IsType<AccountSecurityStep>(access.Accounts.BeginEmailChange(new EmailChange
        {
            CurrentPassword = account.Password, NewEmail = change.Address, Language = "en"
        }, change.Token).Value);
        Assert.Equal(AccountSecurityStage.CurrentEmail, first.Stage);
        Assert.Equal(0, access.MessageCount(change.Address));
        AccountSecurityStep second = access.Confirm(TestValue.Require(first.Challenge), account.Email, change.Token);
        Assert.Equal(AccountSecurityStage.NewEmail, second.Stage);
        Assert.Equal(1, access.MessageCount(change.Address));
        Assert.Equal(AccountSecurityStage.Completed, access.Confirm(TestValue.Require(second.Challenge), change.Address,
            change.Token).Stage);
    }

    private static AccountRegistration NewRegistration()
    {
        string username = $"Builder{Guid.NewGuid():N}"[..18];
        string password = "Ab1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        return new AccountRegistration
        {
            Username = username, Email = username + "@example.test", Password = password,
            PasswordConfirmation = password, Language = "en"
        };
    }

    private static LoginCredentials Credentials(AccountRegistration account, string? trust = null)
    {
        return new() { Username = account.Username, Password = account.Password, DeviceCredential = trust,
            Language = "en" };
    }

    private static void SeedHistorical(MigrationDatabase database, AccountRegistration account)
    {
        using VertigoDatabaseContext context = database.Open(runtime: true);
        PasswordHasher hasher = new();
        string salt = hasher.GenerateSalt();
        context.Players.Add(new Player
        {
            Username = account.Username, Email = account.Email, PasswordSalt = salt,
            PasswordHash = hasher.HashPassword(account.Password, salt)
        });
        context.SaveChanges();
    }

    private sealed class AccessNetworkFixture
    {
        private readonly HttpClient _mailpit;
        internal AuthClient Auth { get; }
        internal AccountClient Accounts { get; }
        internal FriendshipClient Friends { get; }
        internal StatisticsClient Statistics { get; }

        internal AccessNetworkFixture(LobbyHarness host, HttpClient mailpit)
        {
            ServiceCaller caller = new(host.Transport);
            Auth = new AuthClient(caller);
            Accounts = new AccountClient(caller);
            Friends = new FriendshipClient(caller);
            Statistics = new StatisticsClient(caller);
            _mailpit = mailpit;
        }

        internal bool Register(AccountRegistration account)
        {
            AccessChallenge challenge = Assert.IsType<AccessChallenge>(Accounts.BeginRegistration(account).Value);
            AccessConfirmation confirmation = ReadProof(challenge, account.Email, trust: false);
            return Accounts.ConfirmRegistration(confirmation).Value;
        }

        internal SignInStep VerifySignIn(AccountRegistration account, bool trust)
        {
            AccessChallenge challenge = Assert.IsType<AccessChallenge>(Auth.BeginSignIn(Credentials(
                account)).Value?.Challenge);
            Assert.False(Auth.ResumeSession(challenge.OperationId.ToString("N") + challenge.ChallengeId.ToString(
                "N")).IsSuccess);
            return Assert.IsType<SignInStep>(Auth.ConfirmSignIn(ReadProof(challenge, account.Email, trust)).Value);
        }

        internal AccountSecurityStep Confirm(AccessChallenge challenge, string email, string token)
        {
            var result = Accounts.ConfirmSecurityChange(ReadProof(challenge, email, trust: false), token);
            Assert.True(result.IsSuccess, $"Confirmation returned {result.Failure} {result.ErrorCode}.");
            return Assert.IsType<AccountSecurityStep>(result.Value);
        }

        internal string? LatestSubject(string email)
        {
            using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
            using JsonDocument matches = Search(email, deadline.Token);
            return matches.RootElement.GetProperty("messages").EnumerateArray().First().GetProperty("Subject")
                .GetString();
        }

        internal int MessageCount(string email)
        {
            using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
            using JsonDocument matches = Search(email, deadline.Token);
            return matches.RootElement.GetProperty("messages").GetArrayLength();
        }

        private JsonDocument Search(string email, CancellationToken cancellationToken)
        {
            string query = Uri.EscapeDataString($"to:{email}");
            return ReadJson(_mailpit, $"/api/v1/search?query={query}", cancellationToken);
        }

        private AccessConfirmation ReadProof(AccessChallenge challenge, string recipient, bool trust)
        {
            using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
            using JsonDocument matches = Search(recipient, deadline.Token);
            JsonElement latest = matches.RootElement.GetProperty("messages").EnumerateArray().First();
            string? id = latest.GetProperty("ID").GetString();
            using JsonDocument stored = ReadJson(_mailpit, $"/api/v1/message/{id}", deadline.Token);
            return new AccessConfirmation
            {
                OperationId = challenge.OperationId, ChallengeId = challenge.ChallengeId,
                Code = ReadCode(TestValue.Require(stored.RootElement.GetProperty("Text").GetString())),
                    HasDeviceTrustConsent = trust
            };
        }
    }

    private static SmtpEmailSender CreateSender()
    {
        SmtpSettings settings = new()
        {
            Host = IPAddress.Loopback.ToString(),
            Port = MailpitSmtpPort,
            Security = SmtpTransportSecurity.DevelopmentLoopback,
            SenderAddress = SenderAddress,
            SenderName = SenderName
        };
        return new SmtpEmailSender(settings, true, NullLogger<SmtpEmailSender>.Instance);
    }

    private static JsonDocument ReadCaptured(HttpClient mailpit, string recipient,
        CancellationToken cancellationToken)
    {
        string query = Uri.EscapeDataString($"to:{recipient}");
        using JsonDocument matches = ReadJson(mailpit, $"/api/v1/search?query={query}", cancellationToken);
        JsonElement messages = matches.RootElement.GetProperty("messages");
        JsonElement match = Assert.Single(messages.EnumerateArray());
        string? messageId = match.GetProperty("ID").GetString();
        Assert.NotNull(messageId);
        return ReadJson(mailpit, $"/api/v1/message/{messageId}", cancellationToken);
    }

    private static JsonDocument ReadJson(HttpClient mailpit, string path, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        using HttpResponseMessage response = mailpit.Send(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        using Stream body = response.Content.ReadAsStream(cancellationToken);
        return JsonDocument.Parse(body);
    }

    private static void AssertCaptured(JsonElement stored, EmailMessage message)
    {
        JsonElement from = stored.GetProperty("From");
        JsonElement recipients = stored.GetProperty("To");
        JsonElement to = Assert.Single(recipients.EnumerateArray());
        Assert.Equal(SenderAddress, from.GetProperty("Address").GetString());
        Assert.Equal(SenderName, from.GetProperty("Name").GetString());
        Assert.Equal(message.Recipient, to.GetProperty("Address").GetString());
        Assert.Equal(message.Content.Subject, stored.GetProperty("Subject").GetString());
        string plain = Assert.IsType<string>(stored.GetProperty("Text").GetString());
        string html = Assert.IsType<string>(stored.GetProperty("HTML").GetString());
        Assert.Equal(message.Content.PlainText.ReplaceLineEndings("\n").Trim(), plain.ReplaceLineEndings("\n").Trim());
        Assert.Equal(message.Content.Html.ReplaceLineEndings("\n").Trim(), html.ReplaceLineEndings("\n").Trim());
    }

    private static void AssertMimeLayout(HttpClient mailpit,
        (JsonElement Stored, CultureInfo Culture, bool Notice) design, CancellationToken cancellationToken)
    {
        string? id = design.Stored.GetProperty("ID").GetString();
        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/v1/message/{id}/raw");
        using HttpResponseMessage response = mailpit.Send(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        using Stream stream = response.Content.ReadAsStream(cancellationToken);
        MimeMessage message = MimeMessage.Load(stream, cancellationToken);

        MultipartAlternative alternatives = Assert.IsType<MultipartAlternative>(message.Body);
        Assert.True(Assert.IsType<TextPart>(alternatives[0]).IsPlain);
        MultipartRelated related = Assert.IsType<MultipartRelated>(alternatives[1]);
        MimePart image = Assert.Single(related.OfType<MimePart>(), part => part.ContentType.MimeType == "image/png");
        Assert.Equal(EmailContent.BrandIllustrationContentId, image.ContentId);
        Assert.Contains($"src=\"cid:{image.ContentId}\"", message.HtmlBody);
        Assert.DoesNotContain("https://", message.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", message.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"lang=\"{design.Culture.TwoLetterISOLanguageName}\"", message.HtmlBody);

        if (design.Notice)
        {
            Assert.DoesNotContain(SampleCode, message.TextBody);
            Assert.DoesNotContain(SampleCode, message.HtmlBody);
            return;
        }

        Assert.Equal(SampleCode, ReadCode(Assert.IsType<string>(message.TextBody)));
        Assert.Contains($"<strong>{SampleCode}</strong>", message.HtmlBody);
        string expiry = design.Culture.TwoLetterISOLanguageName == "es" ? "vence en 7 min" : "expires 7 min";
        Assert.Contains(expiry, message.TextBody);
        Assert.Contains(expiry, message.HtmlBody);
    }
}


internal sealed class VerificationMailpitFactAttribute : FactAttribute
{
    public VerificationMailpitFactAttribute()
    {
        Skip = new SqlServerFactAttribute().Skip ?? new MailpitFactAttribute().Skip;
    }
}
