using Avalonia;
using Avalonia.Headless;
using Vertigo.Client.UI;

namespace Vertigo.Client.UnitTests.Interface;

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
