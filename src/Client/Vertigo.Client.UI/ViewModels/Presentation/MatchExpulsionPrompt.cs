using CommunityToolkit.Mvvm.Input;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed record MatchExpulsionPrompt
{
    public required long BallotId { get; init; }
    public required string Heading { get; init; }
    public required string CountText { get; init; }
    public required string StatusText { get; init; }
    public required bool CanRespond { get; init; }
    public required bool CanHide { get; init; }
    public required string AcceptText { get; init; }
    public required string RejectText { get; init; }
    public required string HideText { get; init; }
    public required IAsyncRelayCommand AcceptCommand { get; init; }
    public required IAsyncRelayCommand RejectCommand { get; init; }
    public required IRelayCommand HideCommand { get; init; }

    public bool HasStatus => StatusText.Length > 0;
}
