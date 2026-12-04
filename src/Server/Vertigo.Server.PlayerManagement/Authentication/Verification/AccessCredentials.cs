using System.Security.Cryptography;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class AccessCredentials
{
    private readonly IPasswordHasher _passwords;
    private readonly PlayerCredentialsVerifier _credentials;
    private readonly EmailVerificationCode _keys;

    public AccessCredentials(IPasswordHasher passwords, PlayerCredentialsVerifier credentials,
        EmailVerificationCode keys)
    {
        _passwords = passwords;
        _credentials = credentials;
        _keys = keys;
    }

    internal (string Hash, string Salt) HashPassword(string password)
    {
        string salt = _passwords.GenerateSalt();
        return (_passwords.HashPassword(password, salt), salt);
    }

    internal Player Authenticate(LoginCredentials input)
    {
        ValidateCredentials(input);
        return _credentials.FindVerifiedPlayer(input.Username.Trim(), input.Password)
            ?? throw AccessFaults.Create(ServiceErrorCodes.InvalidCredentials, ServiceMessageKeys.InvalidCredentials);
    }

    internal bool VerifyPassword(Player player, string? password)
    {
        return !string.IsNullOrWhiteSpace(password) && password.Length <= RegistrationRules.PasswordMaximumLength
            && _passwords.VerifyPassword(password, player.PasswordHash, player.PasswordSalt);
    }

    internal byte[] BindAccount(Player player)
    {
        return _keys.AccessBinding(player);
    }

    internal string DeviceKey(string credential)
    {
        return _keys.DeviceKey(credential);
    }

    internal Player RequireCurrentPlayer(VerifiedAccessTransaction database, PendingAccess pending)
    {
        Player? player = pending.PlayerId is Guid playerId ? database.FindPlayer(playerId) : null;
        return player is not null && CryptographicOperations.FixedTimeEquals(BindAccount(player), RequireBinding(
            pending))
            ? player : throw AccessFaults.Context();
    }

    internal static byte[] RequireBinding(PendingAccess pending)
    {
        return pending.SecurityBinding ?? throw AccessFaults.Context();
    }

    internal static void RequireAvailable(VerifiedAccessTransaction database, PendingAccess pending)
    {
        if (database.IsUsernameTaken(pending.Username))
        {
            throw AccessFaults.Create(ServiceErrorCodes.UsernameAlreadyRegistered,
                ServiceMessageKeys.UsernameAlreadyRegistered);
        }

        if (database.IsEmailTaken(pending.Email))
        {
            throw AccessFaults.Create(ServiceErrorCodes.EmailAlreadyRegistered,
                ServiceMessageKeys.EmailAlreadyRegistered);
        }
    }

    internal static void ValidateRegistration(AccountRegistration? input, bool requireConfirmation)
    {
        if (input is null || RegistrationRules.ValidateUsername(input.Username) != FieldValidationError.None
            || RegistrationRules.ValidateEmail(input.Email) != FieldValidationError.None
            || RegistrationRules.ValidatePassword(input.Password) != FieldValidationError.None
            || (requireConfirmation && RegistrationRules.ValidateConfirmation(input.Password,
                input.PasswordConfirmation)
                != FieldValidationError.None))
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidRegistrationData,
                ServiceMessageKeys.InvalidRegistrationData);
        }
    }

    internal static void ValidateCredentials(LoginCredentials? input)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Username) || string.IsNullOrWhiteSpace(input.Password)
            || input.Username.Length > RegistrationRules.UsernameMaximumLength
            || input.Password.Length > RegistrationRules.PasswordMaximumLength)
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

}
