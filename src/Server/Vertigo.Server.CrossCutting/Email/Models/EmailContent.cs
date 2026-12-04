namespace Vertigo.Server.CrossCutting.Email.Models;

public sealed class EmailContent
{
    public const string BrandIllustrationContentId = "vertigo-verification-blueprint@vertigo.invalid";

    public string Subject { get; }
    public string PlainText { get; }
    public string Html { get; }
    public bool IncludesBrandIllustration { get; init; }

    public EmailContent(string subject, string plainText, string html)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(plainText);
        ArgumentException.ThrowIfNullOrWhiteSpace(html);

        if (subject.Any(char.IsControl))
        {
            throw new ArgumentException("The email subject must be a single header line.", nameof(subject));
        }

        Subject = subject;
        PlainText = plainText;
        Html = html;
    }
}
