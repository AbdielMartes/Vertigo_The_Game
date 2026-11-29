using System;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.Networking;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Client.UI.ViewModels;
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
                desktop.Exit += OnDesktopExit;
                if (TryInitializeTransport(_services, desktop))
                {
                    IUserSettingsStore settingsStore = _services.GetRequiredService<IUserSettingsStore>();
                    UiLanguage.Apply(settingsStore.Load().Language);
                    desktop.MainWindow = new MainWindow
                    {
                        DataContext = _services.GetRequiredService<MainViewModel>()
                    };
                }
            }
            catch (Exception ex)
            {
                ReportStartupFailure(desktop, $"Client dependency initialization failed ({ex.GetType().Name}).");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ServiceProvider BuildServices()
    {
        ServiceCollection registrations = new();
        registrations.AddVertigoClientNetworking();
        registrations.AddSingleton<ITextLocalizer, TextLocalizer>();
        registrations.AddSingleton<IClientErrorText, ClientErrorText>();
        registrations.AddSingleton<ISessionGuard, SessionGuard>();
        registrations.AddTransient<UiServices>();
        registrations.AddTransient<UiNavigationContext>();
        registrations.AddTransient<AccessContext>();
        registrations.AddTransient<LobbyContext>();
        registrations.AddTransient<HomeContext>();
        registrations.AddSingleton<IUserSettingsStore, JsonUserSettingsStore>();
        registrations.AddSingleton<SettingsViewModel>();
        registrations.AddSingleton<ProfileNavigation>();
        registrations.AddSingleton<ProfileViewModel>();
        registrations.AddSingleton<RankingViewModel>();
        registrations.AddTransient<MainScreensContext>();
        registrations.AddTransient<MainContext>();
        registrations.AddSingleton<AccessViewModel>();
        registrations.AddSingleton<PlayViewModel>();
        registrations.AddSingleton<HomeViewModel>();
        registrations.AddTransient<MatchBoardContext>();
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

    private static bool TryInitializeTransport(
        IServiceProvider services, IClassicDesktopStyleApplicationLifetime desktop)
    {
        bool initialized = false;
        try
        {
            IClientNetTcpTransport transport = services.GetRequiredService<IClientNetTcpTransport>();
            transport.ValidateTrustConfiguration();
            initialized = true;
        }
        catch (InvalidOperationException ex)
        {
            ReportStartupFailure(desktop, ex.Message);
        }

        return initialized;
    }

    private static void ReportStartupFailure(IClassicDesktopStyleApplicationLifetime desktop, string message)
    {
        const int StartupFailure = 1;
        Console.Error.WriteLine(message);
        Dispatcher.UIThread.Post(() => desktop.Shutdown(StartupFailure));
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs eventArgs)
    {
        _services?.Dispose();
        _services = null;
    }
}
