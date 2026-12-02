namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed class MatchPileRow : ViewModelBase
{
    private bool _isCompatible;
    private string _compatibilityText = string.Empty;

    public int Position { get; init; }
    public int? TopCardNumber { get; init; }
    public required string Label { get; init; }
    public string TopCardText { get; init; } = string.Empty;
    public int Count { get; init; }

    public bool IsCompatible
    {
        get => _isCompatible;
        set => SetProperty(ref _isCompatible, value);
    }

    public string CompatibilityText
    {
        get => _compatibilityText;
        set => SetProperty(ref _compatibilityText, value);
    }

    public bool IsEmpty => !TopCardNumber.HasValue;
}
