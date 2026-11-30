namespace Vertigo.Server.Host.Storage;

internal static class ServerDataPaths
{
    private static readonly string LocalData = Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

    public static string Resolve(string? configuredDirectory, string defaultDirectory)
    {
        string directory = string.IsNullOrWhiteSpace(configuredDirectory) ? defaultDirectory : configuredDirectory;
        if (!Path.IsPathFullyQualified(directory))
        {
            if (!Path.IsPathFullyQualified(LocalData))
            {
                throw new InvalidOperationException(
                    "Local application data is unavailable. Configure an absolute path.");
            }

            string dataRoot = Path.Combine(LocalData, "Vertigo", "Server");
            directory = Path.GetFullPath(directory, dataRoot);
        }

        return Path.GetFullPath(directory);
    }
}
