using System;
using Vertigo.Client.Core.Navigation;

namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed class UiNavigationContext
{
    private (Guid PlayerId, NavigationPage Source)? _pendingProfile;

    public INavigator Navigation { get; }
    public UiServices Services { get; }

    public UiNavigationContext(INavigator navigation, UiServices services)
    {
        Navigation = navigation;
        Services = services;
    }

    internal void OpenProfile(Guid? playerId)
    {
        NavigationPage source = Navigation.CurrentPage;
        if (playerId is Guid id && id != Guid.Empty && source is NavigationPage.Social or NavigationPage.Ranking)
        {
            _pendingProfile = (id, source);
            Navigation.NavigateTo(NavigationPage.Profile);
        }
    }

    internal (Guid PlayerId, NavigationPage Source)? TakeProfile()
    {
        (Guid PlayerId, NavigationPage Source)? target = _pendingProfile;
        _pendingProfile = null;
        return target;
    }
}
