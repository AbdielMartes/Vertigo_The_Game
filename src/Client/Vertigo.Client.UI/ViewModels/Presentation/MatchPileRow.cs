using System.Collections.Generic;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed class MatchPileRow : ViewModelBase
{
    private bool _isCompatible;
    private bool _isPlanCompatible;
    private bool _canDismantle;
    private string _compatibilityText = string.Empty;
    private IReadOnlyList<int> _planModules = [];

    public int Position { get; init; }
    public int? TopCardNumber { get; init; }
    public required string Label { get; init; }
    public string TopCardText { get; init; } = string.Empty;
    public int Count { get; init; }

    public bool IsCompatible
    {
        get
        {
            return _isCompatible;
        }
        set
        {
            SetProperty(ref _isCompatible, value);
        }
    }

    public bool IsPlanCompatible
    {
        get
        {
            return _isPlanCompatible;
        }
        set
        {
            SetProperty(ref _isPlanCompatible, value);
        }
    }

    public bool CanDismantle
    {
        get
        {
            return _canDismantle;
        }
        set
        {
            SetProperty(ref _canDismantle, value);
        }
    }

    public string CompatibilityText
    {
        get
        {
            return _compatibilityText;
        }
        set
        {
            SetProperty(ref _compatibilityText, value);
        }
    }

    public bool IsEmpty => !TopCardNumber.HasValue;
    public bool HasPlanModules => _planModules.Count > 0;

    public IReadOnlyList<int> PlanModules
    {
        get => _planModules;
        internal set
        {
            if (SetProperty(ref _planModules, value))
            {
                OnPropertyChanged(nameof(HasPlanModules));
            }
        }
    }
}
