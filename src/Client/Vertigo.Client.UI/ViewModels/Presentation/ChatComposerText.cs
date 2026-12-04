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
        return state.Sending ? text.Get("Chat.Sending") : Error(text, validation, state.Error);
    }

    internal static string Error(ITextLocalizer text, ChatValidation validation, string error)
    {
        if (string.IsNullOrEmpty(error) && !validation.IsValid
            && validation.MessageKey != ServiceMessageKeys.ChatEmpty)
        {
            error = text.Get(validation.MessageKey);
        }

        return error;
    }
}
