using Vertigo.Testing;
using System.Reflection;
using System.Runtime.Serialization;
using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Social;

public sealed class FriendshipCallbackHandlerTests
{
    private readonly IFriendshipCallback _callback;
    private readonly List<object> _received = new();

    public FriendshipCallbackHandlerTests()
    {
        FriendshipCallbackHandler handler = new();
        handler.FriendRequestReceived += CapturePayload;
        handler.FriendshipEstablished += CapturePayload;
        handler.LobbyInvitationReceived += CapturePayload;
        handler.LobbyInvitationWithdrawn += CapturePayload;
        _callback = handler;
    }

    [Fact]
    public void Notify_SerializedFriendRequest_EmitsOneCallback()
    {
        Guid senderId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendRequestReceived,
            FriendRequest = new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = Assert.Single(_received);
    }

    [Fact]
    public void Notify_SerializedFriendRequest_ReturnsPayload()
    {
        Guid senderId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendRequestReceived,
            FriendRequest = new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        FriendshipInvitationEntry request = Assert.IsType<FriendshipInvitationEntry>(payload);
    }

    [Fact]
    public void Notify_SerializedFriendRequest_MatchesSenderId()
    {
        Guid senderId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendRequestReceived,
            FriendRequest = new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        FriendshipInvitationEntry request = ((FriendshipInvitationEntry)payload!);

        Assert.Equal(senderId, request.SenderId);
    }

    [Fact]
    public void Notify_SerializedFriendship_EmitsOneCallback()
    {
        Guid playerId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendshipEstablished,
            Friend = new FriendEntry { PlayerId = playerId, Username = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = Assert.Single(_received);
    }

    [Fact]
    public void Notify_SerializedFriendship_ReturnsPayload()
    {
        Guid playerId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendshipEstablished,
            Friend = new FriendEntry { PlayerId = playerId, Username = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        FriendEntry friend = Assert.IsType<FriendEntry>(payload);
    }

    [Fact]
    public void Notify_SerializedFriendship_MatchesPlayerId()
    {
        Guid playerId = Guid.NewGuid();
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendshipEstablished,
            Friend = new FriendEntry { PlayerId = playerId, Username = "friend" }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        FriendEntry friend = ((FriendEntry)payload!);

        Assert.Equal(playerId, friend.PlayerId);
    }

    [Fact]
    public void Notify_SerializedLobbyInvitation_EmitsOneCallback()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = new LobbyInvitationEntry
            {
                LobbyCode = LobbyCode, SenderId = Guid.NewGuid(), SenderUsername = "friend",
                CurrentPlayers = 1, MaxPlayers = 2
            }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = Assert.Single(_received);
    }

    [Fact]
    public void Notify_SerializedLobbyInvitation_ReturnsPayload()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = new LobbyInvitationEntry
            {
                LobbyCode = LobbyCode, SenderId = Guid.NewGuid(), SenderUsername = "friend",
                CurrentPlayers = 1, MaxPlayers = 2
            }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        LobbyInvitationEntry invitation = Assert.IsType<LobbyInvitationEntry>(payload);
    }

    [Fact]
    public void Notify_SerializedLobbyInvitation_MatchesLobbyCode()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = new LobbyInvitationEntry
            {
                LobbyCode = LobbyCode, SenderId = Guid.NewGuid(), SenderUsername = "friend",
                CurrentPlayers = 1, MaxPlayers = 2
            }
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();
        LobbyInvitationEntry invitation = ((LobbyInvitationEntry)payload!);

        Assert.Equal(LobbyCode, invitation.LobbyCode);
    }

    [Fact]
    public void Notify_SerializedLobbyWithdrawal_EmitsOneCallback()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationWithdrawn,
            WithdrawnLobbyCode = LobbyCode
        };

        _callback.Notify(RoundTrip(notification));

        object payload = Assert.Single(_received);
    }

    [Fact]
    public void Notify_SerializedLobbyWithdrawal_MatchesIsType()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationWithdrawn,
            WithdrawnLobbyCode = LobbyCode
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();

        Assert.Equal(LobbyCode, ((string)payload!));
    }

    [Fact]
    public void Notify_SerializedLobbyWithdrawal_ReturnsPayload()
    {
        const string LobbyCode = "ABC234";
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationWithdrawn,
            WithdrawnLobbyCode = LobbyCode
        };

        _callback.Notify(RoundTrip(notification));

        object payload = _received.First();

        Assert.IsType<string>(payload);
    }

    [Fact]
    public void Notify_ConflictingPayloads_RaisesNoEvents()
    {
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendshipEstablished,
            Friend = new FriendEntry(),
            LobbyInvitation = new LobbyInvitationEntry()
        };

        _callback.Notify(RoundTrip(notification));

        Assert.Empty(_received);
    }

    [Fact]
    public void FriendshipCallback_Contract_HasOneGetMethods()
    {
        MethodInfo method = Assert.Single(typeof(IFriendshipCallback).GetMethods());
    }

    [Fact]
    public void FriendshipCallback_Contract_MatchesName()
    {
        MethodInfo method = typeof(IFriendshipCallback).GetMethods().First();

        Assert.Equal(nameof(IFriendshipCallback.Notify), method.Name);
    }

    [Fact]
    public void FriendshipCallback_Contract_ConfirmsGetCustomAttribute()
    {
        MethodInfo method = typeof(IFriendshipCallback).GetMethods().First();

        _ = nameof(IFriendshipCallback.Notify);

        Assert.True(method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay);
    }

    [Fact]
    public void FriendshipCallback_Contract_MatchesReturnType()
    {
        MethodInfo method = typeof(IFriendshipCallback).GetMethods().First();

        _ = nameof(IFriendshipCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Equal(typeof(void), method.ReturnType);
    }

    [Fact]
    public void FriendshipCallback_Contract_MatchesParameterType()
    {
        MethodInfo method = typeof(IFriendshipCallback).GetMethods().First();

        _ = nameof(IFriendshipCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Equal(typeof(FriendshipNotification), method.GetParameters().First().ParameterType);
    }

    [Fact]
    public void FriendshipCallback_Contract_HasOneGetParameters()
    {
        MethodInfo method = typeof(IFriendshipCallback).GetMethods().First();

        _ = nameof(IFriendshipCallback.Notify);
        _ = method.GetCustomAttribute<OperationContractAttribute>()?.IsOneWay;

        Assert.Single(method.GetParameters());
    }

    [Theory]
    [InlineData(FriendshipNotificationKind.None, null)]
    [InlineData(FriendshipNotificationKind.FriendRequestReceived, null)]
    [InlineData(FriendshipNotificationKind.LobbyInvitationWithdrawn, " ")]
    public void Notify_MissingOrInvalidPayload_RaisesNoEvents(FriendshipNotificationKind kind, string? lobbyCode)
    {
        FriendshipNotification notification = new() { Kind = kind, WithdrawnLobbyCode = lobbyCode };

        _callback.Notify(RoundTrip(notification));

        Assert.Empty(_received);
    }

    private void CapturePayload(object? sender, object payload)
    {
        _received.Add(payload);
    }

    private static FriendshipNotification RoundTrip(FriendshipNotification notification)
    {
        DataContractSerializer serializer = new(typeof(FriendshipNotification));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, notification);
        stream.Position = 0;

        return TestValue.Require(serializer.ReadObject(stream) as FriendshipNotification);
    }
}
