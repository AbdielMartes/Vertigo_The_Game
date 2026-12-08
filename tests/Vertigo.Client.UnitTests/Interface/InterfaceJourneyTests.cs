using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.VisualTree;

using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Controls;
using Vertigo.Client.UI.Views;
using Vertigo.Client.UnitTests.Networking;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

[Collection(nameof(ClientNetTcpEnvironment))]
public sealed class InterfaceJourneyTests
{
    private const string RoomCode = "ABC234";
    private const string Username = "Builder";
    private const string Password = "Fixture1!";

    [Fact]
    public async Task Login_ValidCredentials_ShowsHomeView()
    {
        bool showsHome = await ReadLoginAsync(AllowLogin, static ui => ui.ShowsView<HomeView>());

        Assert.True(showsHome);
    }

    [Fact]
    public async Task Login_RejectedCredentials_KeepsAccessView()
    {
        bool showsAccess = await ReadLoginAsync(RejectLogin, static ui => ui.ShowsView<AccessView>());

        Assert.True(showsAccess);
    }

    [Theory]
    [InlineData("es", "Usuario o contraseña incorrectos.")]
    [InlineData("en", "Incorrect username or password.")]
    public async Task Login_RejectedCredentials_ShowsLocalizedError(string language, string expected)
    {
        bool showsError = await ReadLoginAsync(RejectLogin, ui => ui.ShowsText(expected), language);

        Assert.True(showsError);
    }

    [Fact]
    public async Task Login_RejectedCredentials_ReenablesLoginButton()
    {
        bool canRetry = await ReadLoginAsync(RejectLogin, static ui => ui.Button(ui.Access.LoginCommand)
            .IsEffectivelyEnabled);

        Assert.True(canRetry);
    }

    [Fact]
    public async Task Login_RejectedCredentials_PreservesEnteredUsername()
    {
        string? username = await ReadLoginAsync(RejectLogin,
            static ui => ui.Control<TextBox>("txtAccessUsername").Text);

        Assert.Equal(Username, username);
    }

    [Fact]
    public async Task Login_EmptyCredentials_ShowsValidation()
    {
        bool visible = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            await ui.ClickAsync(ui.Access.LoginCommand);
            return ui.ShowsText(ui.Text.Get("Access.MissingCredentials"));
        });

        Assert.True(visible);
    }

    [Fact]
    public async Task Login_UnreachableServer_ShowsTransportError()
    {
        bool visible = await ReadLoginAsync(ui => ui.Sessions.Begin = _ =>
                ClientResult<SignInStep>.TechnicalFailure(FailureKind.ServerUnreachable),
            static ui => ui.ShowsText(ui.Text.Get("Error.Connection")));

        Assert.True(visible);
    }

    [Fact]
    public async Task TypeText_LoginUsername_EnforcesCharacterLimit()
    {
        int length = await ReadAsync(ui =>
        {
            TextBox editor = ui.Control<TextBox>("txtAccessUsername");
            ui.TypeText(editor, new string('a', RegistrationRules.UsernameMaximumLength + 1));
            return Task.FromResult(editor.Text?.Length ?? 0);
        });

        Assert.Equal(RegistrationRules.UsernameMaximumLength, length);
    }

    [Fact]
    public async Task Guest_ValidSession_ShowsHomeView()
    {
        bool showsHome = await ReadAsync(async ui =>
        {
            ui.Sessions.Guest = () => ClientResult<UserSession>.Success(ui.SignIn(isGuest: true));
            await ui.InitializeAccessAsync();
            await ui.ClickAsync(ui.Access.GuestCommand);
            return ui.ShowsView<HomeView>();
        });

        Assert.True(showsHome);
    }

    [Fact]
    public async Task OpenPlay_FromHome_ShowsPlayView()
    {
        bool showsPlay = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenPlayCommand));
            return Task.FromResult(ui.ShowsView<PlayView>());
        });

        Assert.True(showsPlay);
    }

    [Fact]
    public async Task OpenSocial_FromHome_ShowsSocialView()
    {
        bool showsSocial = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenSocialCommand));
            return Task.FromResult(ui.ShowsView<SocialView>());
        });

        Assert.True(showsSocial);
    }

    [Fact]
    public async Task SelectTab_FromSocial_UpdatesViewModelBinding()
    {
        int selected = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenSocialCommand));
            TabControl tabs = ui.Window.GetVisualDescendants().OfType<TabControl>().Single();
            ui.Click((TabItem)tabs.Items[1]!);
            return Task.FromResult(ui.Social.SelectedTabIndex);
        });

        Assert.Equal(1, selected);
    }

    [Fact]
    public async Task OpenPlay_Guest_HidesRoomCreation()
    {
        bool visible = await ReadAsync(ui =>
        {
            ui.SignIn(isGuest: true);
            ui.Navigation.NavigateTo(NavigationPage.Play);
            ui.Layout();
            return Task.FromResult(ui.Control<Border>("brdCreateLobby").IsEffectivelyVisible);
        });

        Assert.False(visible);
    }

    [Fact]
    public async Task JoinCode_ShortCode_ShowsValidation()
    {
        bool visible = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            ui.TypeText(CodeEditor(ui), "ABC");
            await ui.ClickAsync(ui.Play.JoinCodeCommand);
            return ui.ShowsText(ui.Text.Get("Play.CodeLength"));
        });

        Assert.True(visible);
    }

    [Fact]
    public async Task TypeText_AfterInvalidCode_ClearsStaleValidation()
    {
        bool visible = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC");
            await ui.ClickAsync(ui.Play.JoinCodeCommand);
            ui.TypeText(editor, "234");
            return ui.ShowsText(ui.Text.Get("Play.CodeLength"));
        });

        Assert.False(visible);
    }

    [Fact]
    public async Task CreateRoom_RegisteredPlayer_ShowsLobbyView()
    {
        bool showsLobby = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            await ui.ClickAsync(ui.Play.CreateCommand);
            return ui.ShowsView<LobbyView>();
        });

        Assert.True(showsLobby);
    }

    [Fact]
    public async Task JoinCode_ValidCode_ShowsLobbyView()
    {
        bool showsLobby = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            ui.TypeText(CodeEditor(ui), RoomCode);
            await ui.ClickAsync(ui.Play.JoinCodeCommand);
            return ui.ShowsView<LobbyView>();
        });

        Assert.True(showsLobby);
    }

    [Fact]
    public async Task Login_PendingRequest_DisablesLoginButton()
    {
        bool canClick = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            ui.TypeText(ui.Control<TextBox>("txtAccessUsername"), Username);
            ui.TypeText(ui.Control<TextBox>("txtAccessPassword"), Password);
            using ManualResetEventSlim release = new(false);
            ui.Sessions.Begin = _ =>
            {
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not release the controlled login.");
                }

                return ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
                    ServiceMessageKeys.InvalidCredentials);
            };
            Button button = ui.Button(ui.Access.LoginCommand);

            try
            {
                ui.Click(button);
                Task pending = ui.Access.LoginCommand.ExecutionTask
                    ?? throw new InvalidOperationException("The login button did not start the request.");
                bool isEnabled = button.IsEffectivelyEnabled;
                release.Set();
                await pending;
                return isEnabled;
            }
            finally
            {
                release.Set();
            }
        });

        Assert.False(canClick);
    }

    [Fact]
    public async Task SendMessage_ModerationRejection_UsesThemeErrorBrush()
    {
        bool usesErrorBrush = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            await ui.ClickAsync(ui.Play.CreateCommand);
            ui.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(ServiceErrorCodes.ChatLanguageBlocked,
                ServiceMessageKeys.ChatLanguageBlocked);
            ui.TypeText(ui.Control<TextBox>("txtLobbyMessage"), "fixture");
            await ui.ClickAsync(ui.Lobby.SendMessageCommand);
            TextBlock notice = ui.Window.GetVisualDescendants().OfType<TextBlock>().Single(block =>
                block.IsEffectivelyVisible && block.Text == ui.Text.Get("Chat.ExplicitContent"));
            return Application.Current!.TryGetResource("ColorError", notice.ActualThemeVariant, out object? brush)
                && brush is ISolidColorBrush expected && notice.Foreground is ISolidColorBrush actual
                && actual.Color == expected.Color;
        });

        Assert.True(usesErrorBrush);
    }

    private static async Task<T> ReadAsync<T>(Func<InterfaceSession, Task<T>> read, string language = "es")
    {
        using HeadlessUnitTestSession headless = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        return await headless.Dispatch(async () =>
        {
            using InterfaceSession ui = new(language);
            ui.Open();
            return await read(ui);
        }, CancellationToken.None);
    }

    private static Task<T> ReadLoginAsync<T>(Action<InterfaceSession> arrange, Func<InterfaceSession, T> read,
        string language = "es")
    {
        return ReadAsync(async ui =>
        {
            arrange(ui);
            await ui.InitializeAccessAsync();
            ui.TypeText(ui.Control<TextBox>("txtAccessUsername"), Username);
            ui.TypeText(ui.Control<TextBox>("txtAccessPassword"), Password);
            await ui.ClickAsync(ui.Access.LoginCommand);
            return read(ui);
        }, language);
    }

    private static void AllowLogin(InterfaceSession ui)
    {
        ui.Sessions.Begin = request => request.Username == Username && request.Password == Password
            ? ClientResult<SignInStep>.Success(new SignInStep { Session = ui.SignIn() })
            : ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
                ServiceMessageKeys.InvalidCredentials);
    }

    private static void RejectLogin(InterfaceSession ui)
    {
        ui.Sessions.Begin = _ => ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
            ServiceMessageKeys.InvalidCredentials);
    }

    private static void OpenHome(InterfaceSession ui)
    {
        ui.SignIn();
        ui.Navigation.NavigateTo(NavigationPage.Home);
        ui.Layout();
    }

    private static void OpenPlay(InterfaceSession ui)
    {
        ui.SignIn();
        ui.Navigation.NavigateTo(NavigationPage.Play);
        ui.Layout();
    }

    private static LimitedTextBox CodeEditor(InterfaceSession ui)
    {
        return ui.Window.GetVisualDescendants().OfType<LimitedTextBox>().Single(editor =>
            editor.Classes.Contains("lobby-code"));
    }
}
