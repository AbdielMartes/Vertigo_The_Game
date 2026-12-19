using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

return Run(args);

static int Run(string[] arguments)
{
    string mode = arguments.Length == 0 ? "guest" : arguments[0].ToLowerInvariant();
    if (arguments.Length > 1 || mode is not ("guest" or "login"))
    {
        Console.Error.WriteLine("Usage: dotnet run -- guest OR dotnet run -- login");
        return 2;
    }

    int result;
    try
    {
        ServiceCollection registrations = new();
        registrations.AddVertigoClientNetworking();
        using ServiceProvider services = registrations.BuildServiceProvider();
        ISessionCoordinator authentication = services.GetRequiredService<ISessionCoordinator>();
        ClientResult<UserSession>? login = SignIn(authentication, mode);
        result = RunSession(services, login, authentication);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(SmokeDiagnostic.Describe("Networking setup or authentication", ex));
        result = 1;
    }

    return result;
}

static ClientResult<UserSession>? SignIn(ISessionCoordinator authentication, string mode)
{
    const string UsernameVariable = "VERTIGO_TEST_HOST_USER";
    const string PasswordVariable = "VERTIGO_TEST_HOST_PASSWORD";
    ClientResult<UserSession>? result = null;
    if (mode == "guest")
    {
        result = authentication.CreateGuestSession();
    }
    else
    {
        string? username = Environment.GetEnvironmentVariable(UsernameVariable);
        string? password = Environment.GetEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            Console.Error.WriteLine($"CONFIGURATION REQUIRED: set {UsernameVariable} and {PasswordVariable}.");
        }
        else
        {
            result = SmokeVerifiedAccess.Login(authentication,
                new LoginCredentials { Username = username, Password = password });
        }
    }

    return result;
}

static int RunSession(ServiceProvider services, ClientResult<UserSession>? login, ISessionCoordinator authentication)
{
    if (login is null)
    {
        return 2;
    }

    int result = 1;
    PlayerSession session = services.GetRequiredService<PlayerSession>();
    if (!login.IsSuccess || login.Value is null)
    {
        Console.Error.WriteLine($"Login failed: {login.Failure}, {SmokeDiagnostic.KnownCode(login.ErrorCode)}");
    }
    else if (session.Generation is long generation)
    {
        Console.WriteLine($"Authenticated: {session.Username} (Guest={session.IsGuest})");
        Console.WriteLine("Token received: YES (value not printed)");

        try
        {
            result = session.IsGuest ? CheckGuestCannotHost(services, session.GetToken(generation))
                : ExerciseLobby(services, session.GetToken(generation));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(SmokeDiagnostic.Describe("Networking lobby and chat", ex));
        }
        finally
        {
            ClientResult<bool> logout = authentication.Logout();
            bool loggedOut = logout.IsSuccess && logout.Value && !session.IsAuthenticated;
            Console.WriteLine($"Logout: {loggedOut} ({logout.Failure})");
            if (!loggedOut)
            {
                result = 1;
            }
        }
    }
    else
    {
        Console.Error.WriteLine("The session was not stored locally.");
    }

    return result;
}

static int CheckGuestCannotHost(ServiceProvider services, string token)
{
    int exitCode = 1;
    try
    {
        services.GetRequiredService<ILobbyClient>().CreateLobby(true, 2, token);
    }
    catch (System.ServiceModel.FaultException<ServiceFault> ex)
        when (ex.Detail.ErrorCode == Vertigo.Contracts.Faults.ServiceErrorCodes.LobbyRegisteredHostRequired)
    {
        Console.WriteLine("Guest hosting correctly rejected.");
        exitCode = 0;
    }

    return exitCode;
}

static int ExerciseLobby(ServiceProvider services, string token)
{
    INavigator navigation = services.GetRequiredService<INavigator>();
    navigation.NavigateTo(NavigationPage.Home);
    Console.WriteLine($"Navigation: {navigation.CurrentPage}");

    ILobbyClient lobby = services.GetRequiredService<ILobbyClient>();
    lobby.PlayerJoined += (_, member) => Console.WriteLine($"Joined: {member.Username}");
    lobby.MessageReceived += (_, message) => Console.WriteLine($"Chat: {message.SenderUsername}: {message.Text}");

    string lobbyCode = lobby.CreateLobby(true, 2, token);
    Console.WriteLine($"Lobby created: {lobbyCode}");
    navigation.NavigateTo(NavigationPage.Lobby);
    IChatClient chat = services.GetRequiredService<IChatClient>();
    ClientResult<bool> sent = chat.SendMessage(lobbyCode, "Hello from Vertigo smoke test", token);
    Console.WriteLine($"Chat sent: {sent.IsSuccess && sent.Value} ({sent.Failure})");
    bool left = lobby.LeaveLobby(lobbyCode, token);
    Console.WriteLine($"Lobby left: {left}");

    return sent.IsSuccess && sent.Value && left ? 0 : 1;
}
