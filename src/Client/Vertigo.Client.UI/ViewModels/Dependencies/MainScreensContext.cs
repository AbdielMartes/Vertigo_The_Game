namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed class MainScreensContext
{
    public required LobbyViewModel Lobby { get; init; }
    public required SettingsViewModel Settings { get; init; }
    public required ProfileViewModel Profile { get; init; }
    public required RankingViewModel Ranking { get; init; }
}
