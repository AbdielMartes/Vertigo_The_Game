using System.ServiceModel;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Chat;

public sealed class ChatNetTcpTests
{
    private const int MessagesPerPlayer = 8;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_DeliveryReportsOutcome(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.DoesNotContain(false, delivery.Accepted);

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_MatchesEchoes(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.Equal(delivery.Expected, delivery.Echoes.Select(message => message.Text));

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_MatchesReceived(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.Equal(delivery.Expected, delivery.Received.Select(message => message.Text));

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_ExcludesReceived(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.DoesNotContain(delivery.Received, message => message.SenderId != hostSession.PlayerId);

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_ExcludesDeliveryReceived(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.DoesNotContain(delivery.Received, message => message.MatchId != room.MatchId);

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_ExcludesReceivedReceived(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.DoesNotContain(delivery.Received, message => message.LobbyCode != room.Code);

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_MatchesSentAtReceived(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            var delivery = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks,
                guestCallbacks));

            Assert.Equal(delivery.Echoes.Select(message => message.SentAt),
                delivery.Received.Select(message => message.SentAt));

            _ = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_LobbyAndMatch_ExcludesSimultaneous(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChatCallbacks hostCallbacks = new();
        ChatCallbacks guestCallbacks = new();
        using DuplexChannelFactory<ILobbyService> hostFactory =
            server.CreateDuplexFactory<ILobbyService>(hostCallbacks);
        using DuplexChannelFactory<ILobbyService> guestFactory =
            server.CreateDuplexFactory<ILobbyService>(guestCallbacks);
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ILobbyService host = hostFactory.CreateChannel();
        ILobbyService guest = guestFactory.CreateChannel();
        IChatService hostChat = chatFactory.CreateChannel();
        IChatService guestChat = chatFactory.CreateChannel();
        var hostSession = server.RegisterPlayer();
        var guestSession = server.Guests.Create();

        try
        {
            string code = host.CreateLobby(true, 2, hostSession.Token);
            guest.JoinLobby(code, guestSession.Token);
            Guid? matchId = null;
            if (inMatch)
            {
                host.SetReady(code, true, hostSession.Token);
                guest.SetReady(code, true, guestSession.Token);
                matchId = host.StartMatch(code, hostSession.Token).MatchId;
            }

            ChatRoom room = new(code, matchId);
            _ = ReadRejections(hostChat, room, hostSession.Token);
            _ = await ReadDeliveryAsync((hostChat, hostSession.Token), room, (hostCallbacks, guestCallbacks));

            bool[] simultaneous = await Task.WhenAll(
                Task.Run(() => Send(hostChat, room, (hostSession.Token, "Del anfitrión"))),
                Task.Run(() => Send(guestChat, room, (guestSession.Token, "De la invitada"))));

            Assert.DoesNotContain(simultaneous, accepted => !(accepted));
            await ReadHistoryAsync(hostCallbacks, 2);
            await ReadHistoryAsync(guestCallbacks, 2);
        }
        finally
        {
            ((IClientChannel)hostChat).Abort();
            ((IClientChannel)guestChat).Abort();
            ((IClientChannel)host).Abort();
            ((IClientChannel)guest).Abort();
            chatFactory.Abort();
            hostFactory.Abort();
            guestFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    [InlineData(false, 5)]
    [InlineData(false, 6)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(true, 5)]
    [InlineData(true, 6)]
    public async Task SendChat_ConcurrentPlayers_MatchesSequence(bool inMatch, int playerCount)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ChatPlayer[] players = Enumerable.Range(0, playerCount)
            .Select(index => new ChatPlayer(server, chatFactory, index == 0 ? server.RegisterPlayer() : null)).ToArray(
                );

        try
        {
            ChatRoom room = StartChatRoom(players, inMatch);
            OpenChatChannels(players);
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool[]>[] senders = players.Select((player, index) =>
                SendBatchAsync((player, index), room, start.Task)).ToArray();

            start.SetResult();
            bool[][] accepts = await Task.WhenAll(senders);

            (long Sequence, Guid Sender, string Text)[] history = await ReadHistoryAsync(
                players[0].Callbacks, playerCount * MessagesPerPlayer);

            Assert.Equal(Enumerable.Range(1, history.Length).Select(index => (long)index),
                history.Select(message => message.Sequence));
            var histories = new List<(long Sequence, Guid Sender, string Text)[]>();
            foreach (ChatPlayer player in players.Skip(1))
            {
                histories.Add(await ReadHistoryAsync(player.Callbacks, history.Length));
            }

            _ = players.SelectMany(player => history
                .Where(message => message.Sender == player.Session.PlayerId).Select(message => message.Text)).ToArray();
            _ = Enumerable.Range(0, players.Length).SelectMany(index =>
                Enumerable.Range(0, MessagesPerPlayer).Select(number => $"Mensaje {index}-{number}")).ToArray();
            _ = accepts.SelectMany(batch => batch);
            _ = Enumerable.Repeat(history, histories.Count).SelectMany(messages => messages);
            _ = histories.SelectMany(messages => messages);
        }
        finally
        {
            foreach (ChatPlayer player in players)
            {
                player.Dispose();
            }

            chatFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    [InlineData(false, 5)]
    [InlineData(false, 6)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(true, 5)]
    [InlineData(true, 6)]
    public async Task SendChat_ConcurrentPlayers_ExpectedReportsOutcome(bool inMatch, int playerCount)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ChatPlayer[] players = Enumerable.Range(0, playerCount)
            .Select(index => new ChatPlayer(server, chatFactory, index == 0 ? server.RegisterPlayer() : null)).ToArray(
                );

        try
        {
            ChatRoom room = StartChatRoom(players, inMatch);
            OpenChatChannels(players);
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool[]>[] senders = players.Select((player, index) =>
                SendBatchAsync((player, index), room, start.Task)).ToArray();

            start.SetResult();
            bool[][] accepts = await Task.WhenAll(senders);

            (long Sequence, Guid Sender, string Text)[] history = await ReadHistoryAsync(
                players[0].Callbacks, playerCount * MessagesPerPlayer);
            _ = Enumerable.Range(1, history.Length).Select(index => (long)index);
            var histories = new List<(long Sequence, Guid Sender, string Text)[]>();
            foreach (ChatPlayer player in players.Skip(1))
            {
                histories.Add(await ReadHistoryAsync(player.Callbacks, history.Length));
            }

            _ = players.SelectMany(player => history
                .Where(message => message.Sender == player.Session.PlayerId).Select(message => message.Text)).ToArray();
            _ = Enumerable.Range(0, players.Length).SelectMany(index =>
                Enumerable.Range(0, MessagesPerPlayer).Select(number => $"Mensaje {index}-{number}")).ToArray();

            Assert.DoesNotContain(false, accepts.SelectMany(batch => batch));
            _ = Enumerable.Repeat(history, histories.Count).SelectMany(messages => messages);
            _ = histories.SelectMany(messages => messages);
        }
        finally
        {
            foreach (ChatPlayer player in players)
            {
                player.Dispose();
            }

            chatFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    [InlineData(false, 5)]
    [InlineData(false, 6)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(true, 5)]
    [InlineData(true, 6)]
    public async Task SendChat_ConcurrentPlayers_MatchesSelectMany(bool inMatch, int playerCount)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ChatPlayer[] players = Enumerable.Range(0, playerCount)
            .Select(index => new ChatPlayer(server, chatFactory, index == 0 ? server.RegisterPlayer() : null)).ToArray(
                );

        try
        {
            ChatRoom room = StartChatRoom(players, inMatch);
            OpenChatChannels(players);
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool[]>[] senders = players.Select((player, index) =>
                SendBatchAsync((player, index), room, start.Task)).ToArray();

            start.SetResult();
            bool[][] accepts = await Task.WhenAll(senders);

            (long Sequence, Guid Sender, string Text)[] history = await ReadHistoryAsync(
                players[0].Callbacks, playerCount * MessagesPerPlayer);
            _ = Enumerable.Range(1, history.Length).Select(index => (long)index);
            var histories = new List<(long Sequence, Guid Sender, string Text)[]>();
            foreach (ChatPlayer player in players.Skip(1))
            {
                histories.Add(await ReadHistoryAsync(player.Callbacks, history.Length));
            }

            _ = players.SelectMany(player => history
                .Where(message => message.Sender == player.Session.PlayerId).Select(message => message.Text)).ToArray();
            _ = Enumerable.Range(0, players.Length).SelectMany(index =>
                Enumerable.Range(0, MessagesPerPlayer).Select(number => $"Mensaje {index}-{number}")).ToArray();
            _ = accepts.SelectMany(batch => batch);

            Assert.Equal(Enumerable.Repeat(history, histories.Count).SelectMany(messages => messages),
                histories.SelectMany(messages => messages));
        }
        finally
        {
            foreach (ChatPlayer player in players)
            {
                player.Dispose();
            }

            chatFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    [InlineData(false, 5)]
    [InlineData(false, 6)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(true, 5)]
    [InlineData(true, 6)]
    public async Task SendChat_ConcurrentPlayers_MatchesReceived(bool inMatch, int playerCount)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ChatPlayer[] players = Enumerable.Range(0, playerCount)
            .Select(index => new ChatPlayer(server, chatFactory, index == 0 ? server.RegisterPlayer() : null)).ToArray(
                );

        try
        {
            ChatRoom room = StartChatRoom(players, inMatch);
            OpenChatChannels(players);
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool[]>[] senders = players.Select((player, index) =>
                SendBatchAsync((player, index), room, start.Task)).ToArray();

            start.SetResult();
            bool[][] accepts = await Task.WhenAll(senders);

            (long Sequence, Guid Sender, string Text)[] history = await ReadHistoryAsync(
                players[0].Callbacks, playerCount * MessagesPerPlayer);
            _ = Enumerable.Range(1, history.Length).Select(index => (long)index);
            var histories = new List<(long Sequence, Guid Sender, string Text)[]>();
            foreach (ChatPlayer player in players.Skip(1))
            {
                histories.Add(await ReadHistoryAsync(player.Callbacks, history.Length));
            }

            string[] received = players.SelectMany(player => history
                .Where(message => message.Sender == player.Session.PlayerId).Select(message => message.Text)).ToArray();
            string[] expected = Enumerable.Range(0, players.Length).SelectMany(index =>
                Enumerable.Range(0, MessagesPerPlayer).Select(number => $"Mensaje {index}-{number}")).ToArray();
            _ = accepts.SelectMany(batch => batch);
            _ = Enumerable.Repeat(history, histories.Count).SelectMany(messages => messages);
            _ = histories.SelectMany(messages => messages);

            Assert.Equal(expected, received);
        }
        finally
        {
            foreach (ChatPlayer player in players)
            {
                player.Dispose();
            }

            chatFactory.Abort();
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    [InlineData(false, 5)]
    [InlineData(false, 6)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(true, 5)]
    [InlineData(true, 6)]
    public async Task SendChat_ConcurrentPlayers_ExcludesPlayers(bool inMatch, int playerCount)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> chatFactory = CreateChatFactory(server);
        ChatPlayer[] players = Enumerable.Range(0, playerCount)
            .Select(index => new ChatPlayer(server, chatFactory, index == 0 ? server.RegisterPlayer() : null)).ToArray(
                );

        try
        {
            ChatRoom room = StartChatRoom(players, inMatch);
            OpenChatChannels(players);
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool[]>[] senders = players.Select((player, index) =>
                SendBatchAsync((player, index), room, start.Task)).ToArray();

            start.SetResult();
            bool[][] accepts = await Task.WhenAll(senders);

            (long Sequence, Guid Sender, string Text)[] history = await ReadHistoryAsync(
                players[0].Callbacks, playerCount * MessagesPerPlayer);
            _ = Enumerable.Range(1, history.Length).Select(index => (long)index);
            var histories = new List<(long Sequence, Guid Sender, string Text)[]>();
            foreach (ChatPlayer player in players.Skip(1))
            {
                histories.Add(await ReadHistoryAsync(player.Callbacks, history.Length));
            }

            _ = players.SelectMany(player => history
                .Where(message => message.Sender == player.Session.PlayerId).Select(message => message.Text)).ToArray();
            _ = Enumerable.Range(0, players.Length).SelectMany(index =>
                Enumerable.Range(0, MessagesPerPlayer).Select(number => $"Mensaje {index}-{number}")).ToArray();
            _ = accepts.SelectMany(batch => batch);
            _ = Enumerable.Repeat(history, histories.Count).SelectMany(messages => messages);
            _ = histories.SelectMany(messages => messages);

            Assert.DoesNotContain(players, player => player.Callbacks.HasPendingMessage);
        }
        finally
        {
            foreach (ChatPlayer player in players)
            {
                player.Dispose();
            }

            chatFactory.Abort();
        }
    }

    private static ChatRoom StartChatRoom(ChatPlayer[] players, bool inMatch)
    {
        ChatPlayer host = players[0];
        string code = host.Lobby.CreateLobby(true, players.Length, host.Session.Token);
        foreach (ChatPlayer guest in players.Skip(1))
        {
            guest.Lobby.JoinLobby(code, guest.Session.Token);
        }

        Guid? match = null;
        if (inMatch)
        {
            match = StartMatch(players, code);
        }

        return new ChatRoom(code, match);
    }

    private static Guid StartMatch(ChatPlayer[] players, string code)
    {
        foreach (ChatPlayer player in players)
        {
            player.Lobby.SetReady(code, true, player.Session.Token);
        }

        ChatPlayer host = players[0];
        return host.Lobby.StartMatch(code, host.Session.Token).MatchId;
    }

    [Fact]
    public async Task SendChat_WhenLobbyStartsMatch_ConfirmsChat()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatPlayer[] players = [host, guest];
        ChatRoom lobby = StartChatRoom(players, inMatch: false);

        Assert.True(Send(host.Chat, lobby, (host.Session.Token, "Listos")));
    }

    [Fact]
    public async Task SendChat_WhenLobbyStartsMatch_ConfirmsTokenChat()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatPlayer[] players = [host, guest];
        ChatRoom lobby = StartChatRoom(players, inMatch: false);

        _ = Send(host.Chat, lobby, (host.Session.Token, "Listos"));
        ChatRoom match = lobby with { MatchId = StartMatch(players, lobby.Code) };

        Assert.True(Send(guest.Chat, match, (guest.Session.Token, "Empezamos")));
    }

    [Fact]
    public async Task SendChat_WhenLobbyStartsMatch_MatchesCallbacks()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatPlayer[] players = [host, guest];
        ChatRoom lobby = StartChatRoom(players, inMatch: false);

        _ = Send(host.Chat, lobby, (host.Session.Token, "Listos"));
        ChatRoom match = lobby with { MatchId = StartMatch(players, lobby.Code) };
        _ = Send(guest.Chat, match, (guest.Session.Token, "Empezamos"));

        (long Sequence, Guid Sender, string Text)[] expected =
        [
            (1, host.Session.PlayerId, "Listos"),
            (2, guest.Session.PlayerId, "Empezamos")
        ];

        Assert.Equal(expected, await ReadHistoryAsync(host.Callbacks, expected.Length));
    }

    [Fact]
    public async Task SendChat_WhenLobbyStartsMatch_MatchesReadHistoryAsyncCallbacks()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatPlayer[] players = [host, guest];
        ChatRoom lobby = StartChatRoom(players, inMatch: false);

        _ = Send(host.Chat, lobby, (host.Session.Token, "Listos"));
        ChatRoom match = lobby with { MatchId = StartMatch(players, lobby.Code) };
        _ = Send(guest.Chat, match, (guest.Session.Token, "Empezamos"));

        (long Sequence, Guid Sender, string Text)[] expected =
        [
            (1, host.Session.PlayerId, "Listos"),
            (2, guest.Session.PlayerId, "Empezamos")
        ];
        _ = await ReadHistoryAsync(host.Callbacks, expected.Length);

        Assert.Equal(expected, await ReadHistoryAsync(guest.Callbacks, expected.Length));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesReadChatFaultChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_ConfirmsChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;

        Assert.True(Send(host.Chat, own, (host.Session.Token, "Solo aquí")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesTokenChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesHostChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_ConfirmsTokenChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));

        Assert.True(Send(outsider.Chat, other, (outsider.Session.Token, "Allá")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesSessionChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesOwnChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesText(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));

        Assert.Equal("Solo aquí", (await host.Callbacks.ReadAsync()).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesOutsiderChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesErrorCodeChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesReadAsyncText(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));
        _ = (await host.Callbacks.ReadAsync()).Text;

        Assert.Equal("Solo aquí", (await guest.Callbacks.ReadAsync()).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesChatLobbyChatNotAllowed(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesChatUnauthorized(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesCallbacksText(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));
        _ = (await host.Callbacks.ReadAsync()).Text;
        _ = (await guest.Callbacks.ReadAsync()).Text;

        Assert.Equal("Allá", (await outsider.Callbacks.ReadAsync()).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_OtherMatchesChat(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed,
            ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_OtherMatchesChat2(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_SeparateRoomsAndDepartedPlayers_MatchesOutsiderGuestText(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own)?.ErrorCode;
        _ = ReadChatFault((host.Chat, "malformed-token"), own)?.ErrorCode;
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));
        _ = (await host.Callbacks.ReadAsync()).Text;
        _ = (await guest.Callbacks.ReadAsync()).Text;
        _ = (await outsider.Callbacks.ReadAsync()).Text;

        Assert.Equal("Allá", (await outsiderGuest.Callbacks.ReadAsync()).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_FromAnotherRoom_ReturnsAccessFault(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        ServiceFault? fault = ReadChatFault((outsider.Chat, outsider.Session.Token), own);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed, fault?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_WithMalformedToken_ReturnsUnauthorized(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        ServiceFault? fault = ReadChatFault((host.Chat, "malformed-token"), own);

        Assert.Equal(ServiceErrorCodes.Unauthorized, fault?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_AfterLeavingRoom_ReturnsAccessFault(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        _ = StartChatRoom([outsider, outsiderGuest], inMatch);

        LeaveChatRoom(guest, own);
        ServiceFault? fault = ReadChatFault((guest.Chat, guest.Session.Token), own);

        Assert.Equal(ServiceErrorCodes.LobbyChatNotAllowed, fault?.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_AfterUnauthorizedAttempts_LeavesOwnRoomWithoutExtraCallback(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own);
        _ = ReadChatFault((host.Chat, "malformed-token"), own);
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));
        _ = await host.Callbacks.ReadAsync();
        _ = await guest.Callbacks.ReadAsync();
        _ = await outsider.Callbacks.ReadAsync();
        _ = await outsiderGuest.Callbacks.ReadAsync();

        LeaveChatRoom(guest, own);
        _ = ReadChatFault((guest.Chat, guest.Session.Token), own);

        Assert.False(host.Callbacks.HasPendingMessage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_AfterUnauthorizedAttempts_LeavesOtherRoomWithoutExtraCallback(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        using ChatPlayer outsider = new(server, factory, server.RegisterPlayer());
        using ChatPlayer outsiderGuest = new(server, factory);
        ChatRoom own = StartChatRoom([host, guest], inMatch);
        ChatRoom other = StartChatRoom([outsider, outsiderGuest], inMatch);

        _ = ReadChatFault((outsider.Chat, outsider.Session.Token), own);
        _ = ReadChatFault((host.Chat, "malformed-token"), own);
        _ = Send(host.Chat, own, (host.Session.Token, "Solo aquí"));
        _ = Send(outsider.Chat, other, (outsider.Session.Token, "Allá"));
        _ = await host.Callbacks.ReadAsync();
        _ = await guest.Callbacks.ReadAsync();
        _ = await outsider.Callbacks.ReadAsync();
        _ = await outsiderGuest.Callbacks.ReadAsync();

        LeaveChatRoom(guest, own);
        _ = ReadChatFault((guest.Chat, guest.Session.Token), own);

        Assert.False(outsider.Callbacks.HasPendingMessage);
    }

    private static ServiceFault? ReadChatFault((IChatService Chat, string Token) sender, ChatRoom room)
    {
        return (Record.Exception(() => Send(sender.Chat, room, (sender.Token, "Probando")))
            as FaultException<ServiceFault>)?.Detail;
    }

    private static void LeaveChatRoom(ChatPlayer player, ChatRoom room)
    {
        bool left = room.MatchId is Guid matchId
            ? player.Lobby.LeaveMatch(new MatchLeaveRequest
            {
                MatchId = matchId, LobbyCode = room.Code, SessionToken = player.Session.Token
            })
            : player.Lobby.LeaveLobby(room.Code, player.Session.Token);
        if (!left)
        {
            throw new InvalidOperationException("The fixture could not remove the departing player.");
        }
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_AcceptsMessageInOriginalHost()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.True(chat.WasAcceptedBeforeRestart);
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_DeliversOriginalMessageToSecondRegisteredPlayer()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.Equal("Antes del reinicio", chat.TextBeforeRestart);
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_AcceptsMessageFromSecondRegisteredPlayer()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.True(chat.WasSecondMessageAccepted);
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_AcceptsMessageFromReconnectedHost()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.True(chat.WasHostMessageAccepted);
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_DeliversOrderedHistoryToReconnectedHost()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.Equal(chat.Expected, chat.HostHistory);
    }

    [Fact]
    public async Task SendMatchChat_AfterHostRestart_DeliversOrderedHistoryToSecondRegisteredPlayer()
    {
        ChatRestartObservation chat = await ReadChatAfterHostRestartAsync();

        Assert.Equal(chat.Expected, chat.SecondHistory);
    }

    private static async Task<ChatRestartObservation> ReadChatAfterHostRestartAsync()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            return await ReadChatAfterHostRestartAsync(storage.FullName);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static async Task<ChatRestartObservation> ReadChatAfterHostRestartAsync(string directory)
    {
        using SqliteConnection database = new("Data Source=:memory:");
        database.Open();
        ChatRoom room;
        AuthenticatedSession first;
        AuthenticatedSession second;
        bool beforeAccepted;
        string beforeText;
        using (RecoveryDirectory journal = new(directory))
        await using (LobbyHarness before = await LobbyHarness.StartAsync(database, journal))
        {
            using ChannelFactory<IChatService> chatFactory = CreateChatFactory(before);
            using ChatPlayer host = new(before, chatFactory, before.RegisterPlayer());
            using ChatPlayer other = new(before, chatFactory, before.RegisterPlayer());
            room = StartChatRoom([host, other], inMatch: true);
            first = host.Session;
            second = other.Session;
            beforeAccepted = Send(host.Chat, room, (first.Token, "Antes del reinicio"));
            beforeText = (await other.Callbacks.ReadAsync()).Text;
        }

        using RecoveryDirectory retained = new(directory);
        await using LobbyHarness after = await LobbyHarness.StartAsync(database, retained);
        using ChannelFactory<IChatService> restoredChatFactory = CreateChatFactory(after);
        using ChatPlayer restoredHost = new(after, restoredChatFactory, first);
        using ChatPlayer restoredSecond = new(after, restoredChatFactory, second);
        Reconnect(restoredHost, room);
        Reconnect(restoredSecond, room);

        bool secondAccepted = Send(restoredSecond.Chat, room, (second.Token, "Ya volví"));
        bool hostAccepted = Send(restoredHost.Chat, room, (first.Token, "Bienvenido"));

        (long Sequence, Guid Sender, string Text)[] expected =
        [
            (1, second.PlayerId, "Ya volví"),
            (2, first.PlayerId, "Bienvenido")
        ];
        return new ChatRestartObservation
        {
            WasAcceptedBeforeRestart = beforeAccepted,
            TextBeforeRestart = beforeText,
            WasSecondMessageAccepted = secondAccepted,
            WasHostMessageAccepted = hostAccepted,
            Expected = expected,
            HostHistory = await ReadHistoryAsync(restoredHost.Callbacks, expected.Length),
            SecondHistory = await ReadHistoryAsync(restoredSecond.Callbacks, expected.Length)
        };
    }

    private sealed record ChatRestartObservation
    {
        public required bool WasAcceptedBeforeRestart { get; init; }
        public required string TextBeforeRestart { get; init; }
        public required bool WasSecondMessageAccepted { get; init; }
        public required bool WasHostMessageAccepted { get; init; }
        public required (long Sequence, Guid Sender, string Text)[] Expected { get; init; }
        public required (long Sequence, Guid Sender, string Text)[] HostHistory { get; init; }
        public required (long Sequence, Guid Sender, string Text)[] SecondHistory { get; init; }
    }

    private static void Reconnect(ChatPlayer player, ChatRoom room)
    {
        player.Lobby.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = room.Code, MatchId = TestValue.Require(room.MatchId), SessionToken = player.Session.Token
        });
    }

    private static ChannelFactory<IChatService> CreateChatFactory(LobbyHarness server)
    {
        return server.CreateFactory<IChatService>("/ChatService");
    }

    private static async Task<bool[]> SendBatchAsync((ChatPlayer Player, int Index) sender, ChatRoom room, Task start)
    {
        await start;
        bool[] accepted = new bool[MessagesPerPlayer];
        for (int number = 0; number < MessagesPerPlayer; number++)
        {
            accepted[number] = Send(
                sender.Player.Chat,
                room,
                (sender.Player.Session.Token, $"Mensaje {sender.Index}-{number}"));
        }

        return accepted;
    }

    private static void OpenChatChannels(IEnumerable<ChatPlayer> players)
    {
        foreach (ChatPlayer player in players)
        {
            ((IClientChannel)player.Chat).Open();
        }
    }

    private static async Task<(long Sequence, Guid Sender, string Text)[]> ReadHistoryAsync(
        ChatCallbacks callbacks, int count)
    {
        (long Sequence, Guid Sender, string Text)[] history = new (long, Guid, string)[count];
        for (int index = 0; index < count; index++)
        {
            LobbyChatMessage message = await callbacks.ReadAsync();
            history[index] = (message.Sequence, message.SenderId, message.Text);
        }

        return history;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_InvalidAndModeratedDrafts_ReturnsPublicFaultCodes(bool inMatch)
    {
        var (faults, _) = await InspectRejectionsAsync(inMatch);
        var expected = Enumerable.Repeat(ServiceErrorCodes.InvalidData, faults.Length - 1)
            .Append(ServiceErrorCodes.ChatLanguageBlocked);

        Assert.Equal(expected, faults.Select(fault => fault?.ErrorCode));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_InvalidAndModeratedDrafts_ReturnsPublicMessageKeys(bool inMatch)
    {
        var (faults, keys) = await InspectRejectionsAsync(inMatch);

        Assert.Equal(keys, faults.Select(fault => fault?.MessageKey).Skip(inMatch ? 1 : 0));
    }

    private static async Task<(ServiceFault?[] Faults, string[] Keys)> InspectRejectionsAsync(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatRoom room = StartChatRoom([host, guest], inMatch);
        return ReadRejections(host.Chat, room, host.Session.Token);
    }

    private static (ServiceFault?[] Faults, string[] Keys) ReadRejections(
        IChatService chat, ChatRoom room, string token)
    {
        List<ServiceFault?> faults = [];
        if (room.MatchId.HasValue)
        {
            faults.Add((Record.Exception(() => chat.SendMatchMessage(null!))
                as FaultException<ServiceFault>)?.Detail);
        }

        (string? Text, string Key)[] invalid =
        [
            (null, ServiceMessageKeys.ChatEmpty), ("", ServiceMessageKeys.ChatEmpty),
            ("   ", ServiceMessageKeys.ChatEmpty), ("  \t\r\n", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\nmundo", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\rmundo", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\u0085mundo", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\u2028mundo", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\u2029mundo", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola\u202e", ServiceMessageKeys.ChatInvalidCharacters),
            ("<b>hola</b>", ServiceMessageKeys.ChatInvalidCharacters),
            ("hola 😀", ServiceMessageKeys.ChatInvalidCharacters),
            (new string('a', 31), ServiceMessageKeys.ChatTooLong)
        ];
        foreach ((string? text, _) in invalid)
        {
            faults.Add((Record.Exception(() => Send(chat, room, (token, text)))
                as FaultException<ServiceFault>)?.Detail);
        }

        faults.Add((Record.Exception(() => Send(chat, room, (token, "¡PÉNDEJ0!")))
            as FaultException<ServiceFault>)?.Detail);
        return (faults.ToArray(), invalid.Select(input => input.Key).Append(ServiceMessageKeys.ChatLanguageBlocked)
            .ToArray());
    }

    private static async Task<(string[] Expected, bool[] Accepted, LobbyChatMessage[] Echoes,
        LobbyChatMessage[] Received)> ReadDeliveryAsync((IChatService Chat, string Token) sender,
        ChatRoom room, (ChatCallbacks Host, ChatCallbacks Guest) recipients)
    {
        (string Draft, string Expected)[] valid =
        [
            ("a", "a"), (new string('a', 30), new string('a', 30)),
            ("  ¡Si\u0301, man\u0303ana!  ", "¡Sí, mañana!"),
            ("O'Connor -- ;", "O'Connor -- ;"),
            ("Bien jugado, diputado.", "Bien jugado, diputado."),
            ("Select  a tower :)", "Select  a tower :)"),
            (string.Concat(Enumerable.Repeat("u\u0308", 30)), new string('ü', 30))
        ];
        bool[] accepted = valid.Select(message => Send(sender.Chat, room, (sender.Token, message.Draft))).ToArray();
        List<LobbyChatMessage> echoes = [];
        List<LobbyChatMessage> received = [];
        for (int index = 0; index < valid.Length; index++)
        {
            echoes.Add(await recipients.Host.ReadAsync());
            received.Add(await recipients.Guest.ReadAsync());
        }

        return (valid.Select(message => message.Expected).ToArray(), accepted, echoes.ToArray(), received.ToArray());
    }

    private static bool Send(IChatService chat, ChatRoom room, (string Token, string? Text) message)
    {
        return room.MatchId is Guid matchId
            ? chat.SendMatchMessage(new MatchChatRequest
            {
                LobbyCode = room.Code, MatchId = matchId, SessionToken = message.Token, Text = message.Text!
            })
            : chat.SendMessage(room.Code, message.Text!, message.Token);
    }

    private sealed record ChatRoom(string Code, Guid? MatchId);

    private sealed class ChatPlayer : IDisposable
    {
        private readonly DuplexChannelFactory<ILobbyService> _factory;

        public ChatPlayer(LobbyHarness server, ChannelFactory<IChatService> chatFactory,
            AuthenticatedSession? session = null)
        {
            _factory = server.CreateDuplexFactory<ILobbyService>(Callbacks);
            Lobby = _factory.CreateChannel();
            Chat = chatFactory.CreateChannel();
            Session = session ?? server.Guests.Create();
        }

        public ChatCallbacks Callbacks { get; } = new();
        public ILobbyService Lobby { get; }
        public IChatService Chat { get; }
        public AuthenticatedSession Session { get; }

        public void Dispose()
        {
            ((IClientChannel)Chat).Abort();
            ((IClientChannel)Lobby).Abort();
            _factory.Abort();
        }
    }

    private sealed class ChatCallbacks : ILobbyCallback
    {
        private readonly Channel<LobbyChatMessage> _messages = Channel.CreateUnbounded<LobbyChatMessage>();

        public bool HasPendingMessage => _messages.Reader.TryPeek(out _);

        public void Notify(LobbyNotification notification)
        {
            if (notification.ChatMessage is { } message)
            {
                _messages.Writer.TryWrite(message);
            }
        }

        public async Task<LobbyChatMessage> ReadAsync()
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            return await _messages.Reader.ReadAsync(timeout.Token);
        }
    }
}
