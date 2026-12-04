using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;

namespace Vertigo.Server.PlayerManagement.Registration.Services;

public sealed class PlayerProfileService
{
    private readonly IPlayerRepository _playerRepository;
    private readonly ISessionIdentityResolver _sessions;

    public PlayerProfileService(IPlayerRepository playerRepository, ISessionIdentityResolver sessions)
    {
        _playerRepository = playerRepository;
        _sessions = sessions;
    }

    internal SessionIdentity RequireIdentity(string sessionToken)
    {
        return _sessions.RequireRegistered(sessionToken);
    }

    internal bool UpdateProfile(ProfileUpdate profile, string sessionToken)
    {
        Guid playerId = RequireIdentity(sessionToken).PlayerId;
        if (profile is null || RegistrationRules.ValidateUsername(profile.Username) != FieldValidationError.None)
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        string? country = CountryCatalog.Normalize(profile.CountryCode);
        bool hasInvalidCountry = !string.IsNullOrWhiteSpace(profile.CountryCode) && country is null;
        bool hasInvalidAvatar = profile.AvatarId is int avatar && !Enum.IsDefined((ProfileAvatar)avatar);
        if (hasInvalidCountry || hasInvalidAvatar)
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        PlayerProfileUpdateResult result = _playerRepository.UpdateProfile(
            playerId, new PlayerProfileChanges(profile.Username.Trim(), country, profile.AvatarId));
        if (result == PlayerProfileUpdateResult.UsernameTaken)
        {
            throw AccessFaults.Create(
                ServiceErrorCodes.UsernameAlreadyRegistered,
                ServiceMessageKeys.UsernameAlreadyRegistered);
        }

        if (result == PlayerProfileUpdateResult.PlayerNotFound)
        {
            throw AccessFaults.Create(ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
        }

        return result == PlayerProfileUpdateResult.Updated;
    }

}
