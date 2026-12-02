using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.Matchmaking.Chat.Services;
using Vertigo.Server.Matchmaking.Invitations.Services;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Blocking.Services;
using Vertigo.Server.PlayerManagement.Friendships.Services;
using Vertigo.Server.PlayerManagement.Registration.Services;
using Vertigo.Server.PlayerManagement.Statistics;

namespace Vertigo.Server.Host.Transport;

internal static class ServerNetTcpTransport
{
    internal static void ConfigureListener(IWebHostBuilder host, ServerNetworkSettings network)
    {
        AddressFamily family = network.ListenAddress.AddressFamily;
        if ((family == AddressFamily.InterNetwork && !Socket.OSSupportsIPv4)
            || (family == AddressFamily.InterNetworkV6 && !Socket.OSSupportsIPv6))
        {
            throw StartupConfigurationError.Create("The operating system does not support the configured IP family.");
        }

        // Keep the validated NetTCP listener as the only listener.
        IConfiguration endpointConfiguration = new ConfigurationBuilder().Build();
        host.ConfigureKestrel(options => options.Configure(endpointConfiguration));
        host.PreferHostingUrls(false);
        host.UseNetTcp(network.ListenAddress, network.Port);
    }

    internal static void ConfigureServices(IServiceBuilder services, ILogger<ServiceDispatchErrors> dispatchLogger,
        X509Certificate2 certificate)
    {
        NetTcpBinding binding = CreateBinding();
        services.AddService<AccountService>()
            .AddServiceEndpoint<AccountService, IAccountService>(binding, ServiceEndpoints.AccountServicePath);
        services.AddService<AuthenticationService>()
            .AddServiceEndpoint<AuthenticationService, IAuthService>(binding, ServiceEndpoints.AuthServicePath);
        services.AddService<StatisticsService>()
            .AddServiceEndpoint<StatisticsService, IStatisticsService>(binding, ServiceEndpoints.StatisticsServicePath);
        services.AddService<BlockedPlayerService>()
            .AddServiceEndpoint<BlockedPlayerService, IBlockedPlayerService>(
                binding, ServiceEndpoints.BlockedPlayerServicePath);
        services.AddService<FriendshipService>()
            .AddServiceEndpoint<FriendshipService, IFriendshipService>(binding, ServiceEndpoints.FriendshipServicePath);
        services.AddService<FriendshipNotificationService>()
            .AddServiceEndpoint<FriendshipNotificationService, IFriendshipNotificationService>(
                binding, ServiceEndpoints.FriendshipNotificationServicePath);
        services.AddService<ChatService>()
            .AddServiceEndpoint<ChatService, IChatService>(binding, ServiceEndpoints.ChatServicePath);
        services.AddService<LobbyService>()
            .AddServiceEndpoint<LobbyService, ILobbyService>(binding, ServiceEndpoints.LobbyServicePath);
        services.AddService<LobbyInvitationService>()
            .AddServiceEndpoint<LobbyInvitationService, ILobbyInvitationService>(
                binding, ServiceEndpoints.LobbyInvitationServicePath);
        ConfigureServiceHost<AccountService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<AuthenticationService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<StatisticsService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<BlockedPlayerService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<FriendshipService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<FriendshipNotificationService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<ChatService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<LobbyService>(services, dispatchLogger, certificate);
        ConfigureServiceHost<LobbyInvitationService>(services, dispatchLogger, certificate);
    }

    internal static NetTcpBinding CreateBinding()
    {
        NetTcpBinding binding = new(SecurityMode.Transport);
        binding.MaxReceivedMessageSize = NetTcpLimits.MaxReceivedMessageSize;
        binding.MaxBufferSize = NetTcpLimits.MaxBufferSize;
        binding.MaxBufferPoolSize = NetTcpLimits.MaxBufferPoolSize;
        binding.ReaderQuotas = NetTcpLimits.CreateReaderQuotas();
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        binding.Security.Transport.ProtectionLevel = ProtectionLevel.EncryptAndSign;
        binding.Security.Transport.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
        return binding;
    }

    private static void ConfigureServiceHost<T>(IServiceBuilder services, ILogger<ServiceDispatchErrors> logger,
        X509Certificate2 certificate) where T : class
    {
        services.ConfigureServiceHostBase<T>(host =>
        {
            host.Credentials.ServiceCertificate.Certificate = certificate;
            ConfigureSerializers(host.Description);
            host.Description.Behaviors.Add(new ServiceDispatchErrors(logger));
        });
    }

    internal static void ConfigureSerializers(ServiceDescription description)
    {
        foreach (ServiceEndpoint endpoint in description.Endpoints)
        {
            foreach (OperationDescription operation in endpoint.Contract.Operations)
            {
                DataContractSerializerOperationBehavior? serializer =
                    operation.OperationBehaviors.OfType<DataContractSerializerOperationBehavior>().FirstOrDefault();
                if (serializer is not null)
                {
                    serializer.MaxItemsInObjectGraph = NetTcpLimits.MaxItemsInObjectGraph;
                }
            }
        }
    }
}
