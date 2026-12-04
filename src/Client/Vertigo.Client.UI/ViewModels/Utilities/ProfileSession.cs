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

}
