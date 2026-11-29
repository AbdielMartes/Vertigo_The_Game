using System.Net.Mail;

namespace Vertigo.Server.CrossCutting.Email.Models;

public sealed class EmailMessage
{
    public string Recipient { get; }
    public EmailContent Content { get; }

    public EmailMessage(string recipient, EmailContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!IsMailboxAddress(recipient))
        {
            throw new ArgumentException("The recipient must be a single mailbox address.", nameof(recipient));
        }

        Recipient = recipient;
        Content = content;
    }

    public static bool IsMailboxAddress(string address)
    {
        return !string.IsNullOrWhiteSpace(address)
            && !address.Any(char.IsControl)
            && MailAddress.TryCreate(address, out MailAddress? mailbox)
            && string.Equals(address, mailbox.Address, StringComparison.Ordinal);
    }
}
