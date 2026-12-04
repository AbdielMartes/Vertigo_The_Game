using System.Security.Cryptography;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class AccessCredentials
{
    private readonly IPasswordHasher _passwords;
    private readonly PlayerCredentialsVerifier _credentials;
    private readonly EmailVerificationCode _keys;

    public AccessCredentials(IPasswordHasher passwords, PlayerCredentialsVerifier credentials, EmailVerificationCode keys)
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

    internal bool VerifyPassword(Player player, string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length <= RegistrationRules.PasswordMaximumLength
        && _passwords.VerifyPassword(password, player.PasswordHash, player.PasswordSalt);

    internal byte[] BindAccount(Player player) => _keys.AccessBinding(player);

    internal string DeviceKey(string credential) => _keys.DeviceKey(credential);

    internal Player RequireCurrentPlayer(VertigoDatabaseContext database, PendingAccess pending)
    {
        Player? player = database.Players.Find(pending.PlayerId!);
        return player is not null && CryptographicOperations.FixedTimeEquals(BindAccount(player), pending.SecurityBinding!)
            ? player : throw AccessFaults.Context();
    }

    internal static void RequireAvailable(VertigoDatabaseContext database, PendingAccess pending)
    {
        if (database.Players.Any(player => player.Username == pending.Username))
        {
            throw AccessFaults.Create(ServiceErrorCodes.UsernameAlreadyRegistered, ServiceMessageKeys.UsernameAlreadyRegistered);
        }

        if (database.Players.Any(player => player.Email == pending.Email))
        {
            throw AccessFaults.Create(ServiceErrorCodes.EmailAlreadyRegistered, ServiceMessageKeys.EmailAlreadyRegistered);
        }
    }

    internal static void ValidateRegistration(AccountRegistration? input, bool requireConfirmation)
    {
        if (input is null || RegistrationRules.ValidateUsername(input.Username) != FieldValidationError.None
            || RegistrationRules.ValidateEmail(input.Email) != FieldValidationError.None
            || RegistrationRules.ValidatePassword(input.Password) != FieldValidationError.None
            || (requireConfirmation && RegistrationRules.ValidateConfirmation(input.Password, input.PasswordConfirmation)
                != FieldValidationError.None))
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidRegistrationData, ServiceMessageKeys.InvalidRegistrationData);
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
