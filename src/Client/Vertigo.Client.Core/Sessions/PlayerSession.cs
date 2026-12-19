using Vertigo.Contracts.Models;

namespace Vertigo.Client.Core.Sessions;

public sealed class PlayerSession
{
    private readonly TimeProvider _timeProvider;

    private readonly Lock _gate = new();

    [ThreadStatic]
    private static (PlayerSession Owner, long Generation)? _request;
    private Guid _playerId;
    private string _username = string.Empty;
    private int? _avatarId;
    private string? _token;
    private DateTime _expiresAt;
    private bool _isGuest;
    private long _generation;
    private long? _endedGeneration;
    private bool _retiring;
    private bool _absenceHandled;

    public bool IsAuthenticated => Generation.HasValue;

    public long? Generation => ReadActive(static state => (long?)state._generation);

    public Guid? PlayerId => ReadActive(static state => (Guid?)state._playerId);

    public string Username => ReadActive(static state => state._username) ?? string.Empty;

    public int? AvatarId => ReadActive(static state => state._avatarId);

    public bool IsGuest => ReadActive(static state => state._isGuest);

    public long? RegisteredGeneration => ReadActive(static state => state._isGuest ? null : (long?)state._generation);

    public long Version
    {
        get
        {
            lock (_gate)
            {
                ExpireIfNeeded();
                return _generation;
            }
        }
    }

    public bool IsRetiring
    {
        get
        {
            lock (_gate)
            {
                return _retiring;
            }
        }
    }

    public PlayerSession(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public bool IsCurrent(long generation)
    {
        return Generation == generation;
    }

    public bool HasEnded(long generation)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            return _endedGeneration == generation;
        }
    }

    public string GetToken(long? generation)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            return _generation == generation ? _token ?? string.Empty : string.Empty;
        }
    }

    public long? FindGeneration(string token)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            bool matchesRequest = _request is not { } request || !ReferenceEquals(request.Owner, this)
                || request.Generation == _generation;
            return matchesRequest && _token is not null && string.Equals(_token, token, StringComparison.Ordinal)
                ? _generation : null;
        }
    }

    public T RunWithToken<T>(long? generation, Func<string, T> operation)
    {
        string token = GetToken(generation);
        if (generation is not long expected || token.Length == 0)
        {
            throw new OperationCanceledException("The session changed before the request was sent.");
        }

        (PlayerSession Owner, long Generation)? previous = _request;
        _request = (this, expected);
        try
        {
            return operation(token);
        }
        finally
        {
            _request = previous;
        }
    }

    public Guid GetPlayerId(long? generation)
    {
        lock (_gate)
        {
            return IsActiveGeneration(generation) ? _playerId : Guid.Empty;
        }
    }

    public string GetUsername(long? generation)
    {
        lock (_gate)
        {
            return IsActiveGeneration(generation) ? _username : string.Empty;
        }
    }

    public LobbyMember? GetLobbyMember(long generation)
    {
        lock (_gate)
        {
            return IsActiveGeneration(generation)
                ? new LobbyMember
                {
                    PlayerId = _playerId, Username = _username, AvatarId = _avatarId, IsGuest = _isGuest
                }
                : null;
        }
    }

    public void SetSession(UserSession session)
    {
        if (!TrySetSession(session))
        {
            throw new InvalidOperationException("The previous session is still closing.");
        }
    }

    public bool TrySetSession(UserSession session, long? expectedVersion = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool installed = false;
        lock (_gate)
        {
            ExpireIfNeeded();
            if (!_retiring && (!expectedVersion.HasValue || expectedVersion == _generation))
            {
                if (session.PlayerId == Guid.Empty || string.IsNullOrWhiteSpace(session.Username)
                    || string.IsNullOrWhiteSpace(session.Token) || IsExpired(session.ExpiresAt))
                {
                    throw new ArgumentException("Session data is incomplete or expired.", nameof(session));
                }

                _playerId = session.PlayerId;
                _username = session.Username;
                _avatarId = session.AvatarId;
                _token = session.Token;
                _expiresAt = session.ExpiresAt;
                _isGuest = session.IsGuest;
                _generation++;
                _endedGeneration = null;
                installed = true;
            }
        }

        return installed;
    }

    public bool UpdateProfile(long generation, string username, int? avatarId)
    {
        bool updated = false;
        lock (_gate)
        {
            ExpireIfNeeded();
            if (_token is not null && _generation == generation)
            {
                _username = username;
                _avatarId = avatarId;
                updated = true;
            }
        }

        return updated;
    }

    public void Clear(long generation)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            if (_token is not null && _generation == generation)
            {
                ClearState();
            }
        }
    }

    public IDisposable? TryBeginRetirement(long? generation)
    {
        return TryBeginRetirement(generation, out _);
    }

    public IDisposable? TryBeginRetirement(long? generation, out bool wasGuest)
    {
        wasGuest = false;
        IDisposable? retirement = null;
        lock (_gate)
        {
            ExpireIfNeeded();
            if (!_retiring && CanRetire(generation))
            {
                if (_token is not null)
                {
                    wasGuest = _isGuest;
                    ClearState();
                }

                _endedGeneration = null;
                _absenceHandled = true;
                _retiring = true;
                retirement = new Retirement(this);
            }
        }

        return retirement;
    }

    private bool IsActiveGeneration(long? generation)
    {
        ExpireIfNeeded();
        return _token is not null && generation == _generation;
    }

    private bool CanRetire(long? generation)
    {
        bool canRetire;
        if (_token is not null)
        {
            canRetire = generation == _generation;
        }
        else if (generation.HasValue)
        {
            canRetire = generation == _endedGeneration;
        }
        else
        {
            canRetire = !_absenceHandled || _endedGeneration.HasValue;
        }

        return canRetire;
    }

    private T? ReadActive<T>(Func<PlayerSession, T> read)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            return _token is null ? default : read(this);
        }
    }

    private bool IsExpired(DateTime expiresAt)
    {
        return expiresAt <= _timeProvider.GetUtcNow().UtcDateTime;
    }

    private void ExpireIfNeeded()
    {
        if (_token is not null && IsExpired(_expiresAt))
        {
            ClearState();
        }
    }

    private void ClearState()
    {
        _endedGeneration = _generation++;
        _playerId = Guid.Empty;
        _username = string.Empty;
        _avatarId = null;
        _token = null;
        _expiresAt = default;
        _isGuest = false;
    }

    private void EndRetirement()
    {
        lock (_gate)
        {
            _retiring = false;
        }
    }

    private sealed class Retirement(PlayerSession owner) : IDisposable
    {
        private PlayerSession? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.EndRetirement();
        }
    }
}
