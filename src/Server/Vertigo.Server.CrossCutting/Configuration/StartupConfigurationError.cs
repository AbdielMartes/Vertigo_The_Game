namespace Vertigo.Server.CrossCutting.Configuration;

public static class StartupConfigurationError
{
    private static readonly object DiagnosticKey = new();

    public static InvalidOperationException Create(string diagnostic)
    {
        InvalidOperationException exception = new(diagnostic);
        exception.Data.Add(DiagnosticKey, diagnostic);
        return exception;
    }

    public static string Describe(InvalidOperationException exception, string fallback)
    {
        return exception.Data[DiagnosticKey] is string diagnostic ? diagnostic : fallback;
    }
}
