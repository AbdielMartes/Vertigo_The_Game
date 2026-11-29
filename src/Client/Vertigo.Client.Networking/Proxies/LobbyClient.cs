using System.ServiceModel.Channels;
using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class LobbyClient : ILobbyClient
{
    private readonly IClientNetTcpTransport _transport;

    private LobbyCallbackHandler? _callbackHandler;
    private DuplexChannelFactory<ILobbyService>? _channelFactory;
    private readonly object _syncRoot = new();
    private readonly object _eventLock = new();
    private readonly Queue<PendingLobbyEvent> _pendingEvents = new();
    private EventHandler<LobbyMember>? _playerJoined;
    private EventHandler<Guid>? _playerLeft;
    private EventHandler<LobbyChatMessage>? _messageReceived;
    private EventHandler<LobbyPreparation>? _preparationChanged;
    private EventHandler<MatchBoardChanged>? _matchBoardUpdated;
    private ILobbyService? _channel;
    private bool _isDisposed;

    public LobbyClient(IClientNetTcpTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public event EventHandler<LobbyMember>? PlayerJoined
    {
        add
        {
            lock (_eventLock)
            {
                _playerJoined += value;
            }
        }
        remove
        {
            lock (_eventLock)
            {
                _playerJoined -= value;
            }
        }
    }

    public event EventHandler<Guid>? PlayerLeft
    {
        add
        {
            lock (_eventLock)
            {
                _playerLeft += value;
            }
        }
        remove
        {
            lock (_eventLock)
            {
                _playerLeft -= value;
            }
        }
    }
    
    public event EventHandler<LobbyChatMessage>? MessageReceived
    {
        add
        {
            lock (_eventLock)
            {
                _messageReceived += value;
            }
        }
        remove
        {
            lock (_eventLock)
            {
                _messageReceived -= value;
            }
        }
    }

    public event EventHandler<LobbyPreparation>? PreparationChanged
    {
        add
        {
            lock (_eventLock)
            {
                _preparationChanged += value;
            }
        }
        remove
        {
            lock (_eventLock)
            {
                _preparationChanged -= value;
            }
        }
    }

    public event EventHandler<MatchBoardChanged>? MatchBoardUpdated
    {
        add
        {
            lock (_eventLock)
            {
                _matchBoardUpdated += value;
            }
        }
        remove
        {
            lock (_eventLock)
            {
                _matchBoardUpdated -= value;
            }
        }
    }

    public event EventHandler? ConnectionLost;

    public LobbyAdmission ReconnectMatch(MatchPresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Disconnect();
        ILobbyService channel = GetOrCreateChannel();
        LobbyAdmission result;
        try
        {
            result = channel.ReconnectMatch(request);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public MatchBoardSnapshot ConfirmMatchPresence(MatchPresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.ConfirmMatchPresence(request));
    }

    public string CreateLobby(bool isPublic, int maxPlayers, string sessionToken)
    {
        ClearPendingEvents();
        ILobbyService channel = GetOrCreateChannel();
        string result;
        try
        {
            using OperationContextScope operation = new((IClientChannel)channel);
            MessageHeader header = MessageHeader.CreateHeader(
                SessionHeader.Name, SessionHeader.Namespace, sessionToken);
            OperationContext.Current.OutgoingMessageHeaders.Add(header);
            result = channel.CreateLobby(isPublic, maxPlayers, null);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public LobbyAdmission JoinLobby(string lobbyCode, string sessionToken)
    {
        ClearPendingEvents();
        ILobbyService channel = GetOrCreateChannel();
        LobbyAdmission result;
        try
        {
            result = channel.JoinLobby(lobbyCode, sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public bool LeaveLobby(string lobbyCode, string sessionToken)
    {
        ILobbyService channel = GetOrCreateChannel();
        bool result;
        try
        {
            result = channel.LeaveLobby(lobbyCode, sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public bool LeaveMatch(MatchLeaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.LeaveMatch(request));
    }

    public List<LobbySummary> GetPublicLobbies()
    {
        ILobbyService channel = GetOrCreateChannel();
        List<LobbySummary> lobbies;

        try
        {
            lobbies = channel.GetPublicLobbies();
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return lobbies;
    }

    public LobbyPreparation GetPreparation(string lobbyCode, string sessionToken)
    {
        ILobbyService channel = GetOrCreateChannel();
        LobbyPreparation result;
        try
        {
            result = channel.GetPreparation(lobbyCode, sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.GetMatchUpdate(request));
    }

    public MatchBoardSnapshot GetMatchBoard(string lobbyCode, string sessionToken)
    {
        return ReadOnIndependentChannel(channel => channel.GetMatchBoard(lobbyCode, sessionToken));
    }

    public MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken)
    {
        return ReadOnIndependentChannel(channel => channel.GetMatchPrivateHand(lobbyCode, sessionToken));
    }

    public MatchBoardSnapshot PlaceMatchCard(MatchPlaceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.PlaceMatchCard(request));
    }

    public MatchBoardSnapshot DismantleMatchTower(MatchDismantleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.DismantleMatchTower(request));
    }

    public MatchBoardSnapshot UseMatchMasterPlan(MatchMasterPlanRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.UseMatchMasterPlan(request));
    }

    public MatchBoardSnapshot VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadOnIndependentChannel(channel => channel.VoteToExpelMatchPlayer(request));
    }

    public LobbyPreparation? GetCurrentLobby(string sessionToken)
    {
        return ReadOnIndependentChannel(channel => channel.GetCurrentLobby(sessionToken));
    }

    // The normal duplex channel is occupied by callbacks. Reusing it from a
    // callback-driven navigation can trigger WCF's Single-concurrency deadlock guard.
    private TResult ReadOnIndependentChannel<TResult>(Func<ILobbyService, TResult> read)
    {
        EndpointAddress endpoint = _transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
        NetTcpBinding binding = _transport.CreateBinding();
        InstanceContext context = new(new LobbyCallbackHandler());
        DuplexChannelFactory<ILobbyService> factory = new(context, binding, endpoint);
        ICommunicationObject? communication = null;
        TResult result;
        try
        {
            _transport.ConfigureCredentials(factory.Credentials);
            ILobbyService channel = factory.CreateChannel();
            communication = (ICommunicationObject)channel;
            result = read(channel);
        }
        finally
        {
            CommunicationCleanup.CloseChannelAndFactory(communication, factory);
        }

        return result;
    }

    public LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken)
    {
        ILobbyService channel = GetOrCreateChannel();
        LobbyPreparation result;
        try
        {
            result = channel.SetReady(lobbyCode, isReady, sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public LobbyPreparation StartMatch(string lobbyCode, string sessionToken)
    {
        ILobbyService channel = GetOrCreateChannel();
        LobbyPreparation result;
        try
        {
            result = channel.StartMatch(lobbyCode, sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public void ReplayPendingEvents()
    {
        lock (_eventLock)
        {
            while (_pendingEvents.Count > 0)
            {
                PendingLobbyEvent pending = _pendingEvents.Dequeue();

                if (pending.Joined is not null)
                {
                    _playerJoined?.Invoke(this, pending.Joined);
                }
                else if (pending.Preparation is not null)
                {
                    _preparationChanged?.Invoke(this, pending.Preparation);
                }
                else if (pending.Chat is not null)
                {
                    _messageReceived?.Invoke(this, pending.Chat);
                }
                else
                {
                    _playerLeft?.Invoke(this, pending.LeftPlayerId);
                }
            }
        }
    }

    public void Disconnect()
    {
        ILobbyService? oldChannel;
        DuplexChannelFactory<ILobbyService>? oldFactory;
        lock (_syncRoot)
        {
            oldChannel = _channel;
            oldFactory = _channelFactory;
            _channel = null;
            _channelFactory = null;
            _callbackHandler = null;
        }
        try
        {
            (oldChannel as ICommunicationObject)?.Abort();
        }
        finally
        {
            oldFactory?.Abort();
            ClearPendingEvents();
        }
    }

    public void Dispose()
    {
        bool shouldDisconnect;
        lock (_syncRoot)
        {
            shouldDisconnect = !_isDisposed;
            _isDisposed = true;
        }

        if (shouldDisconnect)
        {
            Disconnect();
        }
    }

    private static bool IsTransportFailure(Exception exception)
    {
        bool isCommunicationFailure = exception is CommunicationException and not FaultException;
        bool isTimeout = exception is TimeoutException;

        return isCommunicationFailure || isTimeout;
    }

    private ILobbyService GetOrCreateChannel()
    {
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            ILobbyService? channel = _channel;
            if (channel is null || IsUnusable((ICommunicationObject)channel))
            {
                channel = OpenChannel();
            }

            return channel;
        }
    }

    private ILobbyService OpenChannel()
    {
        _channelFactory?.Abort();
        _channelFactory = null;
        _callbackHandler = null;
        LobbyCallbackHandler handler = new();
        handler.PlayerJoined += OnPlayerJoined;
        handler.PlayerLeft += OnPlayerLeft;
        handler.PreparationChanged += OnPreparationChanged;
        handler.MessageReceived += OnChatReceived;
        handler.MatchBoardUpdated += OnMatchBoardUpdated;
        NetTcpBinding binding = _transport.CreateBinding();
        EndpointAddress endpoint = _transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
        InstanceContext context = new(handler);
        DuplexChannelFactory<ILobbyService> factory = new(context, binding, endpoint);
        ILobbyService? channel = null;
        try
        {
            _transport.ConfigureCredentials(factory.Credentials);
            channel = factory.CreateChannel();
        }
        finally
        {
            if (channel is null)
            {
                factory.Abort();
            }
        }

        _callbackHandler = handler;
        _channelFactory = factory;
        ICommunicationObject communication = (ICommunicationObject)channel;
        _channel = channel;
        communication.Faulted += HandleChannelEnded;
        communication.Closed += HandleChannelEnded;

        void HandleChannelEnded(object? sender, EventArgs eventArgs)
        {
            OnConnectionLost(channel);
        }

        return channel;
    }

    private void OnConnectionLost(ILobbyService channel)
    {
        if (ReferenceEquals(Volatile.Read(ref _channel), channel))
        {
            ConnectionLost?.Invoke(this, EventArgs.Empty);
        }
    }

    private void AbortChannel(ILobbyService channel)
    {
        DuplexChannelFactory<ILobbyService>? oldFactory = null;
        try
        {
            ((ICommunicationObject)channel).Abort();
        }
        finally
        {
            lock (_syncRoot)
            {
                if (ReferenceEquals(_channel, channel))
                {
                    oldFactory = _channelFactory;
                    _channel = null;
                    _channelFactory = null;
                    _callbackHandler = null;
                }
            }

            oldFactory?.Abort();
        }
    }

    private static bool IsUnusable(ICommunicationObject communicationObject)
    {
        bool isUnusable = communicationObject.State is CommunicationState.Faulted
            or CommunicationState.Closing
            or CommunicationState.Closed;

        return isUnusable;
    }

    private void ClearPendingEvents()
    {
        lock (_eventLock)
        {
            _pendingEvents.Clear();
        }
    }

    // Events are raised inside the lock so replayed and live events keep the server's order;
    // subscribers must only marshal to the UI thread (Dispatcher.Post) and return.
    private void OnPlayerJoined(object? sender, LobbyMember player)
    {
        if (sender is LobbyCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            lock (_eventLock)
            {
                if (_playerJoined is null)
                {
                    _pendingEvents.Enqueue(new PendingLobbyEvent { Joined = player });
                }
                else
                {
                    _playerJoined.Invoke(this, player);
                }
            }
        }
    }

    private void OnPlayerLeft(object? sender, Guid playerId)
    {
        if (sender is LobbyCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            lock (_eventLock)
            {
                if (_playerLeft is null)
                {
                    _pendingEvents.Enqueue(new PendingLobbyEvent { LeftPlayerId = playerId });
                }
                else
                {
                    _playerLeft.Invoke(this, playerId);
                }
            }
        }
    }

    private void OnPreparationChanged(object? sender, LobbyPreparation preparation)
    {
        if (sender is LobbyCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            lock (_eventLock)
            {
                if (_preparationChanged is null)
                {
                    _pendingEvents.Enqueue(new PendingLobbyEvent { Preparation = preparation });
                }
                else
                {
                    _preparationChanged.Invoke(this, preparation);
                }
            }
        }
    }

    private void OnMatchBoardUpdated(object? sender, MatchBoardChanged change)
    {
        if (sender is LobbyCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            lock (_eventLock)
            {
                _matchBoardUpdated?.Invoke(this, change);
            }
        }
    }

    private void OnChatReceived(object? sender, LobbyChatMessage message)
    {
        if (sender is LobbyCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            lock (_eventLock)
            {
                if (_messageReceived is null)
                {
                    _pendingEvents.Enqueue(new PendingLobbyEvent { Chat = message });
                }
                else
                {
                    _messageReceived.Invoke(this, message);
                }
            }
        }
    }
}
