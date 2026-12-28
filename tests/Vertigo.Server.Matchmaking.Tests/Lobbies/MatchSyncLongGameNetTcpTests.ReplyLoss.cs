using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchSyncLongGameNetTcpTests
{
    private static readonly int[] SingleConfirmedVote = [1];

    [Fact]
    public async Task PlaceMatchCard_ReplyDiscardedAfterMutation_RecoversThePlacementThroughDelta()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register,
            (new FixedClock(DateTimeOffset.UtcNow), null, null));
        using PlayerChannels players = new(host, 4);
        MatchIdentity match = players.StartMatch();
        MatchPlaceRequest request = PrepareLegalPlacement(players, match);
        MatchRead before = players.Host.Channel.ReadMatch(match.LobbyCode, players.Host.Session.Token);
        using LobbyClient connection = new(host.Transport);
        probe.Arm(nameof(ILobbyService.PlaceMatchCard));

        Exception? failure = Record.Exception(() => connection.PlaceMatchCard(request));
        probe.RequireLostReply(failure);
        MatchRead recovered = RecoverDelta(players.Host, match, before);
        var placements = recovered.Board.RecentMoves.Where(move => move.Revision > before.Board.Revision
            && move.ActionKind == MatchBoardActionKind.Placement).SelectMany(move => move.CardNumbers);

        Assert.Equal(new[] { request.CardNumber }, placements);
    }

    [Fact]
    public async Task SendMatchMessage_ReplyDiscardedAfterDispatch_RecipientReceivesTheMessageOnce()
    {
        const string Message = "Buena jugada";
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        using PlayerChannels players = new(host, 2);
        MatchIdentity match = players.StartMatch();
        using LobbyClient recipient = new(host.Transport);
        var player = players.All[1].Session;
        recipient.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = player.Token
        });
        ConcurrentQueue<string> messages = new();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        recipient.MessageReceived += (_, message) =>
        {
            messages.Enqueue(message.Text);
            received.TrySetResult();
        };
        ChatClient chat = new(new ServiceCaller(host.Transport));
        probe.Arm(nameof(IChatService.SendMatchMessage));

        var reply = chat.SendMatchMessage(new MatchChatRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = players.Host.Session.Token,
            Text = Message
        });
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(new[] { Message }, messages);
    }

    [Fact]
    public async Task LeaveMatch_ReplyDiscardedAfterDeparture_ReadsNoMembership()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        using PlayerChannels players = new(host, 4, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        using LobbyClient connection = new(host.Transport);
        MatchLeaveRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = players.Host.Session.Token
        };
        probe.Arm(nameof(ILobbyService.LeaveMatch));

        Exception? failure = Record.Exception(() => connection.LeaveMatch(request));
        probe.RequireLostReply(failure);
        LobbyPreparation? membership = connection.GetCurrentLobby(request.SessionToken);

        Assert.Null(membership);
    }

    [Fact]
    public async Task ConfirmPresence_ReplyDiscardedAfterMutation_RecoversTheConfirmationThroughDelta()
    {
        ResultClock clock = new();
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register, (clock, null, null));
        using PlayerChannels players = new(host, 4);
        MatchIdentity match = players.StartMatch();
        MatchObservation start = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);
        PlayerChannel opener = players.For(start.CurrentTurnPlayerId);
        clock.Now = TestValue.Require(start.TurnDeadlineUtc);
        host.Services.GetRequiredService<LobbyService>().ProcessExpiredMatchTurns();
        MatchRead before = opener.Channel.ReadMatch(match.LobbyCode, opener.Session.Token);
        using LobbyClient connection = new(host.Transport);
        MatchPresenceRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = opener.Session.Token
        };
        probe.Arm(nameof(ILobbyService.ConfirmMatchPresence));

        Exception? failure = Record.Exception(() => connection.ConfirmMatchPresence(request));
        probe.RequireLostReply(failure);
        MatchRead recovered = RecoverDelta(opener, match, before);
        var confirmations = recovered.Board.RecentMoves.Where(move => move.Revision > before.Board.Revision
            && move.ActionKind == MatchBoardActionKind.PresenceConfirmed).Select(move => move.PlayerId);

        Assert.Equal(new[] { opener.Session.PlayerId }, confirmations);
    }

    [Fact]
    public async Task VoteToExpel_ReplyDiscardedAfterMutation_RecoversOneVoteThroughDelta()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        using PlayerChannels players = new(host, 4);
        MatchIdentity match = players.StartMatch();
        PlayerChannel voter = players.Host;
        MatchRead before = voter.Channel.ReadMatch(match.LobbyCode, voter.Session.Token);
        using LobbyClient connection = new(host.Transport);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = voter.Session.Token,
            TargetPlayerId = players.All[1].Session.PlayerId, ExpectedVotingRevision = before.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        probe.Arm(nameof(ILobbyService.VoteToExpelMatchPlayer));

        Exception? failure = Record.Exception(() => connection.VoteToExpelMatchPlayer(request));
        probe.RequireLostReply(failure);
        MatchRead recovered = RecoverDelta(voter, match, before);

        Assert.Equal(SingleConfirmedVote, recovered.Board.ExpulsionVotes.Select(vote => vote.VoteCount));
    }

    private static MatchRead RecoverDelta(PlayerChannel player, MatchIdentity match, MatchRead before)
    {
        MatchSyncUpdate delta = player.Channel.GetMatchUpdate(new MatchSyncRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = player.Session.Token,
            Known = before.Cursor
        });
        return MatchReads.Apply(delta, before, player.Session.PlayerId);
    }

    private static MatchPlaceRequest PrepareLegalPlacement(PlayerChannels players, MatchIdentity match)
    {
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);
        for (int turn = 0; turn < TurnLimit && board.RoundSummaries.Count == 0; turn++)
        {
            PlayerChannel actor = players.For(board.CurrentTurnPlayerId);
            string token = actor.Session.Token;
            MatchPrivateHand hand = actor.Channel.GetMatchPrivateHand(match.LobbyCode, token);
            var placement = (from tower in board.Piles
                from card in hand.Cards
                where MatchModuleRules.CanPlace(tower.TopCardNumber, card)
                select (tower.Position, Card: card)).FirstOrDefault();
            if (placement.Position != 0)
            {
                return new MatchPlaceRequest
                {
                    LobbyCode = match.LobbyCode, SessionToken = token, ExpectedRevision = board.Revision,
                    CardNumber = placement.Card, PilePosition = placement.Position
                };
            }

            board = PlayTurn(actor, match.LobbyCode, board);
        }

        throw new InvalidOperationException("The laboratory did not reach an opening with a compatible module.");
    }
}
