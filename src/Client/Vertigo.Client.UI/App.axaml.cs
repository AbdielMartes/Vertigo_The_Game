using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Security;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Client.UI.Views;

namespace Vertigo.Client.UI;

public partial class App : Application
{
    private ServiceProvider? _services;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                _services = BuildServices();
                desktop.Exit += HandleDesktopExit;
                IUserSettingsStore settingsStore = _services.GetRequiredService<IUserSettingsStore>();
                UiLanguage.Apply(settingsStore.Load().Language);
                desktop.MainWindow = CreateMainWindow(_services);
            }
            catch (Exception ex)
            {
                ReportStartupFailure(desktop, $"Client dependency initialization failed ({ex.GetType().Name}).");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static MainWindow CreateMainWindow(ServiceProvider services)
    {
        MainViewModel model = services.GetRequiredService<MainViewModel>();
        AudioPlayback audio = services.GetRequiredService<AudioPlayback>();
        MainWindow window = new()
        {
            DataContext = model,
            WindowState = model.Settings.IsFullScreen ? WindowState.FullScreen : WindowState.Normal,
            StopAudio = () =>
            {
                model.Settings.SavePendingAudio();
                audio.Dispose();
                return audio.Completion.WaitAsync(TimeSpan.FromSeconds(2));
            }
        };
        model.Settings.FullScreenChanged += full =>
            window.WindowState = full ? WindowState.FullScreen : WindowState.Normal;
        return window;
    }

    private static ServiceProvider BuildServices()
    {
        ServiceCollection registrations = new();
        registrations.AddSingleton<ActiveServerConnection>();
        registrations.AddSingleton<IClientTransportSource>(provider =>
            provider.GetRequiredService<ActiveServerConnection>());
        registrations.AddVertigoClientNetworking();
        registrations.RemoveAll<IClientNetTcpTransport>();
        registrations.AddSingleton<IServerAvailabilityProbe, ServerAvailabilityProbe>();
        registrations.AddSingleton<PreLoginConnection>();
        registrations.AddSingleton<AccessConnectionViewModel>();
        registrations.AddSingleton<ITextLocalizer>(_ => new TextLocalizer(static () => UiLanguage.SelectedCulture));
        registrations.AddSingleton<IClientErrorText, ClientErrorText>();
        registrations.AddSingleton<ISessionGuard, SessionGuard>();
        registrations.AddTransient<UiServices>();
        registrations.AddSingleton<UiNavigationContext>();
        registrations.AddTransient(provider => new AccessContext(provider.GetRequiredService<ISessionCoordinator>(),
            provider.GetRequiredService<UiNavigationContext>(), provider.GetRequiredService<PlayerSession>())
        {
            DeviceTrust = provider.GetRequiredService<DeviceTrustStore>()
        });
        registrations.AddTransient<LobbyContext>(provider =>
            new LobbyContext(provider.GetRequiredService<PlayerSession>(),
                provider.GetRequiredService<UiNavigationContext>(), provider.GetRequiredService<MatchViewModel>())
            {
                InvitePicker = provider.GetRequiredService<LobbyInvitePicker>()
            });
        registrations.AddSingleton<LobbyInvitePicker>();
        registrations.AddTransient<HomeContext>();
        registrations.AddSingleton<IUserSettingsStore, JsonUserSettingsStore>();
        registrations.AddSingleton<AudioPlayback>();
        registrations.AddSingleton<SecurityClientSession>();
        registrations.AddSingleton<AccountSecurityViewModel>();
        registrations.AddSingleton(provider => new SettingsViewModel(provider
            .GetRequiredService<Vertigo.Client.Core.Navigation.INavigator>(),
            provider.GetRequiredService<IUserSettingsStore>(), provider.GetRequiredService<ITextLocalizer>())
        {
            Security = provider.GetRequiredService<AccountSecurityViewModel>(),
            Connection = provider.GetRequiredService<AccessConnectionViewModel>(),
            AudioChanged = provider.GetRequiredService<AudioPlayback>().ChangePreferences
        });
        registrations.AddSingleton<ProfileSession>();
        registrations.AddSingleton<ProfileViewModel>();
        registrations.AddSingleton<RankingViewModel>();
        registrations.AddTransient(provider => new MainScreensContext
        {
            Lobby = provider.GetRequiredService<LobbyViewModel>(),
            Settings = provider.GetRequiredService<SettingsViewModel>(),
            Profile = provider.GetRequiredService<ProfileViewModel>(),
            Ranking = provider.GetRequiredService<RankingViewModel>()
        });
        registrations.AddTransient<MainContext>();
        registrations.AddSingleton<AccessViewModel>();
        registrations.AddSingleton<PlayViewModel>();
        registrations.AddSingleton<HomeViewModel>();
        registrations.AddSingleton<HomeNotificationsViewModel>();
        registrations.AddSingleton<PendingSocialNotifications>();
        registrations.AddSingleton(provider => new SocialNotificationSubscription(
            provider.GetRequiredService<PlayerSession>(), provider.GetRequiredService<IFriendshipNotificationClient>())
        {
            PlaySound = provider.GetRequiredService<AudioPlayback>().Play
        });
        registrations.AddTransient<MatchBoardContext>(provider =>
            new MatchBoardContext(provider.GetRequiredService<ILobbyClient>(),
                provider.GetRequiredService<PlayerSession>(), provider.GetRequiredService<UiNavigationContext>())
            {
                ServerConnection = provider.GetRequiredService<ActiveServerConnection>(),
                PlaySound = provider.GetRequiredService<AudioPlayback>().Play
            });
        registrations.AddSingleton<MatchViewModel>(provider =>
            new MatchViewModel(provider.GetRequiredService<MatchBoardContext>(),
                provider.GetRequiredService<IChatClient>()));
        registrations.AddSingleton<LobbyViewModel>();
        registrations.AddSingleton<SocialOperation>();
        registrations.AddSingleton<FriendsViewModel>();
        registrations.AddSingleton<BlockedPlayersViewModel>();
        registrations.AddTransient<LobbyInvitationContext>();
        registrations.AddSingleton<LobbyInvitationsViewModel>();
        registrations.AddTransient<SocialNavigationContext>();
        registrations.AddTransient<SocialViewModelContext>();
        registrations.AddTransient<MainSocialContext>();
        registrations.AddSingleton<SocialViewModel>();
        registrations.AddSingleton<MainViewModel>();

        return registrations.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static void ReportStartupFailure(IClassicDesktopStyleApplicationLifetime desktop, string message)
    {
        const int StartupFailure = 1;
        Console.Error.WriteLine(message);
        Dispatcher.UIThread.Post(() => desktop.Shutdown(StartupFailure));
    }

    private void HandleDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs eventArgs)
    {
        _services?.Dispose();
        _services = null;
    }
}
