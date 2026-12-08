using Vertigo.Testing;
using System.Reflection;
using System.Runtime.Serialization;
using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Lobbies;

public sealed class LobbyCallbackHandlerTests
{
    private const string LobbyCode = "ABC234";
    private const string ChatText = "Hello";
    private const long BoardRevision = 6;

    private readonly List<object> _received = new();
    private readonly ILobbyCallback _callback;
    private int _invalidations;

    public LobbyCallbackHandlerTests()
    {
        LobbyCallbackHandler handler = new();
        handler.PlayerJoined += CapturePayload;
        handler.PlayerLeft += CapturePlayerLeft;
        handler.MessageReceived += CapturePayload;
        handler.PreparationChanged += CapturePayload;
        handler.MatchBoardUpdated += CapturePayload;
        handler.StateInvalidated += CaptureInvalidation;
        _callback = handler;
    }

    [Fact]
    public void Notify_SerializedNotifications_EmitsOneCallbackPerNotification()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }

        Assert.Equal(notifications.Length, _received.Count);
    }

    [Fact]
    public void Notify_SerializedNotifications_EmitsJoinedMemberFirst()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyMember joined = Assert.IsType<LobbyMember>(_received[0]);
    }

    [Fact]
    public void Notify_SerializedNotifications_IsTypeGuid()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        Guid leftPlayerId = Assert.IsType<Guid>(_received[1]);
    }

    [Fact]
    public void Notify_SerializedNotifications_IsTypeLobbyChatMessage()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyChatMessage chat = Assert.IsType<LobbyChatMessage>(_received[2]);
    }

    [Fact]
    public void Notify_SerializedNotifications_IsTypeLobbyPreparation()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyPreparation preparation = Assert.IsType<LobbyPreparation>(_received[3]);
    }

    [Fact]
    public void Notify_SerializedNotifications_IsTypeMatchBoardChanged()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        MatchBoardChanged boardChange = Assert.IsType<MatchBoardChanged>(_received[4]);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesPlayerId()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyMember joined = ((LobbyMember)_received[0]!);

        Assert.Equal(playerId, joined.PlayerId);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesLeftPlayerId()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        Guid leftPlayerId = ((Guid)_received[1]!);

        Assert.Equal(playerId, leftPlayerId);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesText()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyChatMessage chat = ((LobbyChatMessage)_received[2]!);

        Assert.Equal(ChatText, chat.Text);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesLobbyCode()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        LobbyPreparation preparation = ((LobbyPreparation)_received[3]!);

        Assert.Equal(LobbyCode, preparation.LobbyCode);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesMatchId()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        MatchBoardChanged boardChange = ((MatchBoardChanged)_received[4]!);

        Assert.Equal(matchId, boardChange.MatchId);
    }

    [Fact]
    public void Notify_SerializedNotifications_MatchesRevision()
    {
        Guid playerId = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        LobbyNotification[] notifications = CreateNotifications(playerId, matchId);

        foreach (LobbyNotification notification in notifications)
        {
            _callback.Notify(RoundTrip(notification));
        }
        MatchBoardChanged boardChange = ((MatchBoardChanged)_received[4]!);

        Assert.Equal(BoardRevision, boardChange.Revision);
    }

    [Fact]
    public void Notify_PayloadDoesNotMatchKind_RaisesNoEvents()
    {
        LobbyNotification notification = new()
        {
            Kind = LobbyNotificationKind.MatchBoardUpdated,
            Preparation = new LobbyPreparation { LobbyCode = LobbyCode }
        };

        _callback.Notify(RoundTrip(notification));

        Assert.Empty(_received);
    }

    [Fact]
    public void LobbyCallback_Contract_HasOneGetMethods()
    {
        MethodInfo method = Assert.Single(typeof(ILobbyCallback).GetMethods());
    }

    [Fact]
    public void LobbyCallback_Contract_MatchesName()
    {
        MethodInfo method = typeof(ILobbyCallback).GetMethods().First();

        Assert.Equal(nameof(ILobbyCallback.Notify), method.Name);
    }

    [Fact]
    public void LobbyCallback_Contract_ConfirmsGetCustomAttribute()
    {
        MethodInfo method = typeof(ILobbyCallback).GetMethods().First();

        _ = nameof(ILobbyCallback.Notify);

        Assert.True(method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay);
    }

    [Fact]
    public void LobbyCallback_Contract_MatchesReturnType()
    {
        MethodInfo method = typeof(ILobbyCallback).GetMethods().First();

        _ = nameof(ILobbyCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Equal(typeof(void), method.ReturnType);
    }

    [Fact]
    public void LobbyCallback_Contract_MatchesParameterType()
    {
        MethodInfo method = typeof(ILobbyCallback).GetMethods().First();

        _ = nameof(ILobbyCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Equal(typeof(LobbyNotification), method.GetParameters().First().ParameterType);
    }

    [Fact]
    public void LobbyCallback_Contract_HasOneGetParameters()
    {
        MethodInfo method = typeof(ILobbyCallback).GetMethods().First();

        _ = nameof(ILobbyCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Single(method.GetParameters());
    }

    [Theory]
    [InlineData(LobbyNotificationKind.None, null)]
    [InlineData(LobbyNotificationKind.PreparationChanged, null)]
    [InlineData(LobbyNotificationKind.PlayerLeft, "00000000-0000-0000-0000-000000000000")]
    public void Notify_MissingOrInvalidPayload_RaisesNoEvents(LobbyNotificationKind kind, string? playerId)
    {
        LobbyNotification notification = new()
        {
            Kind = kind,
            LeftPlayerId = playerId is null ? null : Guid.Parse(playerId)
        };

        _callback.Notify(RoundTrip(notification));

        Assert.Empty(_received);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Notify_InvalidBoardChange_DiscardsBoardCallbacks(bool hasInvalidAction)
    {
        MatchBoardChanged change = new()
        {
            LobbyCode = LobbyCode,
            MatchId = hasInvalidAction ? Guid.NewGuid() : Guid.Empty,
            PlayerUsername = "player",
            Revision = BoardRevision,
            ActionKind = hasInvalidAction ? (MatchBoardActionKind)999 : MatchBoardActionKind.Placement
        };
        LobbyNotification notification = new()
        {
            Kind = LobbyNotificationKind.MatchBoardUpdated,
            BoardChange = change
        };

        _callback.Notify(notification);

        Assert.Empty(_received);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Notify_InvalidBoardChange_ReportsInvalidBoardOnce(bool hasInvalidAction)
    {
        MatchBoardChanged change = new()
        {
            LobbyCode = LobbyCode,
            MatchId = hasInvalidAction ? Guid.NewGuid() : Guid.Empty,
            PlayerUsername = "player",
            Revision = BoardRevision,
            ActionKind = hasInvalidAction ? (MatchBoardActionKind)999 : MatchBoardActionKind.Placement
        };
        LobbyNotification notification = new()
        {
            Kind = LobbyNotificationKind.MatchBoardUpdated,
            BoardChange = change
        };

        _callback.Notify(notification);

        Assert.Equal(1, _invalidations);
    }

    private void CaptureInvalidation(object? sender, EventArgs eventArgs)
    {
        _invalidations++;
    }

    private void CapturePayload(object? sender, object payload)
    {
        _received.Add(payload);
    }

    private void CapturePlayerLeft(object? sender, Guid playerId)
    {
        _received.Add(playerId);
    }

    private static LobbyNotification[] CreateNotifications(Guid playerId, Guid matchId)
    {
        return new LobbyNotification[]
        {
            new()
            {
                Kind = LobbyNotificationKind.PlayerJoined,
                JoinedPlayer = new LobbyMember { PlayerId = playerId, Username = "player" }
            },
            new()
            {
                Kind = LobbyNotificationKind.PlayerLeft,
                LeftPlayerId = playerId
            },
            new()
            {
                Kind = LobbyNotificationKind.MessageReceived,
                ChatMessage = new LobbyChatMessage
                {
                    LobbyCode = LobbyCode, Text = ChatText, SenderId = playerId, SenderUsername = "player"
                }
            },
            new()
            {
                Kind = LobbyNotificationKind.PreparationChanged,
                Preparation = new LobbyPreparation { LobbyCode = LobbyCode, HostPlayerId = playerId }
            },
            new()
            {
                Kind = LobbyNotificationKind.MatchBoardUpdated,
                BoardChange = new MatchBoardChanged
                {
                    LobbyCode = LobbyCode,
                    MatchId = matchId,
                    PlayerUsername = "player",
                    Revision = BoardRevision
                }
            }
        };
    }

    private static LobbyNotification RoundTrip(LobbyNotification notification)
    {
        DataContractSerializer serializer = new(typeof(LobbyNotification));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, notification);
        stream.Position = 0;

        return TestValue.Require(serializer.ReadObject(stream) as LobbyNotification);
    }
}
