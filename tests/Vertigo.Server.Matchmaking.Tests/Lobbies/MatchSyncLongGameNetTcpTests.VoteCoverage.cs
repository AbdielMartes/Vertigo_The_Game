using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchSyncLongGameNetTcpTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VoteToExpelMatchPlayer_SelfOrDepartedTarget_LeavesBallotsUnchanged(bool isSelf)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FixedClock(DateTimeOffset.UtcNow));
        using PlayerChannels players = new(host, 4);
        MatchIdentity match = players.StartMatch();
        PlayerChannel voter = players.Host;
        PlayerChannel departed = players.All[1];
        _ = departed.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = departed.Session.Token
        });
        var before = ReadVoteState(voter, match.LobbyCode);
        Guid target = isSelf ? voter.Session.PlayerId : departed.Session.PlayerId;
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = voter.Session.Token,
            TargetPlayerId = target, ExpectedVotingRevision = before.Voting, Decision = MatchExpulsionDecision.Request
        };

        var fault = ReadCoverageFault(() => voter.Channel.VoteToExpelMatchPlayer(request));

        var denied = (ServiceErrorCodes.MatchInvalidVoteTarget, ServiceMessageKeys.MatchInvalidVoteTarget);
        Assert.Equal((denied, before), (fault, ReadVoteState(voter, match.LobbyCode)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VoteToExpelMatchPlayer_RevokedOrForeignSession_RejectsWithoutChangingBallot(bool isRevoked)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FixedClock(DateTimeOffset.UtcNow));
        using PlayerChannels players = new(host, 4, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        PlayerChannel voter = players.Host;
        PlayerChannel target = players.All[1];
        MatchObservation board = voter.Channel.ReadBoard(match.LobbyCode, voter.Session.Token);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = voter.Session.Token,
            TargetPlayerId = target.Session.PlayerId, ExpectedVotingRevision = board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        _ = voter.Channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = voter.Channel.ReadBoard(match.LobbyCode, voter.Session.Token)
            .ExpulsionVotes.Single();
        string token = isRevoked ? players.All[2].Session.Token : host.RegisterPlayer().Token;
        AuthClient auth = new(new ServiceCaller(host.Transport));
        if (isRevoked && !auth.Logout(token).Value)
        {
            throw new InvalidOperationException("The fixture did not revoke the registered voter.");
        }

        var before = ReadVoteState(voter, match.LobbyCode);
        request.SessionToken = token;
        request.Decision = MatchExpulsionDecision.Accept;
        request.BallotId = ballot.BallotId;
        request.ExpectedVotingRevision = before.Voting;

        var fault = ReadCoverageFault(() => players.All[2].Channel.VoteToExpelMatchPlayer(request));
        var privateRead = ReadCoverageFault(() => players.All[2].Channel.GetMatchPrivateHand(match.LobbyCode, token));

        var denied = isRevoked ? (ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized)
            : (ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember);
        Assert.Equal((denied, denied, before), (fault, privateRead, ReadVoteState(voter, match.LobbyCode)));
    }

    private static (long Board, long Voting, string Ballots, string Expelled) ReadVoteState(
        PlayerChannel observer, string code)
    {
        MatchObservation board = observer.Channel.ReadBoard(code, observer.Session.Token);
        string ballots = string.Join(';', board.ExpulsionVotes.Select(ballot =>
            $"{ballot.TargetPlayerId}/{ballot.BallotId}/{ballot.VoteCount}/"
            + $"{ballot.RejectedCount}/{ballot.IsRejected}"));
        return (board.Revision, board.VotingRevision, ballots, string.Join(',', board.ExpelledPlayerIds));
    }
}
