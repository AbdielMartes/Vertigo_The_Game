using System.Runtime.CompilerServices;
using System.ServiceModel;
using System.ServiceModel.Channels;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Client.Networking.Proxies;

public sealed class LobbyClient : ILobbyClient
{
    private readonly IClientTransportSource _transport;

    private LobbyCallbackHandler? _callbackHandler;
    private DuplexChannelFactory<ILobbyService>? _channelFactory;
    private readonly object _syncRoot = new();
    private readonly object _eventLock = new();
    private readonly Queue<PendingLobbyEvent> _pendingEvents = new();
    private readonly Queue<PendingLobbyEvent> _readyEvents = new();
    private bool _deliveringEvents;
    private EventHandler<LobbyMember>? _playerJoined;
    private EventHandler<Guid>? _playerLeft;
    private EventHandler<LobbyChatMessage>? _messageReceived;
    private EventHandler<LobbyPreparation>? _preparationChanged;
    private EventHandler<MatchBoardChanged>? _matchBoardUpdated;
    private ILobbyService? _channel;
    private bool _isDisposed;

    public DirectoryPage<LobbySummary, PublicLobbiesCursor> GetPublicLobbiesPage(
        DirectoryPageRequest<PublicLobbiesCursor> request, string sessionToken)
    {
        return CallOnIndependentChannel(channel => channel.GetPublicLobbiesPage(request, sessionToken),
            sessionToken ?? string.Empty);
    }

    public LobbyClient(IClientTransportSource transport)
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

    public event EventHandler? StateInvalidated;

    public LobbyAdmission ReconnectMatch(MatchPresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string token = request.SessionToken ?? string.Empty;
        using TransportOperation lease = _transport.Acquire(token);
        DisconnectGeneration(lease.SessionGeneration);
        LobbyAdmission result = CallOnPersistentChannel(channel => channel.ReconnectMatch(request), token);
        ClientDiagnostics.Log.ChannelChanged(nameof(ILobbyService), "Reconnected");
        return result;
    }

    public MatchActionReceipt ConfirmMatchPresence(MatchPresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.ConfirmMatchPresence(request),
            request.SessionToken ?? string.Empty));
    }

    public string CreateLobby(bool isPublic, int maxPlayers, string sessionToken)
    {
        return CallOnPersistentChannel(Create, sessionToken ?? string.Empty);

        string Create(ILobbyService channel)
        {
            ClearPendingEventsForToken(sessionToken);
            using OperationContextScope operation = new((IClientChannel)channel);
            MessageHeader header = MessageHeader.CreateHeader(
                SessionHeader.Name, SessionHeader.Namespace, sessionToken);
            OperationContext.Current.OutgoingMessageHeaders.Add(header);
            return channel.CreateLobby(isPublic, maxPlayers, null);
        }
    }

    public LobbyAdmission JoinLobby(string lobbyCode, string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        return CallOnPersistentChannel(Join, sessionToken);

        LobbyAdmission Join(ILobbyService channel)
        {
            ClearPendingEventsForToken(sessionToken);
            return channel.JoinLobby(lobbyCode, sessionToken);
        }
    }

    public bool LeaveLobby(string lobbyCode, string sessionToken)
    {
        return CallOnPersistentChannel(channel => channel.LeaveLobby(lobbyCode, sessionToken),
            sessionToken ?? string.Empty);
    }

    public bool LeaveMatch(MatchLeaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return CallOnIndependentChannel(channel => channel.LeaveMatch(request), request.SessionToken ?? string.Empty);
    }

    public List<LobbySummary> GetPublicLobbies()
    {
        return CallOnPersistentChannel(channel => channel.GetPublicLobbies(), null);
    }

    public LobbyPreparation GetPreparation(string lobbyCode, string sessionToken)
    {
        return CallOnPersistentChannel(channel => channel.GetPreparation(lobbyCode, sessionToken),
            sessionToken ?? string.Empty);
    }

    public MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return CallOnIndependentChannel(channel => channel.GetMatchUpdate(request),
            request.SessionToken ?? string.Empty);
    }

    public MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken)
    {
        MatchPrivateHand hand = CallOnIndependentChannel(
            channel => channel.GetMatchPrivateHand(lobbyCode, sessionToken), sessionToken ?? string.Empty);
        if (!MatchUpdateRules.IsValidHand(hand))
        {
            throw new InvalidDataException("The server returned an invalid private hand.");
        }

        return hand;
    }

    public MatchActionReceipt PlaceMatchCard(MatchPlaceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.PlaceMatchCard(request),
            request.SessionToken ?? string.Empty));
    }

    public MatchActionReceipt DismantleMatchTower(MatchDismantleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.DismantleMatchTower(request),
            request.SessionToken ?? string.Empty));
    }

    public MatchActionReceipt UseMatchMasterPlan(MatchMasterPlanRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.UseMatchMasterPlan(request),
            request.SessionToken ?? string.Empty));
    }

    public MatchActionReceipt VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.VoteToExpelMatchPlayer(request),
            request.SessionToken ?? string.Empty));
    }

    public LobbyPreparation? GetCurrentLobby(string sessionToken)
    {
        return CallOnIndependentChannel(channel => channel.GetCurrentLobby(sessionToken), sessionToken ?? string.Empty);
    }

    private static MatchActionReceipt ValidateReceipt(MatchActionReceipt? receipt)
    {
        if (receipt is not { Revision: > 0 } || receipt.MatchId == Guid.Empty)
        {
            throw new InvalidDataException("The server returned an invalid match action receipt.");
        }

        return receipt;
    }

    // The normal duplex channel is occupied by callbacks. Reusing it from a
    // callback-driven navigation can trigger WCF's Single-concurrency deadlock guard.
    private TResult CallOnIndependentChannel<TResult>(Func<ILobbyService, TResult> call, string? sessionToken,
        [CallerMemberName] string operation = "")
    {
        using TransportOperation lease = _transport.Acquire(sessionToken);
        IClientNetTcpTransport transport = lease.Transport;
        DuplexChannelFactory<ILobbyService>? factory = null;
        ICommunicationObject? communication = null;
        TResult result;
        try
        {
            EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
            NetTcpBinding binding = transport.CreateBinding();
            InstanceContext context = new(new LobbyCallbackHandler());
            factory = new DuplexChannelFactory<ILobbyService>(context, binding, endpoint);
            transport.ConfigureFactory(factory);
            ILobbyService channel = factory.CreateChannel();
            communication = (ICommunicationObject)channel;
            result = call(channel);
        }
        catch (Exception ex) when (ex is not FaultException)
        {
            ClientDiagnostics.Log.RecordFailure(operation, ex);
            CommunicationCleanup.Abort(communication);
            throw;
        }
        finally
        {
            CommunicationCleanup.CloseChannelAndFactory(communication, factory);
        }

        return result;
    }

    public LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken)
    {
        return CallOnPersistentChannel(channel => channel.SetReady(lobbyCode, isReady, sessionToken),
            sessionToken ?? string.Empty);
    }

    public LobbyPreparation StartMatch(string lobbyCode, string sessionToken)
    {
        return CallOnPersistentChannel(channel => channel.StartMatch(lobbyCode, sessionToken),
            sessionToken ?? string.Empty);
    }

    public void ReplayPendingEvents()
    {
        bool deliver;
        lock (_eventLock)
        {
            while (_pendingEvents.TryDequeue(out PendingLobbyEvent? pending))
            {
                _readyEvents.Enqueue(pending);
            }

            deliver = TryStartDelivery();
        }

        if (deliver)
        {
            DeliverEvents();
        }
    }

    private bool TryStartDelivery()
    {
        bool start = !_deliveringEvents && _readyEvents.Count != 0;
        if (start)
        {
            _deliveringEvents = true;
        }

        return start;
    }

    private void QueueEvent(PendingLobbyEvent notification, bool buffer)
    {
        bool deliver;
        lock (_eventLock)
        {
            if (buffer)
            {
                _pendingEvents.Enqueue(notification);
            }
            else
            {
                _readyEvents.Enqueue(notification);
            }

            deliver = TryStartDelivery();
        }

        if (deliver)
        {
            DeliverEvents();
        }
    }

    private void DeliverEvents()
    {
        try
        {
            while (TakeReadyEvent() is { } notification)
            {
                if (IsCurrentOrigin(notification.Origin))
                {
                    RaiseEvent(notification);
                }
            }
        }
        catch
        {
            lock (_eventLock)
            {
                _deliveringEvents = false;
            }

            throw;
        }
    }

    private PendingLobbyEvent? TakeReadyEvent()
    {
        lock (_eventLock)
        {
            if (!_readyEvents.TryDequeue(out PendingLobbyEvent? item))
            {
                _deliveringEvents = false;
            }

            return item;
        }
    }

    private void RaiseEvent(PendingLobbyEvent notification)
    {
        if (notification.Joined is { } joined)
        {
            _playerJoined?.Invoke(notification.Origin, joined);
        }
        else if (notification.Preparation is { } preparation)
        {
            _preparationChanged?.Invoke(notification.Origin, preparation);
        }
        else if (notification.Chat is { } chat)
        {
            _messageReceived?.Invoke(notification.Origin, chat);
        }
        else if (notification.BoardChange is { } board)
        {
            _matchBoardUpdated?.Invoke(notification.Origin, board);
        }
        else
        {
            _playerLeft?.Invoke(notification.Origin, notification.LeftPlayerId);
        }
    }

    public void Disconnect() => DisconnectGeneration(null);

    public void Disconnect(long generation) => DisconnectGeneration(generation);

    private void DisconnectGeneration(long? generation)
    {
        ILobbyService? oldChannel;
        DuplexChannelFactory<ILobbyService>? oldFactory;
        lock (_syncRoot)
        {
            // A reconnect from an older session cannot detach a newer channel.
            if (generation.HasValue && _callbackHandler?.SessionGeneration != generation)
            {
                return;
            }

            oldChannel = _channel;
            oldFactory = _channelFactory;
            _channel = null;
            _channelFactory = null;
            _callbackHandler = null;
        }
        ClearPendingEvents(generation);
        CommunicationCleanup.CloseChannelAndFactory(oldChannel as ICommunicationObject, oldFactory);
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

    private TResult CallOnPersistentChannel<TResult>(Func<ILobbyService, TResult> call, string? sessionToken,
        [CallerMemberName] string operation = "")
    {
        using TransportOperation lease = _transport.Acquire(sessionToken);
        ILobbyService? channel = null;
        TResult result;
        try
        {
            channel = GetOrCreateChannel(lease);
            result = call(channel);
        }
        catch (Exception ex) when (ex is not FaultException)
        {
            FailureKind failure = ClientDiagnostics.Log.RecordFailure(operation, ex);
            if (channel is not null && failure != FailureKind.Unexpected)
            {
                AbortChannel(channel);
            }

            throw;
        }

        return result;
    }

    private ILobbyService GetOrCreateChannel(TransportOperation lease)
    {
        ICommunicationObject? previousChannel = null;
        DuplexChannelFactory<ILobbyService>? previousFactory = null;
        ILobbyService channel;
        try
        {
            lock (_syncRoot)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                EnsureCurrentSession(lease);
                if (_channel is { } current && !IsUnusable((ICommunicationObject)current)
                    && _callbackHandler?.SessionGeneration == lease.SessionGeneration)
                {
                    channel = current;
                }
                else
                {
                    previousChannel = _channel as ICommunicationObject;
                    previousFactory = _channelFactory;
                    _channel = null;
                    _channelFactory = null;
                    _callbackHandler = null;
                    channel = _channel = OpenChannel(lease);
                }
            }
        }
        finally
        {
            CommunicationCleanup.Abort(previousChannel);
            CommunicationCleanup.Abort(previousFactory);
        }

        return channel;
    }

    private void EnsureCurrentSession(TransportOperation lease)
    {
        if (lease.SessionGeneration is long generation && _transport is ActiveServerConnection active
            && !active.IsCurrent(generation))
        {
            throw new ClientTransportConfigurationException("The session changed before opening the channel.");
        }
    }

    private ILobbyService OpenChannel(TransportOperation lease)
    {
        IClientNetTcpTransport transport = lease.Transport;
        LobbyCallbackHandler handler = new(lease.SessionGeneration);
        handler.PlayerJoined += OnPlayerJoined;
        handler.PlayerLeft += OnPlayerLeft;
        handler.PreparationChanged += OnPreparationChanged;
        handler.MessageReceived += OnChatReceived;
        handler.MatchBoardUpdated += OnMatchBoardUpdated;
        handler.StateInvalidated += HandleCallbackStateInvalidated;
        NetTcpBinding binding = transport.CreateBinding();
        EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
        InstanceContext context = new(handler);
        DuplexChannelFactory<ILobbyService> factory = new(context, binding, endpoint);
        ILobbyService? channel = null;
        try
        {
            transport.ConfigureFactory(factory);
            channel = factory.CreateChannel();
        }
        finally
        {
            if (channel is null)
            {
                CommunicationCleanup.Abort(factory);
            }
        }

        _callbackHandler = handler;
        _channelFactory = factory;
        ICommunicationObject communication = (ICommunicationObject)channel;
        _channel = channel;
        int ended = 0;
        communication.Faulted += HandleChannelEnded;
        communication.Closed += HandleChannelEnded;

        void HandleChannelEnded(object? sender, EventArgs eventArgs)
        {
            if (Interlocked.Exchange(ref ended, 1) == 0)
            {
                OnConnectionLost(channel, handler);
            }
        }

        return channel;
    }

    private void HandleCallbackStateInvalidated(object? sender, EventArgs eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            StateInvalidated?.Invoke(origin, EventArgs.Empty);
        }
    }

    private void OnConnectionLost(ILobbyService channel, LobbyCallbackHandler origin)
    {
        if (ReferenceEquals(Volatile.Read(ref _channel), channel) && IsCurrentOrigin(origin))
        {
            ClientDiagnostics.Log.ChannelChanged(nameof(ILobbyService), "ConnectionLost");
            ConnectionLost?.Invoke(origin, EventArgs.Empty);
        }
    }

    private bool IsCurrentOrigin(LobbyCallbackHandler origin)
    {
        return ReferenceEquals(Volatile.Read(ref _callbackHandler), origin)
            && (origin.SessionGeneration is null || _transport is ActiveServerConnection active
                && active.IsCurrent(origin.SessionGeneration));
    }

    private void AbortChannel(ILobbyService channel)
    {
        DuplexChannelFactory<ILobbyService>? oldFactory = null;
        try
        {
            CommunicationCleanup.Abort((ICommunicationObject)channel);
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

            CommunicationCleanup.Abort(oldFactory);
        }
    }

    private static bool IsUnusable(ICommunicationObject communicationObject)
    {
        bool isUnusable = communicationObject.State is CommunicationState.Faulted
            or CommunicationState.Closing
            or CommunicationState.Closed;

        return isUnusable;
    }

    private void ClearPendingEventsForToken(string? token)
    {
        if (_transport is not ActiveServerConnection active)
        {
            ClearPendingEvents();
        }
        else if (token is not null && active.FindGeneration(token) is long generation)
        {
            ClearPendingEvents(generation);
        }
    }

    private void ClearPendingEvents(long? generation = null)
    {
        lock (_eventLock)
        {
            if (generation is null)
            {
                _pendingEvents.Clear();
            }
            else
            {
                PreserveOtherEvents(generation.Value);
            }
        }
    }

    private void PreserveOtherEvents(long generation)
    {
        int count = _pendingEvents.Count;
        for (int index = 0; index < count; index++)
        {
            PendingLobbyEvent item = _pendingEvents.Dequeue();
            if (item.Origin.SessionGeneration != generation)
            {
                _pendingEvents.Enqueue(item);
            }
        }
    }

    private void OnPlayerJoined(object? sender, LobbyMember player)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Joined = player }, _playerJoined is null);
        }
    }

    private void OnPlayerLeft(object? sender, Guid playerId)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, LeftPlayerId = playerId }, _playerLeft is null);
        }
    }

    private void OnPreparationChanged(object? sender, LobbyPreparation preparation)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Preparation = preparation },
                _preparationChanged is null);
        }
    }

    private void OnMatchBoardUpdated(object? sender, MatchBoardChanged change)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin) && _matchBoardUpdated is not null)
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, BoardChange = change }, buffer: false);
        }
    }

    private void OnChatReceived(object? sender, LobbyChatMessage message)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Chat = message }, _messageReceived is null);
        }
    }
}
