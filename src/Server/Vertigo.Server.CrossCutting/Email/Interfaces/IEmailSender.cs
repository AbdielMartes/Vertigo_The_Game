using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.CrossCutting.Email.Interfaces;

public interface IEmailSender
{
    void Send(EmailMessage message, CancellationToken cancellationToken = default);
}
