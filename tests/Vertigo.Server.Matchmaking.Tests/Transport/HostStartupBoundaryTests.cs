using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class HostStartupBoundaryTests
{
    [Theory]
    [InlineData("foreign-address", "running the NetTCP host")]
    [InlineData("occupied-port", "NetTCP port is already in use")]
    [InlineData("missing-pfx", "was not found")]
    [InlineData("wrong-pfx-password", "Unable to import the PFX")]
    public async Task StartHost_InvalidListenerOrCertificate_RejectsWithoutOpeningEndpoint(
        string scenario, string expectedDiagnostic)
    {
        using TestCertificates certificates = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        try
        {
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            bool occupied = scenario == "occupied-port";
            if (!occupied)
            {
                listener.Stop();
            }

            ProcessStartInfo start = ConfigureHost(directory.FullName, scenario, port);
            ConfigureCertificate(start, certificates, scenario);

            var (status, log) = await RunHostAsync(start, directory.FullName);
            using TcpClient client = new();
            bool listenerPreserved = occupied && ConnectToListener(client, port) && listener.Pending();
            bool opened = log.Contains("Transport Started.", StringComparison.OrdinalIgnoreCase);

            Assert.Equal((1, true, false, occupied), (status,
                log.Contains(expectedDiagnostic, StringComparison.OrdinalIgnoreCase), opened, listenerPreserved));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static ProcessStartInfo ConfigureHost(string directory, string scenario, int port)
    {
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
            ?? Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? string.Empty, "dotnet");
        ProcessStartInfo start = new(dotnet)
        {
            WorkingDirectory = directory, UseShellExecute = false, RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Vertigo.Server.Host.dll"));
        start.Environment.Clear();
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["Logging__Directory"] = directory;
        start.Environment["MatchRecovery__Directory"] = Path.Combine(directory, "Recovery");
        start.Environment["Network__ListenAddress"] = scenario == "foreign-address" ? "192.0.2.213" : "127.0.0.1";
        start.Environment["Network__Port"] = port.ToString(CultureInfo.InvariantCulture);
        start.Environment["ConnectionStrings__VertigoDb"] =
            "Server=127.0.0.1,1;Database=VertigoStartupLab;User ID=fixture;Password=fixture;Connect Timeout=1";
        start.Environment["Email__Smtp__Host"] = "127.0.0.1";
        start.Environment["Email__Smtp__Port"] = "1";
        start.Environment["Email__Smtp__Security"] = "DevelopmentLoopback";
        start.Environment["Email__Smtp__SenderAddress"] = "fixture@example.test";
        start.Environment["Email__Smtp__SenderName"] = "Vertigo Lab";
        start.Environment["Email__Verification__HmacKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return start;
    }

    private static void ConfigureCertificate(ProcessStartInfo start, TestCertificates certificates, string scenario)
    {
        string syntheticPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        start.Environment["Network__Certificate__Path"] = scenario == "missing-pfx"
            ? Path.Combine(start.WorkingDirectory, "missing.pfx") : certificates.SavePfx(syntheticPassword);
        start.Environment["Network__Certificate__Password"] = scenario == "wrong-pfx-password"
            ? new string('x', 24) : syntheticPassword;
    }

    private static async Task<(int StatusCode, string Log)> RunHostAsync(ProcessStartInfo start, string directory)
    {
        using Process host = Process.Start(start)
            ?? throw new InvalidOperationException("The test host did not start.");
        Task<string> output = host.StandardOutput.ReadToEndAsync();
        Task<string> errors = host.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(18));
        try
        {
            await host.WaitForExitAsync(timeout.Token);
            string log = string.Join('\n', Directory.GetFiles(directory, "*.log", SearchOption.AllDirectories)
                .Select(File.ReadAllText));
            return (host.ExitCode, await output + await errors + log);
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill();
                await host.WaitForExitAsync();
            }
        }
    }

    private static bool ConnectToListener(TcpClient client, int port)
    {
        client.Connect(IPAddress.Loopback, port);
        return client.Connected;
    }
}
