using System.Collections.Concurrent;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.Matchmaking.Tests.Email.Fakes;

internal sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    internal IReadOnlyList<EmailMessage> Messages
    {
        get
        {
            return _messages.ToArray();
        }
    }

    internal EmailDeliveryException? Failure { get; init; }

    public void Send(EmailMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Failure is not null)
        {
            throw Failure;
        }

        _messages.Enqueue(message);
    }
}
