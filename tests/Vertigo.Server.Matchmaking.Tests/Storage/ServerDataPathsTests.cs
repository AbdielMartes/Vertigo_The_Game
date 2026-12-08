using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Host.Storage;

namespace Vertigo.Server.Matchmaking.Tests.Storage;

public sealed class ServerDataPathsTests
{
    [Theory]
    [InlineData(null, "Recovery")]
    [InlineData("Datos Vértigo", "Datos Vértigo")]
    public void Resolve_WithRelativeDirectory_UsesLocalApplicationData(string? configuredDirectory, string expectedName)
    {
        string localData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

        string resolved = ServerDataPaths.Resolve(configuredDirectory, "Recovery");

        Assert.Equal(Path.Combine(localData, "Vertigo", "Server", expectedName), resolved);
    }

    [Fact]
    public void Resolve_WithAbsoluteDirectory_MatchesRoot()
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Path.Combine(workspace.FullName, "Recuperación Vértigo");
            string resolved = ServerDataPaths.Resolve(directory, "Recovery");
            string record = Path.Combine(resolved, "partida.json");

            using (RecoveryDirectory recovery = new(resolved))
            {
                RecoveryDirectory.Write(record, "finished");
            }

            using RecoveryDirectory reopened = new(resolved);

            Assert.Equal(directory, reopened.Root);
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Fact]
    public void Resolve_WithAbsoluteDirectory_MatchesRead()
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Path.Combine(workspace.FullName, "Recuperación Vértigo");
            string resolved = ServerDataPaths.Resolve(directory, "Recovery");
            string record = Path.Combine(resolved, "partida.json");

            using (RecoveryDirectory recovery = new(resolved))
            {
                RecoveryDirectory.Write(record, "finished");
            }

            using RecoveryDirectory reopened = new(resolved);

            Assert.Equal("finished", RecoveryDirectory.Read<string>(record));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
