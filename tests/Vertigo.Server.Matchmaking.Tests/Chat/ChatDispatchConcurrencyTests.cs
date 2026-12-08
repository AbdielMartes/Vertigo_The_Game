using Vertigo.Testing;
using System.Collections.Concurrent;
using System.Reflection;
using CoreWCF;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Lobbies;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Chat;

public sealed class ChatDispatchConcurrencyTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task PublishChatMessage_SlowCallback_ConfirmsWaitAsync()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<long> sequences = new();
        Callback slow = new(message =>
        {
            if (message.Sequence == 1)
            {
                entered.TrySetResult();
                if (!release.Wait(Deadline))
                {
                    throw new TimeoutException("Controlled callback timed out.");
                }
            }

            sequences.Enqueue(message.Sequence);
        });
        LobbyChatMessage first = AddRoom(service, "ABC234", slow);
        long otherSequence = 0;
        LobbyChatMessage other = AddRoom(service, "DEF234", new Callback(message => otherSequence = message.Sequence));
        Task<bool> dispatch = Task.Run(() => service.PublishChatMessage(first));
        await entered.Task.WaitAsync(Deadline);

        Task<bool> follows = Task.Run(() => service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
        try
        {
            Assert.True(await Task.Run(() => service.PublishChatMessage(other)).WaitAsync(Deadline));
        }
        finally
        {
            release.Set();
        }

        _ = await Task.WhenAll(dispatch, follows).WaitAsync(Deadline);
    }

    [Fact]
    public async Task PublishChatMessage_SlowCallback_LeavesEmptySequences()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<long> sequences = new();
        Callback slow = new(message =>
        {
            if (message.Sequence == 1)
            {
                entered.TrySetResult();
                if (!release.Wait(Deadline))
                {
                    throw new TimeoutException("Controlled callback timed out.");
                }
            }

            sequences.Enqueue(message.Sequence);
        });
        LobbyChatMessage first = AddRoom(service, "ABC234", slow);
        long otherSequence = 0;
        LobbyChatMessage other = AddRoom(service, "DEF234", new Callback(message => otherSequence = message.Sequence));
        Task<bool> dispatch = Task.Run(() => service.PublishChatMessage(first));
        await entered.Task.WaitAsync(Deadline);

        Task<bool> follows = Task.Run(() => service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
        try
        {
            _ = await Task.Run(() => service.PublishChatMessage(other)).WaitAsync(Deadline);

            Assert.Empty(sequences);
        }
        finally
        {
            release.Set();
        }

        _ = await Task.WhenAll(dispatch, follows).WaitAsync(Deadline);
    }

    [Fact]
    public async Task PublishChatMessage_SlowCallback_MatchesOtherSequence()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<long> sequences = new();
        Callback slow = new(message =>
        {
            if (message.Sequence == 1)
            {
                entered.TrySetResult();
                if (!release.Wait(Deadline))
                {
                    throw new TimeoutException("Controlled callback timed out.");
                }
            }

            sequences.Enqueue(message.Sequence);
        });
        LobbyChatMessage first = AddRoom(service, "ABC234", slow);
        long otherSequence = 0;
        LobbyChatMessage other = AddRoom(service, "DEF234", new Callback(message => otherSequence = message.Sequence));
        Task<bool> dispatch = Task.Run(() => service.PublishChatMessage(first));
        await entered.Task.WaitAsync(Deadline);

        Task<bool> follows = Task.Run(() => service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
        try
        {
            _ = await Task.Run(() => service.PublishChatMessage(other)).WaitAsync(Deadline);

            Assert.Equal(1, otherSequence);
        }
        finally
        {
            release.Set();
        }

        _ = await Task.WhenAll(dispatch, follows).WaitAsync(Deadline);
    }

    [Fact]
    public async Task PublishChatMessage_SlowCallback_AllResult()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<long> sequences = new();
        Callback slow = new(message =>
        {
            if (message.Sequence == 1)
            {
                entered.TrySetResult();
                if (!release.Wait(Deadline))
                {
                    throw new TimeoutException("Controlled callback timed out.");
                }
            }

            sequences.Enqueue(message.Sequence);
        });
        LobbyChatMessage first = AddRoom(service, "ABC234", slow);
        long otherSequence = 0;
        LobbyChatMessage other = AddRoom(service, "DEF234", new Callback(message => otherSequence = message.Sequence));
        Task<bool> dispatch = Task.Run(() => service.PublishChatMessage(first));
        await entered.Task.WaitAsync(Deadline);

        Task<bool> follows = Task.Run(() => service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
        try
        {
            _ = await Task.Run(() => service.PublishChatMessage(other)).WaitAsync(Deadline);
        }
        finally
        {
            release.Set();
        }

        bool[] result = await Task.WhenAll(dispatch, follows).WaitAsync(Deadline);

        Assert.DoesNotContain(false, result);
    }

    [Fact]
    public async Task PublishChatMessage_SlowCallback_MatchesSequences()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<long> sequences = new();
        Callback slow = new(message =>
        {
            if (message.Sequence == 1)
            {
                entered.TrySetResult();
                if (!release.Wait(Deadline))
                {
                    throw new TimeoutException("Controlled callback timed out.");
                }
            }

            sequences.Enqueue(message.Sequence);
        });
        LobbyChatMessage first = AddRoom(service, "ABC234", slow);
        long otherSequence = 0;
        LobbyChatMessage other = AddRoom(service, "DEF234", new Callback(message => otherSequence = message.Sequence));
        Task<bool> dispatch = Task.Run(() => service.PublishChatMessage(first));
        await entered.Task.WaitAsync(Deadline);

        Task<bool> follows = Task.Run(() => service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
        try
        {
            _ = await Task.Run(() => service.PublishChatMessage(other)).WaitAsync(Deadline);
        }
        finally
        {
            release.Set();
        }

        _ = await Task.WhenAll(dispatch, follows).WaitAsync(Deadline);

        Assert.Equal(new long[] { 1, 2 }, sequences);
    }

    [Fact]
    public async Task PublishChatMessage_CallbackFails_ConfirmsPublishChatMessage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        List<long> sequences = new();
        Callback failed = new(_ => throw new CommunicationException("Controlled callback failure."));
        Callback peer = new(message => sequences.Add(message.Sequence));
        LobbyChatMessage first = AddRoom(service, "ABC234", failed, peer);

        Assert.True(service.PublishChatMessage(first));
    }

    [Fact]
    public async Task PublishChatMessage_CallbackFails_ConfirmsLobbyCodePublishChatMessage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        List<long> sequences = new();
        Callback failed = new(_ => throw new CommunicationException("Controlled callback failure."));
        Callback peer = new(message => sequences.Add(message.Sequence));
        LobbyChatMessage first = AddRoom(service, "ABC234", failed, peer);

        _ = service.PublishChatMessage(first);

        Assert.True(service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        }));
    }

    [Fact]
    public async Task PublishChatMessage_CallbackFails_MatchesSequences()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        LobbyService service = host.Services.GetRequiredService<LobbyService>();
        List<long> sequences = new();
        Callback failed = new(_ => throw new CommunicationException("Controlled callback failure."));
        Callback peer = new(message => sequences.Add(message.Sequence));
        LobbyChatMessage first = AddRoom(service, "ABC234", failed, peer);

        _ = service.PublishChatMessage(first);
        _ = service.PublishChatMessage(new LobbyChatMessage
        {
            LobbyCode = first.LobbyCode,
            SenderId = first.SenderId,
            Text = "Second"
        });

        Assert.Equal(new long[] { 1, 2 }, sequences);
    }

    private static LobbyChatMessage AddRoom(LobbyService service, string code, params Callback[] callbacks)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var directory = TestValue.Require(
            typeof(LobbyService).GetField("_lobbies", Flags)?.GetValue(service) as Dictionary<string, LobbyState>);
        Guid host = Guid.NewGuid();
        LobbyState lobby = new(new LobbySettings
        {
            LobbyCode = code, HostPlayerId = host, MaxPlayers = 2, IsPublic = true,
            CreatedAtUtc = DateTimeOffset.UnixEpoch
        });
        for (int index = 0; index < callbacks.Length; index++)
        {
            Guid player = index == 0 ? host : Guid.NewGuid();
            lobby.AddOrReplace(new LobbyConnection(new LobbyMember { PlayerId = player, IsGuest = true },
                callbacks[index], index.ToString()));
        }

        directory.Add(code, lobby);
        return new LobbyChatMessage { LobbyCode = code, SenderId = host, Text = "First" };
    }

    private sealed class Callback(Action<LobbyChatMessage> receive) : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
            receive(TestValue.Require(notification.ChatMessage));
        }
    }
}
