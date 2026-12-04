using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Sessions.Trust;

namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed record AccessContext(ISessionCoordinator Sessions, UiNavigationContext Ui, PlayerSession PlayerSession)
{
    public DeviceTrustStore? DeviceTrust { get; init; }
}
