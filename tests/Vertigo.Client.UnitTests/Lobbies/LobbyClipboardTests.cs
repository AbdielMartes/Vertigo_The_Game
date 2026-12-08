using Vertigo.Client.UI.Views;

namespace Vertigo.Client.UnitTests.Lobbies;

public sealed class LobbyClipboardTests
{
    [Fact]
    public async Task TryCopy_ClipboardAvailable_ConfirmsCopied()
    {
        string? written = null;
        bool copied = await LobbyView.TryCopyAsync("ABC234", text =>
        {
            written = text;
            return Task.CompletedTask;
        });

        Assert.True(copied);
    }

    [Fact]
    public async Task TryCopy_ClipboardAvailable_MatchesWritten()
    {
        string? written = null;
        bool copied = await LobbyView.TryCopyAsync("ABC234", text =>
        {
            written = text;
            return Task.CompletedTask;
        });

        Assert.Equal("ABC234", written);
    }

    [Fact]
    public async Task TryCopy_ClipboardUnavailableOrFails_ReportsUnavailableClipboard()
    {
        Assert.False(await LobbyView.TryCopyAsync("ABC234", null));
    }

    [Fact]
    public async Task TryCopy_ClipboardUnavailableOrFails_ReportsClipboardFailure()
    {
        Assert.False(await LobbyView.TryCopyAsync("ABC234", _ => Task.FromException(new InvalidOperationException())));
    }
}
