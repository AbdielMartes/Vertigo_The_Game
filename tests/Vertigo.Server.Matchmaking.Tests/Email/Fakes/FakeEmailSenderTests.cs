using System.Globalization;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;

namespace Vertigo.Server.Matchmaking.Tests.Email.Fakes;

public sealed class FakeEmailSenderTests
{
    [Fact]
    public void Send_UsingFake_ReusesSingle()
    {
        FakeEmailSender fake = new();
        IEmailSender sender = fake;
        EmailMessage message = CreateMessage();

        sender.Send(message);

        Assert.Same(message, fake.Messages.First());
    }

    [Fact]
    public void Send_UsingFake_HasOneMessages()
    {
        FakeEmailSender fake = new();
        IEmailSender sender = fake;
        EmailMessage message = CreateMessage();

        sender.Send(message);

        Assert.Single(fake.Messages);
    }

    [Fact]
    public void Send_WithSimulatedAuthenticationFailure_ThrowsEmailDeliveryException()
    {
        EmailDeliveryException failure = new(EmailDeliveryFailure.Authentication, 535);
        FakeEmailSender fake = new() { Failure = failure };
        IEmailSender sender = fake;
        EmailMessage message = CreateMessage();

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(
            () => sender.Send(message));
    }

    [Fact]
    public void Send_WithSimulatedAuthenticationFailure_ReusesError()
    {
        EmailDeliveryException failure = new(EmailDeliveryFailure.Authentication, 535);
        FakeEmailSender fake = new() { Failure = failure };
        IEmailSender sender = fake;
        EmailMessage message = CreateMessage();

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(message)))!;

        Assert.Same(failure, error);
    }

    [Fact]
    public void Send_WithSimulatedAuthenticationFailure_LeavesEmptyMessages()
    {
        EmailDeliveryException failure = new(EmailDeliveryFailure.Authentication, 535);
        FakeEmailSender fake = new() { Failure = failure };
        IEmailSender sender = fake;
        EmailMessage message = CreateMessage();

        _ = (EmailDeliveryException)(Record.Exception(() => sender.Send(message)))!;

        Assert.Empty(fake.Messages);
    }

    private static EmailMessage CreateMessage()
    {
        EmailTemplates templates = new();
        EmailContent content = templates.Render(EmailTemplate.PasswordChanged, CultureInfo.InvariantCulture);
        return new EmailMessage("player@example.test", content);
    }
}
