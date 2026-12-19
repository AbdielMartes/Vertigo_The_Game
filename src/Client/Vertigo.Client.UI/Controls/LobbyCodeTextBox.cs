using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Controls;

public sealed class LobbyCodeTextBox : LimitedTextBox
{
    public LobbyCodeTextBox()
    {
        MaxLength = LobbyCodeRules.Length;
        IsOversizedPasteRejected = true;
    }

    protected override void InsertInput(string input)
    {
        if (LobbyCodeRules.AreCharactersValid(input))
        {
            base.InsertInput(input.ToUpperInvariant());
        }
    }
}
