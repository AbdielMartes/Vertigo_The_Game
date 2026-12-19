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

public sealed class MailpitEmailTests(MailpitEmailTests.JourneyEvidence evidence) :
    IClassFixture<MailpitEmailTests.JourneyEvidence>
{
    private const string MailpitHttpAddress = "http://127.0.0.1:8025";
    private const int MailpitSmtpPort = 1025;
    private const string SenderAddress = "vertigo@example.test";
    private const string SenderName = "Vértigo";
    private const string SampleCode = "012345";
    private static readonly string[] VerificationLanguages = ["es", "en"];
    private static readonly string[] ExpiryPhrases = ["vence en 7 min", "expires 7 min"];

    public static TheoryData<string, EmailTemplate> TemplateCases { get; } = BuildTemplateCases();

    private static TheoryData<string, EmailTemplate> BuildTemplateCases()
    {
        TheoryData<string, EmailTemplate> cases = new();
        string[] languages = ["es-MX", "en-US"];
        foreach (string language in languages)
        {
            foreach (EmailTemplate template in Enum.GetValues<EmailTemplate>())
            {
                if (template != EmailTemplate.None)
                {
                    cases.Add(language, template);
                }
            }
        }

        return cases;
    }

    [MailpitTheory]
    [MemberData(nameof(TemplateCases))]
    public void Send_LocalizedTemplate_PreservesCompleteMessage(string language, EmailTemplate template)
    {
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        EmailTemplates templates = new();
        bool isNotice = template is EmailTemplate.PasswordChanged or EmailTemplate.EmailChanged;
        EmailContent content = isNotice ? templates.Render(template, culture)
            : templates.RenderVerification(template, culture, (SampleCode, 7));
        EmailMessage message = new($"player-{Guid.NewGuid():N}@example.test", content);
        SmtpEmailSender sender = CreateSender();

        sender.Send(message, deadline.Token);
        using JsonDocument stored = ReadCaptured(mailpit, message.Recipient, deadline.Token);
        MimeMessage mime = ReadMimeMessage(mailpit, stored.RootElement, deadline.Token);
        CapturedEmail actual = CaptureEmail(stored.RootElement, mime);
        CapturedEmail expected = new(SenderAddress, SenderName, message.Recipient, message.Content.Subject,
            Normalize(content.PlainText), Normalize(content.Html), EmailContent.BrandIllustrationContentId,
            true, true, true, culture.TwoLetterISOLanguageName, isNotice ? null : SampleCode,
            isNotice ? null : language == "es-MX" ? "vence en 7 min" : "expires 7 min");

        Assert.Equal(expected, actual);
    }

    [MailpitTheory(requiresSql: true)]
    [InlineData("es-MX", EmailVerificationPurpose.SignIn, "Verifica tu inicio de sesión", "vence en 5 min")]
    [InlineData("en-US", EmailVerificationPurpose.NewEmail, "Verify your new email address", "expires 5 min")]
    public void Request_WithMailpit_DeliversConsumableLocalizedChallenge(string language,
        EmailVerificationPurpose purpose, string subject, string expiry)
    {
        using VerificationTestFixture fixture = new();
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        EmailVerificationService service = fixture.Open(CreateSender());
        EmailVerificationIntent intent = Start(purpose) with { Culture = CultureInfo.GetCultureInfo(language) };

        Guid id = SentId(service.Request(intent, Source, deadline.Token));
        using JsonDocument captured = ReadCaptured(mailpit, intent.Recipient, deadline.Token);
        JsonElement stored = captured.RootElement;
        string plain = GetString(stored, "Text");
        string html = GetString(stored, "HTML");
        string code = ReadCode(plain);
        VerificationDelivery actual = new(GetRecipient(stored), GetString(stored, "Subject"),
            ContainsInBothBodies(plain, html, expiry), html.Contains(code, StringComparison.Ordinal),
            service.Verify(id, intent, code).Outcome);

        Assert.Equal(new VerificationDelivery(intent.Recipient, subject, true, true, EmailVerificationOutcome.Verified),
            actual);
    }

    [MailpitTheory(requiresSql: true)]
    [InlineData("AccountRegistered")]
    [InlineData("VerifiedSessionResumable")]
    [InlineData("AnonymousTrustRevocationRejected")]
    [InlineData("SessionDiscarded")]
    [InlineData("TrustedDeviceSignsIn")]
    [InlineData("ExpiredDeviceRequiresCancellableChallenge")]
    [InlineData("PasswordRequiresVerification")]
    [InlineData("PasswordChangeConfirmed")]
    [InlineData("PasswordChangeRevokesSession")]
    [InlineData("OldPasswordRejected")]
    [InlineData("OldDeviceTrustRequiresChallenge")]
    [InlineData("DeviceTrustRevoked")]
    [InlineData("RevokingTrustPreservesSession")]
    [InlineData("HistoricalAccountVerified")]
    [InlineData("GuestSessionAvailable")]
    [InlineData("ChallengeIdsCannotResumeSession")]
    public async Task VerifiedAccess_ThroughNetTcpAndMailpit_ProtectsCheckpoint(string checkpoint)
    {
        Dictionary<string, bool> observed = await evidence.VerifiedAccess.Value;

        Assert.True(observed[checkpoint], checkpoint);
    }

    [MailpitTheory(requiresSql: true)]
    [InlineData("AccountRegistered")]
    [InlineData("FirstSessionRevoked")]
    [InlineData("SecondSessionRevoked")]
    [InlineData("RevokedSessionCannotEditProfile")]
    [InlineData("PasswordNotice")]
    [InlineData("EmailChangeRevokesSession")]
    [InlineData("OldEmailNotice")]
    [InlineData("NewEmailNotice")]
    [InlineData("EmailChangePreservesIdentity")]
    [InlineData("NewEmailVerified")]
    [InlineData("NewSessionCanEditProfile")]
    [InlineData("EmailChangePreservesFriends")]
    [InlineData("EmailChangePreservesWins")]
    [InlineData("ChallengeIdsCannotResumeSession")]
    [InlineData("PasswordChangeConfirmed")]
    [InlineData("OldPasswordRejected")]
    [InlineData("StartsWithCurrentEmail")]
    [InlineData("NewAddressUncontactedBeforeApproval")]
    [InlineData("MovesToNewEmail")]
    [InlineData("NewAddressReceivesOneChallenge")]
    [InlineData("EmailChangeConfirmed")]
    public async Task CredentialChanges_ThroughNetTcpAndMailpit_ProtectsCheckpoint(string checkpoint)
    {
        Dictionary<string, bool> observed = await evidence.CredentialChanges.Value;

        Assert.True(observed[checkpoint], checkpoint);
    }

    private static async Task<Dictionary<string, bool>> ReadVerifiedAccessAsync()
    {
        Dictionary<string, bool> checks = new();
        using MigrationDatabase database = new();
        database.Prepare();
        VerificationTestClock clock = new(DateTimeOffset.UtcNow);
        await using LobbyHarness host = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (clock, null, null), CreateSender());
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(host, mailpit);
        AccountRegistration registration = NewRegistration();

        checks.Add("AccountRegistered", access.Register(registration));
        SignInStep registered = access.VerifySignIn(registration, trust: true);
        UserSession session = TestValue.Require(registered.Session);
        string trust = TestValue.Require(registered.DeviceCredential);
        checks.Add("VerifiedSessionResumable", access.Auth.ResumeSession(session.Token).IsSuccess);
        checks.Add("AnonymousTrustRevocationRejected",
            !access.Accounts.RevokeDeviceTrust(Guid.NewGuid().ToString("N")).IsSuccess);
        checks.Add("SessionDiscarded", access.Auth.DiscardSession(session.Token).Value);
        checks.Add("TrustedDeviceSignsIn", access.Auth.BeginSignIn(Credentials(registration, trust)).Value?.Session
            is not null);

        clock.Advance(TimeSpan.FromDays(7));
        AccessChallenge expired = TestValue.Require(access.Auth.BeginSignIn(
            Credentials(registration, trust)).Value?.Challenge);
        checks.Add("ExpiredDeviceRequiresCancellableChallenge", access.Auth.CancelAccess(expired.OperationId).Value);
        clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep renewed = access.VerifySignIn(registration, trust: true);
        UserSession authorized = TestValue.Require(renewed.Session);
        string newTrust = TestValue.Require(renewed.DeviceCredential);
        string password = NewRegistration().Password;
        PasswordChange change = new()
        {
            CurrentPassword = registration.Password, NewPassword = password, NewPasswordConfirmation = password,
                Language = "en"
        };
        checks.Add("PasswordRequiresVerification", access.Accounts.ChangePassword(change, authorized.Token).ErrorCode
            == ServiceErrorCodes.AccessVerificationRequired);
        AccessChallenge passwordChallenge = TestValue.Require(
            access.Accounts.BeginPasswordChange(change, authorized.Token).Value?.Challenge);
        checks.Add("PasswordChangeConfirmed", access.Confirm(passwordChallenge, registration.Email,
            authorized.Token).Stage == AccountSecurityStage.Completed);
        checks.Add("PasswordChangeRevokesSession", !access.Auth.ResumeSession(authorized.Token).IsSuccess);
        checks.Add("OldPasswordRejected", access.Auth.BeginSignIn(Credentials(registration, newTrust)).ErrorCode
            == ServiceErrorCodes.InvalidCredentials);
        clock.Advance(TimeSpan.FromMinutes(1));
        registration.Password = password;
        checks.Add("OldDeviceTrustRequiresChallenge", access.Auth.BeginSignIn(Credentials(registration, newTrust))
            .Value?.Challenge is not null);

        AccountRegistration historical = NewRegistration();
        SeedHistorical(database, historical);
        SignInStep historicalAccess = access.VerifySignIn(historical, trust: true);
        UserSession verified = TestValue.Require(historicalAccess.Session);
        checks.Add("DeviceTrustRevoked", access.Accounts.RevokeDeviceTrust(verified.Token).Value);
        checks.Add("RevokingTrustPreservesSession", access.Auth.ResumeSession(verified.Token).IsSuccess);
        using VertigoDatabaseContext persisted = database.Open(runtime: true);
        checks.Add("HistoricalAccountVerified", persisted.Players.AsNoTracking().Single(player => player.PlayerId
            == verified.PlayerId).IsEmailVerified);
        checks.Add("GuestSessionAvailable", access.Auth.CreateGuestSession().Value?.IsGuest == true);
        checks.Add("ChallengeIdsCannotResumeSession", !access.DidChallengeResume);
        return checks;
    }

    private static async Task<Dictionary<string, bool>> ReadCredentialChangesAsync()
    {
        Dictionary<string, bool> checks = new();
        using MigrationDatabase database = new();
        database.Prepare();
        VerificationTestClock clock = new(DateTimeOffset.UtcNow);
        await using LobbyHarness host = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (clock, null, null), CreateSender());
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(host, mailpit);
        AccountRegistration account = NewRegistration();
        checks.Add("AccountRegistered", access.Register(account));
        SignInStep signIn = access.VerifySignIn(account, trust: true);
        UserSession first = TestValue.Require(signIn.Session);
        Guid friend = SeedRelationships(database, first.PlayerId);
        string trusted = TestValue.Require(signIn.DeviceCredential);
        UserSession second = TestValue.Require(access.Auth.BeginSignIn(Credentials(account,
            trusted)).Value?.Session);
        string oldAddress = account.Email;
        ReadPasswordChange(access, account, first.Token, checks);

        checks.Add("FirstSessionRevoked", !access.Auth.ResumeSession(first.Token).IsSuccess);
        checks.Add("SecondSessionRevoked", !access.Auth.ResumeSession(second.Token).IsSuccess);
        checks.Add("RevokedSessionCannotEditProfile", !access.Accounts.UpdateProfile(new ProfileUpdate
            { Username = account.Username }, second.Token).IsSuccess);
        checks.Add("PasswordNotice", access.LatestSubject(oldAddress) == "Your password was changed");
        clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep afterPassword = access.VerifySignIn(account, trust: true);
        UserSession third = TestValue.Require(afterPassword.Session);
        string newAddress = NewRegistration().Email;
        ReadEmailChange(access, account, (third.Token, newAddress), checks);

        checks.Add("EmailChangeRevokesSession", !access.Auth.ResumeSession(third.Token).IsSuccess);
        checks.Add("OldEmailNotice", access.LatestSubject(oldAddress) == "Your email address was changed");
        checks.Add("NewEmailNotice", access.LatestSubject(newAddress) == "Your email address was changed");
        clock.Advance(TimeSpan.FromMinutes(1));
        account.Email = newAddress;
        SignInStep afterEmail = access.VerifySignIn(account, trust: false);
        UserSession recovered = TestValue.Require(afterEmail.Session);
        checks.Add("EmailChangePreservesIdentity", first.PlayerId == recovered.PlayerId);
        checks.Add("NewEmailVerified", access.Accounts.GetAccountSecurity(recovered.Token).Value?.IsEmailVerified
            == true);
        checks.Add("NewSessionCanEditProfile", access.Accounts.UpdateProfile(new ProfileUpdate
            { Username = account.Username }, recovered.Token).Value);
        checks.Add("EmailChangePreservesFriends", TestValue.Require(access.Friends.GetFriends(recovered.Token).Value)
            .Any(row => row.PlayerId == friend));
        checks.Add("EmailChangePreservesWins", access.Statistics.GetMyRecord(recovered.Token).Value?.MatchesWon == 4);
        checks.Add("ChallengeIdsCannotResumeSession", !access.DidChallengeResume);
        return checks;
    }

    [VerificationMailpitFact]
    public async Task ConfirmEmail_AfterCoreWcfRestart_AcceptsFinalCode()
    {
        RestartedApproval approval = await ConfirmEmailAfterRestartAsync();

        Assert.Equal(AccountSecurityStage.Completed, approval.Stage);
    }

    [VerificationMailpitFact]
    public async Task ConfirmEmail_AfterCoreWcfRestart_RevokesOldSession()
    {
        RestartedApproval approval = await ConfirmEmailAfterRestartAsync();

        Assert.False(approval.CanResumeOldSession);
    }

    private static async Task<RestartedApproval> ConfirmEmailAfterRestartAsync()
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
            if (!access.Register(account))
            {
                throw new InvalidOperationException("The test account could not be registered.");
            }

            AccessChallenge signIn = TestValue.Require(access.Auth.BeginSignIn(Credentials(account)).Value?.Challenge);
            before = TestValue.Require(access.CompleteSignIn(signIn, account.Email, trust: false).Session);
            AccessChallenge first = TestValue.Require(access.Accounts.BeginEmailChange(new EmailChange
            {
                CurrentPassword = account.Password, NewEmail = updatedEmail
            }, before.Token).Value?.Challenge);
            next = TestValue.Require(access.Confirm(first, account.Email, before.Token).Challenge);
        }

        await using LobbyHarness restarted = await LobbyHarness.StartVerifiedAccessAsync(database.RuntimeConnection,
            (security.Item1, security.Item2, null), CreateSender());
        AccessNetworkFixture after = new(restarted, mailpit);
        AccountSecurityStage stage = after.Confirm(next, updatedEmail, before.Token).Stage;
        return new RestartedApproval(stage, after.Auth.ResumeSession(before.Token).IsSuccess);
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

    private static void ReadPasswordChange(AccessNetworkFixture access, AccountRegistration account, string token,
        Dictionary<string, bool> checks)
    {
        string proposed = NewRegistration().Password;
        AccessChallenge challenge = TestValue.Require(access.Accounts.BeginPasswordChange(
            new PasswordChange
        {
            CurrentPassword = account.Password, NewPassword = proposed, NewPasswordConfirmation = proposed,
                Language = "en"
        }, token).Value?.Challenge);
        checks.Add("PasswordChangeConfirmed", access.Confirm(challenge, account.Email, token).Stage
            == AccountSecurityStage.Completed);
        checks.Add("OldPasswordRejected", access.Auth.BeginSignIn(Credentials(account)).ErrorCode
            == ServiceErrorCodes.InvalidCredentials);
        account.Password = proposed;
    }

    private static void ReadEmailChange(AccessNetworkFixture access, AccountRegistration account,
        (string Token, string Address) change, Dictionary<string, bool> checks)
    {
        AccountSecurityStep first = TestValue.Require(access.Accounts.BeginEmailChange(new EmailChange
        {
            CurrentPassword = account.Password, NewEmail = change.Address, Language = "en"
        }, change.Token).Value);
        checks.Add("StartsWithCurrentEmail", first.Stage == AccountSecurityStage.CurrentEmail);
        checks.Add("NewAddressUncontactedBeforeApproval", access.MessageCount(change.Address) == 0);
        AccountSecurityStep second = access.Confirm(TestValue.Require(first.Challenge), account.Email, change.Token);
        checks.Add("MovesToNewEmail", second.Stage == AccountSecurityStage.NewEmail);
        checks.Add("NewAddressReceivesOneChallenge", access.MessageCount(change.Address) == 1);
        checks.Add("EmailChangeConfirmed", access.Confirm(TestValue.Require(second.Challenge), change.Address,
            change.Token).Stage == AccountSecurityStage.Completed);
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
            AccessChallenge challenge = TestValue.Require(Accounts.BeginRegistration(account).Value);
            AccessConfirmation confirmation = ReadProof(challenge, account.Email, trust: false);
            return Accounts.ConfirmRegistration(confirmation).Value;
        }

        internal bool DidChallengeResume { get; private set; }

        internal SignInStep VerifySignIn(AccountRegistration account, bool trust)
        {
            AccessChallenge challenge = TestValue.Require(Auth.BeginSignIn(Credentials(account)).Value?.Challenge);
            DidChallengeResume |= Auth.ResumeSession(challenge.OperationId.ToString("N")
                + challenge.ChallengeId.ToString("N")).IsSuccess;
            return CompleteSignIn(challenge, account.Email, trust);
        }

        internal SignInStep CompleteSignIn(AccessChallenge challenge, string email, bool trust)
        {
            return TestValue.Require(Auth.ConfirmSignIn(ReadProof(challenge, email, trust)).Value);
        }

        internal AccountSecurityStep Confirm(AccessChallenge challenge, string email, string token)
        {
            var result = Accounts.ConfirmSecurityChange(ReadProof(challenge, email, trust: false), token);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"Confirmation returned {result.Failure} {result.ErrorCode}.");
            }

            return TestValue.Require(result.Value);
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
        JsonElement match = messages.EnumerateArray().Single();
        string messageId = GetString(match, "ID");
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

    private static CapturedEmail CaptureEmail(JsonElement stored, MimeMessage mime)
    {
        string plain = TestValue.Require(mime.TextBody);
        string html = TestValue.Require(mime.HtmlBody);
        string? illustration = ReadIllustration(mime.Body);
        string? language = VerificationLanguages.SingleOrDefault(tag =>
            html.Contains($"lang=\"{tag}\"", StringComparison.Ordinal));
        string? expiry = ExpiryPhrases.SingleOrDefault(value =>
            ContainsInBothBodies(plain, html, value));
        string? code = ContainsInBothBodies(plain, html, SampleCode) ? SampleCode : null;
        bool htmlCodeIsEmphasized = code is null ? !plain.Contains(SampleCode) && !html.Contains(SampleCode)
            : html.Contains($"<strong>{code}</strong>", StringComparison.Ordinal);
        bool plainCodeIsSeparate = code is null || plain.ReplaceLineEndings("\n").Split('\n').Contains(code);
        bool usesInlineSource = illustration is not null
            && html.Contains($"src=\"cid:{illustration}\"", StringComparison.Ordinal);
        bool hasNoRemoteSource = !html.Contains("https://", StringComparison.OrdinalIgnoreCase)
            && !html.Contains("http://", StringComparison.OrdinalIgnoreCase);
        JsonElement from = stored.GetProperty("From");
        return new CapturedEmail(GetString(from, "Address"), GetString(from, "Name"), GetRecipient(stored),
            GetString(stored, "Subject"), Normalize(GetString(stored, "Text")), Normalize(GetString(stored, "HTML")),
            illustration, usesInlineSource, hasNoRemoteSource, htmlCodeIsEmphasized && plainCodeIsSeparate,
            language, code, expiry);
    }

    private static string? ReadIllustration(MimeEntity? body)
    {
        if (body is not MultipartAlternative alternatives || alternatives[0] is not TextPart { IsPlain: true }
            || alternatives[1] is not MultipartRelated related)
        {
            return null;
        }

        return related.OfType<MimePart>().Single(part => part.ContentType.MimeType == "image/png").ContentId;
    }

    private static MimeMessage ReadMimeMessage(HttpClient mailpit, JsonElement stored, CancellationToken cancellation)
    {
        string id = GetString(stored, "ID");
        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/v1/message/{id}/raw");
        using HttpResponseMessage response = mailpit.Send(request, cancellation);
        response.EnsureSuccessStatusCode();
        using Stream stream = response.Content.ReadAsStream(cancellation);
        return MimeMessage.Load(stream, cancellation);
    }

    private static string Normalize(string value) => value.ReplaceLineEndings("\n").Trim();

    private static string GetString(JsonElement value, string property)
    {
        return TestValue.Require(value.GetProperty(property).GetString());
    }

    private static string GetRecipient(JsonElement stored)
    {
        return GetString(stored.GetProperty("To").EnumerateArray().Single(), "Address");
    }

    private static bool ContainsInBothBodies(string plain, string html, string text)
    {
        return plain.Contains(text, StringComparison.Ordinal) && html.Contains(text, StringComparison.Ordinal);
    }

    private sealed record CapturedEmail(string Sender, string Name, string Recipient, string Subject,
        string PlainText, string Html, string? Illustration, bool UsesInlineSource, bool HasNoRemoteSource,
        bool HasValidCodeMarkup, string? Language, string? Code, string? Expiry);

    private sealed record VerificationDelivery(string Recipient, string Subject, bool ContainsExpiry,
        bool ContainsCodeInHtml, EmailVerificationOutcome Outcome);

    public sealed class JourneyEvidence
    {
        internal Lazy<Task<Dictionary<string, bool>>> VerifiedAccess { get; } = new(ReadVerifiedAccessAsync);
        internal Lazy<Task<Dictionary<string, bool>>> CredentialChanges { get; } = new(ReadCredentialChangesAsync);
    }

    private sealed record RestartedApproval(AccountSecurityStage Stage, bool CanResumeOldSession);

}


internal sealed class VerificationMailpitFactAttribute : FactAttribute
{
    public VerificationMailpitFactAttribute()
    {
        Skip = new SqlServerFactAttribute().Skip ?? new MailpitTheoryAttribute().Skip;
    }
}
