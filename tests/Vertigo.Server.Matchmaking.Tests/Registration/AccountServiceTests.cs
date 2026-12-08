using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Registration.Services;

namespace Vertigo.Server.Matchmaking.Tests.Registration;

public sealed class AccountServiceTests
{
    private const string ValidPassword = "Clave2026!";
    private const string UpdatedPassword = "NuevaClave2026!";
    private const string Username = "Player";

    [Fact]
    public void RegisterAccount_LegacyRequest_ThrowsServiceFault()
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new()
        {
            Username = "Tester", Email = "tester@example.test", Password = "Strong1!"
        };

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => service.RegisterAccount(request));
    }

    [Fact]
    public void RegisterAccount_LegacyRequest_MatchesErrorCode()
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new()
        {
            Username = "Tester", Email = "tester@example.test", Password = "Strong1!"
        };

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            service.RegisterAccount(request)))!;

        Assert.Equal(ServiceErrorCodes.AccessVerificationRequired, fault.Detail.ErrorCode);
    }

    [Fact]
    public void RegisterAccount_LegacyRequest_LeavesEmptySavedPlayers()
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new()
        {
            Username = "Tester", Email = "tester@example.test", Password = "Strong1!"
        };

        _ = (FaultException<ServiceFault>)(Record.Exception(() => service.RegisterAccount(request)))!;

        Assert.Empty(repository.SavedPlayers);
    }

    [Theory]
    [InlineData("Invalid_Name", "player@example.com", ValidPassword)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "player@example.com", ValidPassword)]
    [InlineData("Player", "player@example", ValidPassword)]
    [InlineData("Player", "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefg@example.com", ValidPassword)]
    [InlineData("Player", "player@example.com", "short")]
    public void RegisterAccount_InvalidInput_ThrowsServiceFault(string username, string email, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new() { Username = username, Email = email, Password = password };

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => service.RegisterAccount(request));
    }

    [Theory]
    [InlineData("Invalid_Name", "player@example.com", ValidPassword)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "player@example.com", ValidPassword)]
    [InlineData("Player", "player@example", ValidPassword)]
    [InlineData("Player", "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefg@example.com", ValidPassword)]
    [InlineData("Player", "player@example.com", "short")]
    public void RegisterAccount_InvalidInput_MatchesErrorCode(string username, string email, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new() { Username = username, Email = email, Password = password };

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            service.RegisterAccount(request)))!;

        Assert.Equal(ServiceErrorCodes.InvalidRegistrationData, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData("Invalid_Name", "player@example.com", ValidPassword)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "player@example.com", ValidPassword)]
    [InlineData("Player", "player@example", ValidPassword)]
    [InlineData("Player", "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefg@example.com", ValidPassword)]
    [InlineData("Player", "player@example.com", "short")]
    public void RegisterAccount_InvalidInput_LeavesEmptySavedPlayers(string username, string email, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = CreateService(repository);
        AccountRegistration request = new() { Username = username, Email = email, Password = password };

        _ = (FaultException<ServiceFault>)(Record.Exception(() => service.RegisterAccount(request)))!;

        Assert.Empty(repository.SavedPlayers);
    }

    [Theory]
    [InlineData("Player", ValidPassword)]
    [InlineData("Player", "WrongClave2026!")]
    [InlineData("OtherPlayer", ValidPassword)]
    [InlineData("", "")]
    public void ChangePassword_LegacyRoute_ThrowsServiceFault(string username, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = new(new PlayerProfileService(repository, new RecordingSessionResolver(Guid.NewGuid(
            ))));
        PasswordChange change = new()
        {
            Username = username, CurrentPassword = password, NewPassword = UpdatedPassword
        };

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => service.ChangePassword(change, "session"));
    }

    [Theory]
    [InlineData("Player", ValidPassword)]
    [InlineData("Player", "WrongClave2026!")]
    [InlineData("OtherPlayer", ValidPassword)]
    [InlineData("", "")]
    public void ChangePassword_LegacyRoute_MatchesErrorCode(string username, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = new(new PlayerProfileService(repository, new RecordingSessionResolver(Guid.NewGuid(
            ))));
        PasswordChange change = new()
        {
            Username = username, CurrentPassword = password, NewPassword = UpdatedPassword
        };

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            service.ChangePassword(change, "session")))!;

        Assert.Equal(ServiceErrorCodes.AccessVerificationRequired, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData("Player", ValidPassword)]
    [InlineData("Player", "WrongClave2026!")]
    [InlineData("OtherPlayer", ValidPassword)]
    [InlineData("", "")]
    public void ChangePassword_LegacyRoute_LeavesEmptySavedPlayers(string username, string password)
    {
        RecordingPlayerRepository repository = new();
        AccountService service = new(new PlayerProfileService(repository, new RecordingSessionResolver(Guid.NewGuid(
            ))));
        PasswordChange change = new()
        {
            Username = username, CurrentPassword = password, NewPassword = UpdatedPassword
        };

        _ = (FaultException<ServiceFault>)(Record.Exception(() => service.ChangePassword(change, "session")))!;

        Assert.Empty(repository.SavedPlayers);
    }

    private static AccountService CreateService(RecordingPlayerRepository repository)
    {
        RecordingSessionResolver sessions = new(Guid.NewGuid());
        return new(new PlayerProfileService(repository, sessions));
    }

    private sealed class RecordingSessionResolver : ISessionIdentityResolver
    {
        private readonly SessionIdentity _identity;

        public RecordingSessionResolver(Guid playerId)
        {
            _identity = new SessionIdentity(playerId, Username, false);
        }

        public SessionIdentity? Resolve(string? token)
        {
            return _identity;
        }

        public SessionIdentity Require(string? token, string operation = "")
        {
            return _identity;
        }

        public SessionIdentity RequireRegistered(string? token, string operation = "")
        {
            return _identity;
        }
    }

    private sealed class RecordingPlayerRepository : IPlayerRepository
    {
        public List<Player> SavedPlayers { get; } = new();
        public string? CheckedUsername { get; private set; }
        public string? CheckedEmail { get; private set; }

        public bool HasUsername(string username)
        {
            CheckedUsername = username;

            return false;
        }

        public bool HasEmail(string email)
        {
            CheckedEmail = email;

            return false;
        }

        public bool CreatePlayer(Player player)
        {
            SavedPlayers.Add(player);

            return true;
        }

        public Player? GetPlayerById(Guid playerId)
        {
            return SavedPlayers.Find(player => player.PlayerId == playerId);
        }

        public Player? GetPlayerByUsername(string username)
        {
            throw new NotSupportedException();
        }

        public Player? GetPlayerByEmail(string email)
        {
            throw new NotSupportedException();
        }

        public List<Player> SearchPlayersByUsername(string searchTerm, Guid excludedPlayerId, int maximumResults)
        {
            throw new NotSupportedException();
        }

        public bool UpdatePasswordAndRevokeSessions(Guid playerId, string passwordHash, string passwordSalt)
        {
            throw new InvalidOperationException("The legacy route must not mutate credentials.");
        }

        public Vertigo.Server.DataAccess.Repositories.PlayerProfileUpdateResult UpdateProfile(
            Guid playerId, PlayerProfileChanges changes)
        {
            throw new NotSupportedException();
        }

        public bool UpdateLastLogin(Guid playerId, DateTime lastLoginAt)
        {
            throw new NotSupportedException();
        }
    }
}
