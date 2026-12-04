using System.Globalization;
using Microsoft.Extensions.Logging;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.DataAccess.Access.Security;

namespace Vertigo.Server.PlayerManagement.Registration.Security;

public sealed class SecurityChangeNotices
{
    private static readonly EventId DeliveryFailed = new(2012, "AccountSecurityNoticeDeliveryFailed");

    private readonly IEmailSender _sender;
    private readonly EmailTemplates _templates;
    private readonly ILogger<SecurityChangeNotices> _logger;

    public SecurityChangeNotices(IEmailSender sender, EmailTemplates templates, ILogger<SecurityChangeNotices> logger)
    {
        _sender = sender;
        _templates = templates;
        _logger = logger;
    }

    internal void Send(PendingSecurityChange change)
    {
        EmailTemplate purpose = change.NewEmail is null ? EmailTemplate.PasswordChanged : EmailTemplate.EmailChanged;
        EmailContent content = _templates.Render(purpose, CultureInfo.GetCultureInfo(change.Language));
        SendTo(change.CurrentEmail, content);
        if (change.NewEmail is { } updated)
        {
            SendTo(updated, content);
        }
    }

    private void SendTo(string recipient, EmailContent content)
    {
        try
        {
            _sender.Send(new EmailMessage(recipient, content));
        }
        catch (EmailDeliveryException)
        {
            _logger.LogWarning(DeliveryFailed,
                "A security notice could not be delivered after a committed account change.");
        }
    }
}
