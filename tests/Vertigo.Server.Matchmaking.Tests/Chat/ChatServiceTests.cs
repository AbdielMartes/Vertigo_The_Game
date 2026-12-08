using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Chat.Services;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Chat;

public sealed class ChatServiceTests
{
    [Fact]
    public void SendMatchMessage_AtCharacterLimit_AcceptsMessage()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(30);

        Assert.True(service.SendMatchMessage(request));
    }

    [Fact]
    public void SendMatchMessage_AtCharacterLimit_PublishesMessage()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(30);

        service.SendMatchMessage(request);

        Assert.IsType<LobbyChatMessage>(directory.Message);
    }

    [Fact]
    public void SendMatchMessage_AtCharacterLimit_PublishesForRequestedMatch()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(30);

        service.SendMatchMessage(request);

        Assert.Equal(request.MatchId, TestValue.Require(directory.Message).MatchId);
    }

    [Fact]
    public void SendMatchMessage_AtCharacterLimit_PreservesText()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(30);

        service.SendMatchMessage(request);

        Assert.Equal(request.Text, TestValue.Require(directory.Message).Text);
    }

    [Fact]
    public void SendMatchMessage_AtCharacterLimit_UsesAuthenticatedSender()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(30);

        service.SendMatchMessage(request);

        Assert.Equal(sessions.Identity.PlayerId, TestValue.Require(directory.Message).SenderId);
    }

    [Fact]
    public void SendMatchMessage_AboveCharacterLimit_ReturnsTypedFault()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(31);

        Assert.Throws<FaultException<ServiceFault>>(() => service.SendMatchMessage(request));
    }

    [Fact]
    public void SendMatchMessage_AboveCharacterLimit_ReturnsInvalidData()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(31);

        Exception? error = Record.Exception(() => service.SendMatchMessage(request));

        Assert.Equal(ServiceErrorCodes.InvalidData, (error as FaultException<ServiceFault>)?.Detail.ErrorCode);
    }

    [Fact]
    public void SendMatchMessage_AboveCharacterLimit_DoesNotPublish()
    {
        RecordingLobbyDirectory directory = new();
        StubSessionResolver sessions = new();
        ChatService service = CreateService(directory, sessions);
        MatchChatRequest request = MakeMatchRequest(31);

        Record.Exception(() => service.SendMatchMessage(request));

        Assert.Null(directory.Message);
    }

    [Fact]
    public void SendMessage_WaitingRoom_ConfirmsSendMessage()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        Assert.True(service.SendMessage("ABC234", text, "session"));
    }

    [Fact]
    public void SendMessage_WaitingRoom_ReturnsMessage()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");
        LobbyChatMessage message = Assert.IsType<LobbyChatMessage>(directory.Message);
    }

    [Fact]
    public void SendMessage_WaitingRoom_MatchesText()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");
        LobbyChatMessage message = ((LobbyChatMessage)directory.Message!);

        Assert.Equal(text, message.Text);
    }

    [Fact]
    public void SendMessage_WaitingRoom_LeavesUnsetMatchId()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");
        LobbyChatMessage message = ((LobbyChatMessage)directory.Message!);

        Assert.Null(message.MatchId);
    }

    [Fact]
    public void SendMessage_WaitingRoom_ThrowsServiceFault()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");

        FaultException<ServiceFault> fault =
            Assert.Throws<FaultException<ServiceFault>>(() => service.SendMessage("ABC234", text + "a", "session"));
    }

    [Fact]
    public void SendMessage_WaitingRoom_MatchesErrorCode()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");

        FaultException<ServiceFault> fault =
            (FaultException<ServiceFault>)(Record.Exception(() => service.SendMessage("ABC234", text + "a",
                "session")))!;

        Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
    }

    [Fact]
    public void SendMessage_WaitingRoom_ReusesMessage()
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());
        string text = new('a', 30);

        _ = service.SendMessage("ABC234", text, "session");
        LobbyChatMessage message = ((LobbyChatMessage)directory.Message!);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => service.SendMessage("ABC234", text + "a",
            "session")))!;

        Assert.Same(message, directory.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_ThrowsServiceFault(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        FaultException<ServiceFault> fault =
            Assert.Throws<FaultException<ServiceFault>>(() => Send(inMatch, service, "¡PÉNDEJ0!"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_MatchesErrorCode(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        FaultException<ServiceFault> fault =
            (FaultException<ServiceFault>)(Record.Exception(() => Send(inMatch, service, "¡PÉNDEJ0!")))!;

        Assert.Equal(ServiceErrorCodes.ChatLanguageBlocked, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_MatchesMessageKey(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        FaultException<ServiceFault> fault =
            (FaultException<ServiceFault>)(Record.Exception(() => Send(inMatch, service, "¡PÉNDEJ0!")))!;

        Assert.Equal(ServiceMessageKeys.ChatLanguageBlocked, fault.Detail.MessageKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_LeavesUnsetMessage(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        _ = (FaultException<ServiceFault>)(Record.Exception(() => Send(inMatch, service, "¡PÉNDEJ0!")))!;

        Assert.Null(directory.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_ConfirmsSend(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        _ = (FaultException<ServiceFault>)(Record.Exception(() => Send(inMatch, service, "¡PÉNDEJ0!")))!;

        Assert.True(Send(inMatch, service, "Bien jugado, diputado."));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendMessage_BlockedLanguage_MatchesText(bool inMatch)
    {
        RecordingLobbyDirectory directory = new();
        ChatService service = CreateService(directory, new StubSessionResolver());

        _ = (FaultException<ServiceFault>)(Record.Exception(() => Send(inMatch, service, "¡PÉNDEJ0!")))!;

        _ = Send(inMatch, service, "Bien jugado, diputado.");

        Assert.Equal("Bien jugado, diputado.", TestValue.Require(directory.Message).Text);
    }

    private static bool Send(bool inMatch, ChatService service, string text)
    {
        return inMatch ? service.SendMatchMessage(new MatchChatRequest
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), SessionToken = "session", Text = text
        }) : service.SendMessage("ABC234", text, "session");
    }

    private static ChatService CreateService(RecordingLobbyDirectory directory, StubSessionResolver sessions)
    {
        ChatServiceDependencies dependencies = new(sessions, TimeProvider.System, new ChatLanguageFilter());
        return new ChatService(directory, dependencies);
    }

    private sealed class StubSessionResolver : ISessionIdentityResolver
    {
        public SessionIdentity Identity { get; } = new(Guid.NewGuid(), "Ana", true);

        public SessionIdentity? Resolve(string? token)
        {
            throw new NotSupportedException();
        }

        public SessionIdentity Require(string? token, string operation = "")
        {
            return Identity;
        }

        public SessionIdentity RequireRegistered(
            string? token,
            string operation = "")
        {
            throw new NotSupportedException();
        }
    }

    private sealed class RecordingLobbyDirectory : ILobbyDirectory
    {
        public LobbyChatMessage? Message { get; private set; }

        public bool PublishChatMessage(LobbyChatMessage message)
        {
            Message = message;
            return true;
        }

        public LobbyOverview? FindLobby(string lobbyCode)
        {
            throw new NotSupportedException();
        }

        public bool IsAvailableForInvitation(string lobbyCode, Guid playerId)
        {
            throw new NotSupportedException();
        }

        public DateTimeOffset? GetInvitationAvailableAt(string lobbyCode, Guid playerId)
        {
            throw new NotSupportedException();
        }

        public bool RegisterInvitation(string lobbyCode, Guid targetPlayerId, Guid senderPlayerId)
        {
            throw new NotSupportedException();
        }

        public bool CancelInvitation(string lobbyCode, Guid targetPlayerId)
        {
            throw new NotSupportedException();
        }

        public List<LobbyInvitationEntry> FindPendingInvitations(Guid playerId, int take, string? afterCode)
        {
            throw new NotSupportedException();
        }
    }

    private static MatchChatRequest MakeMatchRequest(int length)
    {
        return new MatchChatRequest
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), SessionToken = "session", Text = new string('a', length)
        };
    }
}
