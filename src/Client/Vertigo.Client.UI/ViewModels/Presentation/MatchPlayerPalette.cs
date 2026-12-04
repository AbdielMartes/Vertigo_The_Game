using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal static class MatchPlayerPalette
{
    private static readonly IBrush[] SeatColors =
    [
        new ImmutableSolidColorBrush(Color.Parse("#2458A2")),
        new ImmutableSolidColorBrush(Color.Parse("#18745D")),
        new ImmutableSolidColorBrush(Color.Parse("#6A479D")),
        new ImmutableSolidColorBrush(Color.Parse("#9F542B")),
        new ImmutableSolidColorBrush(Color.Parse("#236B81")),
        new ImmutableSolidColorBrush(Color.Parse("#9A4266"))
    ];

    internal static IBrush At(int seat)
    {
        return SeatColors[System.Math.Clamp(seat, 0, SeatColors.Length - 1)];
    }
}
