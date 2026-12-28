using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class ProfileViewModel : ViewModelBase, INavigationAware
{
    private readonly ProfileSession _profile;
    private readonly UiNavigationContext _ui;
    private (Guid PlayerId, NavigationPage Source)? _target;
    private string _publicUsername = string.Empty;
    private int _generation;
    private PlayerMatchRecord? _record;
    private string _recordStatus = string.Empty;
    private bool _isEditing;
    private string _draftUsername = string.Empty;
    private ProfileCountryOption? _draftCountry;
    private bool _isRenaming;
    private bool _isConfirmingUsername;
    private string _renameError = string.Empty;
    private ProfileAvatarOption? _draftAvatar;
    private string _editError = string.Empty;

    public IRelayCommand BackCommand { get; }
    public IRelayCommand EditCommand { get; }
    public IRelayCommand CancelEditCommand { get; }
    public IAsyncRelayCommand SaveProfileCommand { get; }
    public IRelayCommand BeginRenameCommand { get; }
    public IRelayCommand CancelRenameCommand { get; }
    public IRelayCommand ReviewUsernameCommand { get; }
    public IAsyncRelayCommand ConfirmUsernameCommand { get; }

    public IReadOnlyList<ProfileCountryOption> CountryChoices { get; private set; } = [];
    public IReadOnlyList<ProfileAvatarOption> AvatarChoices { get; private set; } = [];
    public bool IsSaving => SaveProfileCommand.IsRunning || ConfirmUsernameCommand.IsRunning;

    public string HeadingText => _ui.Services.Text.Get(IsEditing ? "Profile.Edit" : "Profile.Title");
    public string ChangeUsernameText => _ui.Services.Text.Get("Profile.ChangeUsername");
    public string NewUsernameText => _ui.Services.Text.Get("Profile.NewUsername");
    public string ReviewUsernameText => _ui.Services.Text.Get("Profile.ReviewUsername");
    public string ConfirmUsernameText => _ui.Services.Text.Get("Profile.ConfirmUsername");
    public string UsernameWarningText => _ui.Services.Text.Get("Profile.UsernameWarning");
    public string BackText => _ui.Services.Text.Get("Navigation.Back");
    public string MatchesPlayedText => _ui.Services.Text.Get("Profile.MatchesPlayed");
    public string MatchesWonText => _ui.Services.Text.Get("Profile.MatchesWon");
    public string WinRateText => _ui.Services.Text.Get("Profile.WinRate");
    public string CreatedYearText => _ui.Services.Text.Get("Profile.CreatedYear");
    public string CountryText => _ui.Services.Text.Get("Profile.Country");
    public string EditProfileText => _ui.Services.Text.Get("Profile.Edit");
    public string UsernameText => _ui.Services.Text.Get("Profile.Username");
    public string AvatarText => _ui.Services.Text.Get("Profile.Avatar");
    public string SaveText => _ui.Services.Text.Get("Profile.Save");
    public string CancelText => _ui.Services.Text.Get("Profile.Cancel");

    public bool AreStatisticsVisible => _target.HasValue || IsOwnRegisteredProfile;
    private bool IsOwnRegisteredProfile => _profile.RegisteredGeneration is not null
        && (!_target.HasValue || _target.Value.PlayerId == _profile.PlayerId);
    public bool CanShowEdit => IsOwnRegisteredProfile && !IsEditing;
    public bool IsRecordAvailable => _record is not null;
    public string Username => _target.HasValue && !IsOwnRegisteredProfile ? _publicUsername : _profile.Username;
    public string AccountType => _ui.Services.Text.Get(AreStatisticsVisible
        ? "Home.RegisteredAccount" : "Home.GuestAccount");
    public IImage? Avatar
    {
        get
        {
            int? avatarId = _record is null && !_target.HasValue ? _profile.AvatarId : _record?.AvatarId;
            return AvatarCatalog.Resolve(avatarId);
        }
    }

    public bool IsEditing
    {
        get
        {
            return _isEditing;
        }
        private set
        {
            if (SetProperty(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(CanShowEdit));
                OnPropertyChanged(nameof(HeadingText));
            }
        }
    }

    public string DraftUsername
    {
        get
        {
            return _draftUsername;
        }
        set
        {
            if (SetProperty(ref _draftUsername, value))
            {
                RenameError = string.Empty;
                IsConfirmingUsername = false;
            }
        }
    }

    public ProfileCountryOption? DraftCountry
    {
        get
        {
            return _draftCountry;
        }
        set
        {
            if (SetProperty(ref _draftCountry, value))
            {
                EditError = string.Empty;
            }
        }
    }

    public ProfileAvatarOption? DraftAvatar
    {
        get
        {
            return _draftAvatar;
        }
        set
        {
            SetProperty(ref _draftAvatar, value);
        }
    }

    public bool IsRenaming
    {
        get
        {
            return _isRenaming;
        }
        private set
        {
            SetProperty(ref _isRenaming, value);
        }
    }

    public bool IsConfirmingUsername
    {
        get
        {
            return _isConfirmingUsername;
        }
        private set
        {
            SetProperty(ref _isConfirmingUsername, value);
        }
    }

    public string RenameError
    {
        get
        {
            return _renameError;
        }
        private set
        {
            SetProperty(ref _renameError, value);
        }
    }

    public string EditError
    {
        get
        {
            return _editError;
        }
        private set
        {
            if (SetProperty(ref _editError, value))
            {
                OnPropertyChanged(nameof(HasEditError));
            }
        }
    }

    public bool HasEditError => EditError.Length > 0;
    public string MatchesPlayed => _record?.MatchesPlayed.ToString(CultureInfo.CurrentUICulture) ?? string.Empty;
    public string MatchesWon => _record?.MatchesWon.ToString(CultureInfo.CurrentUICulture) ?? string.Empty;
    public string CreatedYear => _record?.CreatedYear?.ToString(CultureInfo.CurrentUICulture)
        ?? _ui.Services.Text.Get("Profile.YearUnavailable");
    public string Country => ProfileCountryChoices.DisplayName(_record?.CountryCode, _ui.Services.Text);

    public string WinRate
    {
        get
        {
            return _record is { MatchesPlayed: > 0 } record
                ? ((double)record.MatchesWon / record.MatchesPlayed).ToString("P0", CultureInfo.CurrentUICulture)
                : _ui.Services.Text.Get("Profile.NoMatches");
        }
    }

    public string RecordStatus
    {
        get
        {
            return _recordStatus;
        }
        private set
        {
            SetProperty(ref _recordStatus, value);
        }
    }

    public ProfileViewModel(ProfileSession profile, UiNavigationContext ui)
    {
        _profile = profile;
        _ui = ui;
        BackCommand = new RelayCommand(() => _ui.Navigation.NavigateTo(_target?.Source ?? NavigationPage.Home));
        EditCommand = new RelayCommand(BeginEdit);
        CancelEditCommand = new RelayCommand(CancelEdit);
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync);
        BeginRenameCommand = new RelayCommand(BeginRename);
        CancelRenameCommand = new RelayCommand(CancelRename);
        ReviewUsernameCommand = new RelayCommand(ReviewUsername);
        ConfirmUsernameCommand = new AsyncRelayCommand(ConfirmUsernameAsync);
        SaveProfileCommand.PropertyChanged += HandleSaveCommandPropertyChanged;
        ConfirmUsernameCommand.PropertyChanged += HandleSaveCommandPropertyChanged;
    }

    public void OnNavigatedTo()
    {
        _target = _ui.TakeProfile();
        _publicUsername = string.Empty;
        _record = null;
        RecordStatus = AreStatisticsVisible ? _ui.Services.Text.Get("Profile.Loading") : string.Empty;
        OnPropertyChanged(nameof(HeadingText));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(MatchesPlayedText));
        OnPropertyChanged(nameof(MatchesWonText));
        OnPropertyChanged(nameof(WinRateText));
        OnPropertyChanged(nameof(CreatedYearText));
        OnPropertyChanged(nameof(CountryText));
        OnPropertyChanged(nameof(ChangeUsernameText));
        OnPropertyChanged(nameof(NewUsernameText));
        OnPropertyChanged(nameof(ReviewUsernameText));
        OnPropertyChanged(nameof(ConfirmUsernameText));
        OnPropertyChanged(nameof(UsernameWarningText));
        OnPropertyChanged(nameof(EditProfileText));
        OnPropertyChanged(nameof(UsernameText));
        OnPropertyChanged(nameof(AvatarText));
        OnPropertyChanged(nameof(SaveText));
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(Username));
        OnPropertyChanged(nameof(AccountType));
        OnPropertyChanged(nameof(AreStatisticsVisible));
        OnPropertyChanged(nameof(CanShowEdit));
        NotifyRecordChanged();
        int generation = ++_generation;
        if (_profile.Generation is { } session && AreStatisticsVisible)
        {
            _ = _target is { } target
                ? LoadPublicRecordAsync(session, target.PlayerId, generation)
                : LoadRecordAsync(session, generation);
        }
    }

    public void OnNavigatedFrom()
    {
        _generation++;
        _record = null;
        RecordStatus = string.Empty;
        CancelEdit();
        NotifyRecordChanged();
    }

    private void BeginEdit()
    {
        if (IsOwnRegisteredProfile && _record is { } record)
        {
            CountryChoices = ProfileCountryChoices.Build(record.CountryCode, _ui.Services.Text);
            AvatarChoices = AvatarCatalog.Avatars.Select(avatar => new ProfileAvatarOption(
                (int)avatar, _ui.Services.Text.Get("Profile.Avatar." + avatar), AvatarCatalog.Resolve((int)avatar)))
                .ToArray();
            OnPropertyChanged(nameof(CountryChoices));
            OnPropertyChanged(nameof(AvatarChoices));
            DraftUsername = Username;
            string? code = CountryCatalog.Normalize(record.CountryCode);
            DraftCountry = CountryChoices.First(option => option.Code == code);
            int selectedAvatarId = (int)AvatarCatalog.GetAvatar(record.AvatarId);
            DraftAvatar = AvatarChoices.First(option => option.Id == selectedAvatarId);
            EditError = string.Empty;
            IsEditing = true;
        }
    }

    private void HandleSaveCommandPropertyChanged(object? sender,
        System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
        {
            OnPropertyChanged(nameof(IsSaving));
        }
    }

    private void BeginRename()
    {
        if (IsEditing && IsOwnRegisteredProfile && !SaveProfileCommand.IsRunning)
        {
            DraftUsername = Username;
            IsRenaming = true;
            RenameError = string.Empty;
            IsConfirmingUsername = false;
        }
    }

    private void CancelRename()
    {
        if (!ConfirmUsernameCommand.IsRunning)
        {
            ClearRename();
        }
    }

    private void ClearRename()
    {
        IsRenaming = false;
        IsConfirmingUsername = false;
        RenameError = string.Empty;
        DraftUsername = string.Empty;
    }

    private void CancelEdit()
    {
        IsEditing = false;
        ClearRename();
        EditError = string.Empty;
    }

    private void ReviewUsername()
    {
        if (IsEditing && IsRenaming && !ConfirmUsernameCommand.IsRunning)
        {
            IsConfirmingUsername = ValidateNewUsername();
        }
    }

    private bool ValidateNewUsername()
    {
        FieldValidationError error = RegistrationRules.ValidateUsername(DraftUsername);
        bool valid = false;
        if (error != FieldValidationError.None)
        {
            RenameError = _ui.Services.Text.Get("Access.Validation.Username." + error);
        }
        else if (string.Equals(DraftUsername.Trim(), Username, StringComparison.Ordinal))
        {
            RenameError = _ui.Services.Text.Get("Profile.UsernameUnchanged");
        }
        else
        {
            RenameError = string.Empty;
            valid = true;
        }

        return valid;
    }

    private async Task ConfirmUsernameAsync()
    {
        if (IsEditing && IsRenaming && IsConfirmingUsername && !SaveProfileCommand.IsRunning
            && IsOwnRegisteredProfile && ValidateNewUsername() && _profile.RegisteredGeneration is long session)
        {
            string username = DraftUsername.Trim();
            IsConfirmingUsername = false;
            await StoreProfileAsync(session, username, null);
        }
    }

    private async Task SaveProfileAsync()
    {
        if (IsEditing && !IsRenaming && !ConfirmUsernameCommand.IsRunning && IsOwnRegisteredProfile
            && _profile.RegisteredGeneration is long session && DraftCountry is { } country)
        {
            EditError = string.Empty;
            int? avatar = DraftAvatar?.Id;
            if (_record?.AvatarId is null && avatar == (int)AvatarCatalog.GetAvatar(null))
            {
                avatar = null;
            }

            await StoreProfileAsync(session, null, (country.Code, avatar));
        }
    }

    private async Task StoreProfileAsync(long session, string? username, (string? Country, int? Avatar)? preferences)
    {
        int generation = _generation;
        ClientResult<ProfileUpdate> result = await _profile.UpdateAsync(session, (username, preferences));
        if (_profile.IsCurrent(session))
        {
            if (result.IsSuccess && result.Value is { } profile)
            {
                _profile.UpdateProfile(session, profile.Username, profile.AvatarId);
                if (generation == _generation && _record is { } record)
                {
                    record.CountryCode = profile.CountryCode;
                    record.AvatarId = profile.AvatarId;
                    OnPropertyChanged(nameof(Username));
                    NotifyRecordChanged();
                    FinishEdit(username is not null);
                }
            }
            else if (_ui.Services.Errors.IsUnauthorized(result))
            {
                _ui.Services.SessionGuard.Invalidate(session);
            }
            else if (generation == _generation)
            {
                string error = _ui.Services.Errors.FromResult(result, "Profile.SaveFailed");
                if (username is null)
                {
                    EditError = error;
                }
                else
                {
                    RenameError = error;
                }
            }
        }
    }

    private void FinishEdit(bool renamed)
    {
        if (renamed)
        {
            ClearRename();
        }
        else
        {
            CancelEdit();
        }
    }

    private async Task LoadRecordAsync(long session, int generation)
    {
        ClientResult<PlayerMatchRecord> result = await _profile.ReadOwnAsync(session);
        if (generation == _generation && _ui.Services.SessionGuard.IsCurrent(session))
        {
            if (_ui.Services.Errors.IsUnauthorized(result))
            {
                _ui.Services.SessionGuard.Invalidate(session);
            }
            else if (result.IsSuccess && result.Value is { } record)
            {
                _record = record;
                RecordStatus = string.Empty;
                NotifyRecordChanged();
            }
            else
            {
                RecordStatus = _ui.Services.Errors.FromResult(result, "Profile.LoadFailed");
            }
        }
    }

    private async Task LoadPublicRecordAsync(long session, Guid playerId, int generation)
    {
        ClientResult<PublicPlayerProfile> result = await _profile.ReadPublicAsync(session, playerId);
        if (generation == _generation && _ui.Services.SessionGuard.IsCurrent(session))
        {
            if (_ui.Services.Errors.IsUnauthorized(result))
            {
                _ui.Services.SessionGuard.Invalidate(session);
            }
            else if (result.IsSuccess && result.Value is { } profile)
            {
                _publicUsername = profile.Username;
                _record = profile.Record;
                RecordStatus = string.Empty;
                OnPropertyChanged(nameof(Username));
                NotifyRecordChanged();
            }
            else
            {
                RecordStatus = _ui.Services.Errors.FromResult(result, "Profile.LoadFailed");
            }
        }
    }

    private void NotifyRecordChanged()
    {
        OnPropertyChanged(nameof(IsRecordAvailable));
        OnPropertyChanged(nameof(Avatar));
        OnPropertyChanged(nameof(MatchesPlayed));
        OnPropertyChanged(nameof(MatchesWon));
        OnPropertyChanged(nameof(WinRate));
        OnPropertyChanged(nameof(CreatedYear));
        OnPropertyChanged(nameof(Country));
    }
}
