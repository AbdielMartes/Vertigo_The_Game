using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal static class ChatComposerText
{
    internal static string Counter(ChatValidation validation)
    {
        string length = validation.Length?.ToString() ?? $">{MatchChatRules.MaximumLength}";
        return $"{length}/{MatchChatRules.MaximumLength}";
    }

    internal static string Status(ITextLocalizer text, ChatValidation validation, (bool Sending, string Error) state)
    {
        string status = state.Error;
        if (state.Sending)
        {
            status = text.Get("Chat.Sending");
        }
        else if (string.IsNullOrEmpty(status) && !validation.IsValid
            && validation.MessageKey != ServiceMessageKeys.ChatEmpty)
        {
            status = text.Get(validation.MessageKey);
        }

        return status;
    }
}
