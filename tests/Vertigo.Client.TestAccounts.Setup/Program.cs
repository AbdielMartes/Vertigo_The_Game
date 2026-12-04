using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

const string HostUsernameKey = "VERTIGO_TEST_HOST_USER";
const string HostPasswordKey = "VERTIGO_TEST_HOST_PASSWORD";
const string InviteeUsernameKey = "VERTIGO_TEST_INVITEE_USER";
const string InviteePasswordKey = "VERTIGO_TEST_INVITEE_PASSWORD";

string? hostName = Environment.GetEnvironmentVariable(HostUsernameKey);
string? hostPassword = Environment.GetEnvironmentVariable(HostPasswordKey);
string? inviteeName = Environment.GetEnvironmentVariable(InviteeUsernameKey);
string? inviteePassword = Environment.GetEnvironmentVariable(InviteePasswordKey);

int exitCode = 2;
if (string.IsNullOrWhiteSpace(hostName) || string.IsNullOrWhiteSpace(hostPassword)
    || string.IsNullOrWhiteSpace(inviteeName) || string.IsNullOrWhiteSpace(inviteePassword))
{
    await Console.Error.WriteLineAsync("CONFIGURATION REQUIRED: set the four VERTIGO_TEST_* variables.");
}
else if (string.Equals(hostName, inviteeName, StringComparison.OrdinalIgnoreCase))
{
    await Console.Error.WriteLineAsync("FAIL: Test accounts must have different usernames.");
}
else
{
    ServiceCollection registrations = new();
    registrations.AddVertigoClientNetworking();
    using ServiceProvider provider = registrations.BuildServiceProvider();
    IAccountClient accounts = provider.GetRequiredService<IAccountClient>();

    bool hostReady = PrepareAccount(new LoginCredentials { Username = hostName, Password = hostPassword }, "host");
    bool inviteeReady = PrepareAccount(
        new LoginCredentials { Username = inviteeName, Password = inviteePassword },
        "invitee");

    bool accountsReady = hostReady && inviteeReady;
    if (accountsReady)
    {
        Console.WriteLine("PASS: Both registered test accounts are ready.");
    }
    else
    {
        await Console.Error.WriteLineAsync("FAIL: Registered test accounts are not ready.");
    }

    exitCode = accountsReady ? 0 : 1;

    bool PrepareAccount(LoginCredentials credentials, string label)
    {
        ClientResult<bool> register = SmokeVerifiedAccess.Register(accounts, credentials);
        bool ready = register.IsSuccess && register.Value;
        if (ready || register.ErrorCode == ServiceErrorCodes.UsernameAlreadyRegistered)
        {
            Console.WriteLine($"PASS: {label} registered test account is ready.");
            ready = true;
        }
        else
        {
            Console.Error.WriteLine($"FAIL: {label} registration: {register.Failure} ({register.ErrorCode}).");
        }

        return ready;
    }
}

return exitCode;
