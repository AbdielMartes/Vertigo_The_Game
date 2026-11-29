namespace Vertigo.Server.CrossCutting.Email.Exceptions;

public enum EmailDeliveryFailure
{
    Connection,
    Authentication,
    Timeout,
    RecipientRejected,
    Send
}
