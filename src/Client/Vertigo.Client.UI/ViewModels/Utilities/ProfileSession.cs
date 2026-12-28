using System;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Utilities;

public sealed class ProfileSession
{
    private readonly PlayerSession _session;
    private readonly IStatisticsClient _statistics;
    private readonly IAccountClient _account;

    internal long? Generation => _session.Generation;
    internal long? RegisteredGeneration => _session.RegisteredGeneration;
    internal Guid? PlayerId => _session.PlayerId;
    internal string Username => _session.Username;
    internal int? AvatarId => _session.AvatarId;

    public ProfileSession(PlayerSession session, IStatisticsClient statistics, IAccountClient account)
    {
        _session = session;
        _statistics = statistics;
        _account = account;
    }

    internal bool IsCurrent(long generation)
    {
        return _session.IsCurrent(generation);
    }

    internal void UpdateProfile(long generation, string username, int? avatarId)
    {
        _session.UpdateProfile(generation, username, avatarId);
    }

    internal Task<ClientResult<PlayerMatchRecord>> ReadOwnAsync(long generation)
    {
        return _session.RunAsync(generation, _statistics.GetMyRecord);
    }

    internal Task<ClientResult<PublicPlayerProfile>> ReadPublicAsync(long generation, Guid playerId)
    {
        return _session.RunAsync(generation, token => _statistics.GetPlayerProfile(playerId, token));
    }

    internal Task<ClientResult<ProfileUpdate>> UpdateAsync(long generation,
        (string? Username, (string? Country, int? Avatar)? Preferences) change)
    {
        Guid playerId = _session.GetPlayerId(generation);
        return _session.RunAsync(generation, token => UpdateProfile(playerId, token, change));
    }

    private ClientResult<ProfileUpdate> UpdateProfile(Guid playerId, string token,
        (string? Username, (string? Country, int? Avatar)? Preferences) change)
    {
        ClientResult<PublicPlayerProfile> ReadProfile() => _statistics.GetPlayerProfile(playerId, token);

        ClientResult<PublicPlayerProfile> read = ReadProfile();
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
            result = ResolveWrite((change.Username is not null, update), write, ReadProfile);
        }

        return result;
    }

    private static ClientResult<ProfileUpdate> ResolveWrite((bool IsRename, ProfileUpdate Update) request,
        ClientResult<bool> result, Func<ClientResult<PublicPlayerProfile>> readProfile)
    {
        ProfileUpdate? confirmed = null;
        if (result.IsSuccess && result.Value)
        {
            confirmed = request.Update;
        }
        else if (result.HasUnconfirmedOutcome)
        {
            ClientResult<PublicPlayerProfile> read = readProfile();
            if (read.IsSuccess && read.Value is { Record: { } record } current && MatchesChange(current, request))
            {
                confirmed = new ProfileUpdate
                {
                    Username = current.Username, AvatarId = record.AvatarId, CountryCode = record.CountryCode
                };
            }
        }

        return confirmed is null ? CopyFailure(result) : ClientResult<ProfileUpdate>.Success(confirmed);
    }

    private static bool MatchesChange(PublicPlayerProfile current, (bool IsRename, ProfileUpdate Update) request)
    {
        return request.IsRename
            ? string.Equals(current.Username, request.Update.Username, StringComparison.Ordinal)
            : current.Record.CountryCode == request.Update.CountryCode
                && current.Record.AvatarId == request.Update.AvatarId;
    }

    private static ClientResult<ProfileUpdate> CopyFailure<T>(ClientResult<T> result)
    {
        return result.Failure == FailureKind.Business
            ? ClientResult<ProfileUpdate>.BusinessFailure(result.ErrorCode, result.MessageKey)
            : ClientResult<ProfileUpdate>.TechnicalFailure(
                result.Failure == FailureKind.None ? FailureKind.Unexpected : result.Failure,
                result.IsRequestSuppressed);
    }

}
