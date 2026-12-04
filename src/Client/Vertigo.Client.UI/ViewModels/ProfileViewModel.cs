using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels;

public sealed class ProfileViewModel : ObservableObject, INavigationAware
{
    private readonly PlayerSession _session;
    private readonly UiNavigationContext _ui;
    private readonly IStatisticsClient _statistics;
    private readonly IAccountClient _account;
    private readonly ProfileNavigation _profileNavigation;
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

    public ProfileViewModel(PlayerSession session, UiNavigationContext ui, IStatisticsClient statistics,
        IAccountClient account, ProfileNavigation profileNavigation)
    {
        _session = session;
        _ui = ui;
        _statistics = statistics;
        _account = account;
        _profileNavigation = profileNavigation;
        BackCommand = new RelayCommand(() => _ui.Navigation.NavigateTo(_target?.Source ?? NavigationPage.Home));
        EditCommand = new RelayCommand(BeginEdit);
        CancelEditCommand = new RelayCommand(CancelEdit);
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync);
        BeginRenameCommand = new RelayCommand(BeginRename);
        CancelRenameCommand = new RelayCommand(CancelRename);
        ReviewUsernameCommand = new RelayCommand(ReviewUsername);
        ConfirmUsernameCommand = new AsyncRelayCommand(ConfirmUsernameAsync);
        SaveProfileCommand.PropertyChanged += OnSaveStateChanged;
        ConfirmUsernameCommand.PropertyChanged += OnSaveStateChanged;
    }

    public IRelayCommand BackCommand { get; }
    public IRelayCommand EditCommand { get; }
    public IRelayCommand CancelEditCommand { get; }
    public IAsyncRelayCommand SaveProfileCommand { get; }
    public IRelayCommand BeginRenameCommand { get; }
    public IRelayCommand CancelRenameCommand { get; }
    public IRelayCommand ReviewUsernameCommand { get; }
    public IAsyncRelayCommand ConfirmUsernameCommand { get; }
    public bool IsSaving => SaveProfileCommand.IsRunning || ConfirmUsernameCommand.IsRunning;

    public IReadOnlyList<ProfileCountryOption> CountryChoices { get; private set; } = [];
    public IReadOnlyList<ProfileAvatarOption> AvatarChoices { get; private set; } = [];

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

    public bool ShowStatistics => _target.HasValue || IsOwnRegisteredProfile;
    private bool IsOwnRegisteredProfile => _session.RegisteredGeneration is not null
        && (!_target.HasValue || _target.Value.PlayerId == _session.PlayerId);
    public bool CanShowEdit => IsOwnRegisteredProfile && !IsEditing;
    public bool IsRecordAvailable => _record is not null;
    public string Username => _target.HasValue && !IsOwnRegisteredProfile ? _publicUsername : _session.Username;
    public string AccountType => _ui.Services.Text.Get(ShowStatistics ? "Home.RegisteredAccount" : "Home.GuestAccount");
    public IImage? Avatar
    {
        get
        {
            int? avatarId = _record is null && !_target.HasValue ? _session.AvatarId : _record?.AvatarId;
            return AvatarCatalog.Resolve(avatarId);
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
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
        get => _draftUsername;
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
        get => _draftCountry;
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
        get => _draftAvatar;
        set => SetProperty(ref _draftAvatar, value);
    }

    public bool IsRenaming
    {
        get => _isRenaming;
        private set => SetProperty(ref _isRenaming, value);
    }

    public bool IsConfirmingUsername
    {
        get => _isConfirmingUsername;
        private set => SetProperty(ref _isConfirmingUsername, value);
    }

    public string RenameError
    {
        get => _renameError;
        private set => SetProperty(ref _renameError, value);
    }

    public string EditError
    {
        get => _editError;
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
        get => _recordStatus;
        private set => SetProperty(ref _recordStatus, value);
    }

    public void OnNavigatedTo()
    {
        _target = _profileNavigation.Take();
        _publicUsername = string.Empty;
        _record = null;
        RecordStatus = ShowStatistics ? _ui.Services.Text.Get("Profile.Loading") : string.Empty;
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
        OnPropertyChanged(nameof(ShowStatistics));
        OnPropertyChanged(nameof(CanShowEdit));
        NotifyRecordChanged();
        int generation = ++_generation;
        if (_session.Generation is { } session && ShowStatistics)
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

    private void OnSaveStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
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
            && IsOwnRegisteredProfile && ValidateNewUsername() && _session.RegisteredGeneration is long session)
        {
            string username = DraftUsername.Trim();
            IsConfirmingUsername = false;
            await StoreProfileAsync(session, username, null);
        }
    }

    private async Task SaveProfileAsync()
    {
        if (IsEditing && !IsRenaming && !ConfirmUsernameCommand.IsRunning && IsOwnRegisteredProfile
            && _session.RegisteredGeneration is long session && DraftCountry is { } country)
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
        Guid playerId = _session.GetPlayerId(session);
        var result = await _session.RunAsync(session, token => UpdateProfile(playerId, token, (username, preferences)));
        if (_session.IsCurrent(session))
        {
            if (result.IsSuccess && result.Value is { } profile)
            {
                _session.UpdateProfile(session, profile.Username, profile.AvatarId);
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

    private ClientResult<ProfileUpdate> UpdateProfile(Guid playerId, string token,
        (string? Username, (string? Country, int? Avatar)? Preferences) change)
    {
        ClientResult<PublicPlayerProfile> read = _statistics.GetPlayerProfile(playerId, token);
        ClientResult<ProfileUpdate> result = CopyFailure<PublicPlayerProfile>(read);
        if (read.IsSuccess && read.Value is { Record: { } stored } current)
        {
            ProfileUpdate update = new()
            {
                Username = change.Username ?? current.Username,
                CountryCode = change.Preferences is { } preferences ? preferences.Country : stored.CountryCode,
                AvatarId = change.Preferences is { } appearance ? appearance.Avatar : stored.AvatarId
            };
            ClientResult<bool> write = _account.UpdateProfile(update, token);
            result = write.IsSuccess && write.Value
                ? ClientResult<ProfileUpdate>.Success(update) : CopyFailure(write);
        }

        return result;
    }

    private static ClientResult<ProfileUpdate> CopyFailure<T>(ClientResult<T> result)
    {
        return result.Failure == FailureKind.Business
            ? ClientResult<ProfileUpdate>.BusinessFailure(result.ErrorCode, result.MessageKey)
            : ClientResult<ProfileUpdate>.TechnicalFailure(
                result.Failure == FailureKind.None ? FailureKind.Unexpected : result.Failure);
    }

    private async Task LoadRecordAsync(long session, int generation)
    {
        ClientResult<PlayerMatchRecord> result = await _session.RunAsync(session,
            token => _statistics.GetMyRecord(token));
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
                RecordStatus = _ui.Services.Errors.FromResult(result, "Error.Unknown");
            }
        }
    }

    private async Task LoadPublicRecordAsync(long session, Guid playerId, int generation)
    {
        ClientResult<PublicPlayerProfile> result = await _session.RunAsync(session,
            token => _statistics.GetPlayerProfile(playerId, token));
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
                RecordStatus = _ui.Services.Errors.FromResult(result, "Error.Unknown");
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
