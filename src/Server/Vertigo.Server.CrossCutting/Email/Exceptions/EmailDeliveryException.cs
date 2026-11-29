namespace Vertigo.Server.CrossCutting.Email.Exceptions;

public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryFailure Failure { get; }
    public int? SmtpStatusCode { get; }

    public EmailDeliveryException(EmailDeliveryFailure failure, int? smtpStatusCode = null)
        : base("The email delivery operation failed.")
    {
        Failure = failure;
        SmtpStatusCode = smtpStatusCode;
    }
}
