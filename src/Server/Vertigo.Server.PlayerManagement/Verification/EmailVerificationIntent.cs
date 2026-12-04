using System.Globalization;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed record EmailVerificationIntent(EmailVerificationPurpose Purpose, Guid OperationId, string Recipient)
{
    public Guid? AccountId { get; init; }
    public Guid? SessionId { get; init; }
    public CultureInfo Culture { get; init; } = CultureInfo.GetCultureInfo("es");
}
