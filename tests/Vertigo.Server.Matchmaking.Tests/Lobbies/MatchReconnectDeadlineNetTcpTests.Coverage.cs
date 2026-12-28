using System.ServiceModel;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchReconnectDeadlineNetTcpTests
{
    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevokedDuringDisconnect_RejectsWithoutRestoringState()
    {
        MatchClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using DuplexChannelFactory<ILobbyService> channels =
            server.CreateDuplexFactory<ILobbyService>(new LobbyCallback());
        Player[] players = Enumerable.Range(0, 2)
            .Select(_ => new Player(server.RegisterPlayer(), channels.CreateChannel())).ToArray();
        ILobbyService attempt = channels.CreateChannel();
        try
        {
            string code = StartMatch(players);
            Player lost = players[0];
            Player observer = players[1];
            string token = lost.Session.Token;
            MatchRead previous = lost.Channel.ReadMatch(code, token);
            ((IClientChannel)lost.Channel).Abort();
            await WaitForDisconnectAsync(observer, code, lost.Session.PlayerId);
            AuthClient auth = new(new ServiceCaller(server.Transport));
            if (!auth.Logout(token).Value)
            {
                throw new InvalidOperationException("The fixture did not revoke the registered session.");
            }
            MatchPresenceRequest resume = new()
            {
                LobbyCode = code, SessionToken = token, MatchId = previous.Board.MatchId
            };

            ServiceFault? reconnect = Fault(Record.Exception(() => attempt.ReconnectMatch(resume)));
            ServiceFault? read = Fault(Record.Exception(() => attempt.GetMatchUpdate(new MatchSyncRequest
            {
                LobbyCode = code, SessionToken = token, MatchId = resume.MatchId, Known = previous.Cursor
            })));
            ServiceFault? hand = Fault(Record.Exception(() => attempt.GetMatchPrivateHand(code, token)));
            bool disconnected = observer.Channel.GetPreparation(code, observer.Session.Token)
                .DisconnectedPlayerIds.Contains(lost.Session.PlayerId);

            var denied = (ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
            Assert.Equal((denied, denied, denied, true), ((reconnect?.ErrorCode, reconnect?.MessageKey),
                (read?.ErrorCode, read?.MessageKey), (hand?.ErrorCode, hand?.MessageKey), disconnected));
        }
        finally
        {
            ((IClientChannel)attempt).Abort();
            foreach (Player player in players)
            {
                ((IClientChannel)player.Channel).Abort();
            }

            channels.Abort();
        }
    }
}
