using System.Runtime.CompilerServices;
using System.ServiceModel;
using System.ServiceModel.Channels;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;

using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;

using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Client.Networking.Proxies;

public sealed class LobbyClient : ILobbyClient
{
    private readonly IClientTransportSource _transport;

    private readonly PersistentDuplexChannel<ILobbyService, LobbyCallbackHandler> _channels;
    private readonly object _eventLock = new();
    private readonly Queue<PendingLobbyEvent> _pendingEvents = new();
    private readonly Queue<PendingLobbyEvent> _readyEvents = new();
    private bool _deliveringEvents;
    private EventHandler<LobbyMember>? _playerJoined;
    private EventHandler<Guid>? _playerLeft;
    private EventHandler<LobbyChatMessage>? _messageReceived;
    private EventHandler<LobbyPreparation>? _preparationChanged;
    private EventHandler<MatchBoardChanged>? _matchBoardUpdated;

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

    public LobbyClient(IClientTransportSource transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _channels = new(_transport, (ServiceEndpoints.LobbyServicePath, CreateCallback, OnConnectionLost));
    }

    public DirectoryPage<LobbySummary, PublicLobbiesCursor> GetPublicLobbiesPage(
        DirectoryPageRequest<PublicLobbiesCursor> request, string sessionToken)
    {
        return CallOnIndependentChannel(channel => channel.GetPublicLobbiesPage(request, sessionToken),
            sessionToken ?? string.Empty);
    }

    public LobbyAdmission ReconnectMatch(MatchPresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string token = request.SessionToken ?? string.Empty;
        using TransportOperation lease = _transport.Acquire(token);
        lease.EnsureAvailable();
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
        return JoinRoom(lobbyCode, sessionToken, requiresMembership: false);
    }

    public LobbyAdmission RecoverLobby(string lobbyCode, string sessionToken)
    {
        return JoinRoom(lobbyCode, sessionToken, requiresMembership: true);
    }

    private LobbyAdmission JoinRoom(string lobbyCode, string sessionToken, bool requiresMembership)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        return CallOnPersistentChannel(Join, sessionToken,
            requiresMembership ? nameof(RecoverLobby) : nameof(JoinLobby));

        LobbyAdmission Join(ILobbyService channel)
        {
            ClearPendingEventsForToken(sessionToken);
            using OperationContextScope operation = new((IClientChannel)channel);
            if (requiresMembership)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.RecoverLobby, SessionHeader.Namespace, true));
            }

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

    public MatchActionReceipt RecycleMatchModule(MatchRecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.RecycleMatchModule(request),
            request.SessionToken ?? string.Empty));
    }

    public MatchActionReceipt UseMatchInversion(MatchInversionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ValidateReceipt(CallOnIndependentChannel(channel => channel.UseMatchInversion(request),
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

    public void Disconnect()
    {
        DisconnectGeneration(null);
    }

    public void Disconnect(long generation)
    {
        DisconnectGeneration(generation);
    }

    public void Dispose()
    {
        _channels.Shutdown(() => ClearPendingEvents());
    }

    private static MatchActionReceipt ValidateReceipt(MatchActionReceipt? receipt)
    {
        if (receipt is not { Revision: > 0 } || receipt.MatchId == Guid.Empty)
        {
            throw new InvalidDataException("The server returned an invalid match action receipt.");
        }

        return receipt;
    }

    private TResult CallOnIndependentChannel<TResult>(Func<ILobbyService, TResult> call, string? sessionToken,
        [CallerMemberName] string operation = "")
    {
        using TransportOperation lease = _transport.Acquire(sessionToken);
        lease.EnsureAvailable();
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
        catch (FaultException<ServiceFault> ex) when (ex.Detail.ErrorCode == ServiceErrorCodes.DependencyUnavailable)
        {
            lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: true);
            throw;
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

    private void DisconnectGeneration(long? generation)
    {
        _channels.Disconnect(generation, () => ClearPendingEvents(generation));
    }

    private TResult CallOnPersistentChannel<TResult>(Func<ILobbyService, TResult> call, string? sessionToken,
        [CallerMemberName] string operation = "")
    {
        using TransportOperation lease = _transport.Acquire(sessionToken);
        return _channels.Invoke(lease, call, operation);
    }

    private LobbyCallbackHandler CreateCallback(long? generation)
    {
        LobbyCallbackHandler handler = new(generation);
        handler.PlayerJoined += HandleCallbackPlayerJoined;
        handler.PlayerLeft += HandleCallbackPlayerLeft;
        handler.PreparationChanged += HandleCallbackPreparationChanged;
        handler.MessageReceived += HandleCallbackMessageReceived;
        handler.MatchBoardUpdated += HandleCallbackMatchBoardUpdated;
        handler.StateInvalidated += HandleCallbackStateInvalidated;
        return handler;
    }

    private void HandleCallbackStateInvalidated(object? sender, EventArgs eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            StateInvalidated?.Invoke(origin, EventArgs.Empty);
        }
    }

    private void OnConnectionLost(LobbyCallbackHandler origin)
    {
        ConnectionLost?.Invoke(origin, EventArgs.Empty);
    }

    private bool IsCurrentOrigin(LobbyCallbackHandler origin)
    {
        return _channels.IsCurrentOrigin(origin);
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

    private void HandleCallbackPlayerJoined(object? sender, LobbyMember eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Joined = eventArgs }, _playerJoined is null);
        }
    }

    private void HandleCallbackPlayerLeft(object? sender, Guid eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, LeftPlayerId = eventArgs }, _playerLeft is null);
        }
    }

    private void HandleCallbackPreparationChanged(object? sender, LobbyPreparation eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Preparation = eventArgs },
                _preparationChanged is null);
        }
    }

    private void HandleCallbackMatchBoardUpdated(object? sender, MatchBoardChanged eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin) && _matchBoardUpdated is not null)
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, BoardChange = eventArgs }, buffer: false);
        }
    }

    private void HandleCallbackMessageReceived(object? sender, LobbyChatMessage eventArgs)
    {
        if (sender is LobbyCallbackHandler origin && IsCurrentOrigin(origin))
        {
            QueueEvent(new PendingLobbyEvent { Origin = origin, Chat = eventArgs }, _messageReceived is null);
        }
    }
}
