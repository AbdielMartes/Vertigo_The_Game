namespace Vertigo.Contracts.Models;

public readonly record struct ChatValidation(string Text, int? Length, string MessageKey)
{
    public bool IsValid => string.IsNullOrEmpty(MessageKey);
}
