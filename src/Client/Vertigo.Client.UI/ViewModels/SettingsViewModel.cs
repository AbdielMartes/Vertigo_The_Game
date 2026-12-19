using System;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Security;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase, INavigationAware
{
    private readonly INavigator _navigation;
    private readonly IUserSettingsStore _store;
    private readonly ITextLocalizer _text;
    private string _language = "es";
    private bool _isFullScreen;
    private string _errorMessage = string.Empty;

    public AccountSecurityViewModel? Security { get; init; }
    public AccessConnectionViewModel? Connection { get; init; }
    public IRelayCommand BackCommand { get; }
    public IRelayCommand SaveCommand { get; }
    public IRelayCommand<string> ChooseLanguageCommand { get; }
    public IRelayCommand ResetGeneralCommand { get; }
    internal event Action<bool>? FullScreenChanged;
    internal event Action? LanguageChanged;

    public bool IsFullScreen
    {
        get => _isFullScreen;
        set
        {
            if (SetProperty(ref _isFullScreen, value))
            {
                FullScreenChanged?.Invoke(value);
                bool saved = _store.TrySaveFullScreen(value);
                ErrorMessage = saved ? string.Empty : _text.Get("Settings.SaveFailed");
            }
        }
    }

    public string GeneralText => _text.Get("Connection.General");
    public string FullScreenText => _text.Get("Settings.FullScreen");
    public string ResetGeneralText => _text.Get("Settings.ResetGeneral");
    public string ConnectionText => _text.Get("Connection.Server");
    public string ConnectionAccessText => _text.Get("Settings.ConnectionAtAccess");

    public string Language
    {
        get
        {
            return _language;
        }
        set
        {
            if (SetProperty(ref _language, value))
            {
                OnPropertyChanged(nameof(LanguageIndex));
            }
        }
    }

    public int LanguageIndex
    {
        get
        {
            return Language == "en" ? 1 : 0;
        }
        set
        {
            Language = value == 1 ? "en" : "es";
        }
    }

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            SetProperty(ref _errorMessage, value);
        }
    }

    public string HeadingText => _text.Get("Settings.Title");
    public string LanguageText => _text.Get("Settings.Language");
    public string SpanishText => _text.Get("Settings.Spanish");
    public string EnglishText => _text.Get("Settings.English");
    public bool IsSpanishSelected => Language == "es";
    public bool IsEnglishSelected => Language == "en";
    public string SaveText => _text.Get("Settings.Save");
    public string BackText => _text.Get("Navigation.Back");

    public SettingsViewModel(INavigator navigation, IUserSettingsStore store, ITextLocalizer text)
    {
        _navigation = navigation;
        _store = store;
        _text = text;
        BackCommand = new RelayCommand(() => _navigation.NavigateTo(NavigationPage.Home));
        SaveCommand = new RelayCommand(Save);
        ChooseLanguageCommand = new RelayCommand<string>(ChooseLanguage);
        ResetGeneralCommand = new RelayCommand(ResetGeneral);
        ResetAudioCommand = new RelayCommand(() => ChangeAudio(_audio.ResetVolumes()));
        UserSettings settings = _store.Load();
        _language = settings.Language;
        _isFullScreen = settings.IsFullScreen;
        InitializeAudio(settings.Audio);
    }

    public void OnNavigatedTo()
    {
        Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? "en" : "es";
        ErrorMessage = string.Empty;
        RefreshText();
        Security?.Open();
    }

    public void OnNavigatedFrom()
    {
        SavePendingAudio();
        Security?.Close();
        ErrorMessage = string.Empty;
    }

    private void Save()
    {
        if (JsonUserSettingsStore.IsSupportedLanguage(Language))
        {
            if (_store.TrySaveGeneral(Language, IsFullScreen))
            {
                UiLanguage.Apply(Language);
                ErrorMessage = string.Empty;
                RefreshText();
                Security?.RefreshLanguage();
                LanguageChanged?.Invoke();
            }
            else
            {
                ErrorMessage = _text.Get("Settings.SaveFailed");
            }
        }
        else
        {
            ErrorMessage = _text.Get("Settings.LanguageInvalid");
        }
    }

    private void ChooseLanguage(string? language)
    {
        if (language is "es" or "en")
        {
            Language = language;
            Save();
        }
    }

    private void ResetGeneral()
    {
        Language = "es";
        if (SetProperty(ref _isFullScreen, false, nameof(IsFullScreen)))
        {
            FullScreenChanged?.Invoke(false);
        }

        Save();
    }

    private void RefreshText()
    {
        OnPropertyChanged(string.Empty);
    }
}
