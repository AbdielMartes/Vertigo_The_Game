using System.ServiceModel;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class ServiceCallerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Call_IncompleteServiceFault_RejectsIsSuccess(bool emptyDetail)
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault? detail = emptyDetail ? new ServiceFault() : null;

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail!), string.Empty);

        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Call_IncompleteServiceFault_MatchesFailureUnexpected(bool emptyDetail)
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault? detail = emptyDetail ? new ServiceFault() : null;

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail!), string.Empty);

        Assert.Equal(FailureKind.Unexpected, result.Failure);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Call_IncompleteServiceFault_LeavesMessageKeyEmpty(bool emptyDetail)
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault? detail = emptyDetail ? new ServiceFault() : null;

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail!), string.Empty);

        Assert.Empty(result.MessageKey);
    }

    [Fact]
    public void Call_DeclaredFault_MatchesFailureBusiness()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.InvalidData,
            MessageKey = ServiceMessageKeys.InvalidData
        };

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail), string.Empty);

        Assert.Equal(FailureKind.Business, result.Failure);
    }

    [Fact]
    public void Call_DeclaredFault_MatchesErrorCodeInvalidData()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.InvalidData,
            MessageKey = ServiceMessageKeys.InvalidData
        };

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail), string.Empty);

        Assert.Equal(ServiceErrorCodes.InvalidData, result.ErrorCode);
    }

    [Fact]
    public void Call_DeclaredFault_MatchesMessageKeyInvalidData()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.InvalidData,
            MessageKey = ServiceMessageKeys.InvalidData
        };

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath,
            (_, _) => throw new FaultException<ServiceFault>(detail), string.Empty);

        Assert.Equal(ServiceMessageKeys.InvalidData, result.MessageKey);
    }

    [Fact]
    public void Call_TypedQuotaFailure_UsesMessageLimit()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));

        ClientResult<string> result = caller.Call<IStatisticsService, string, string>(
            ServiceEndpoints.StatisticsServicePath, RejectQuota, string.Empty);

        Assert.Equal(FailureKind.MessageLimit, result.Failure);
    }

    [Fact]
    public void Call_MutationTimesOut_MatchesCalls()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        int calls = 0;

        _ = caller.Call<IAuthService, string, bool>(
            ServiceEndpoints.AuthServicePath, TimeOutLogout, string.Empty);

        Assert.Equal(1, calls);

        bool TimeOutLogout(IAuthService channel, string token)
        {
            calls++;
            throw new TimeoutException("The response was not received.");
        }
    }

    [Fact]
    public void Call_MutationTimesOut_MatchesFailure()
    {
        ServiceCaller caller = new(new ClientNetTcpTransport("127.0.0.1", 1));
        int calls = 0;

        ClientResult<bool> result = caller.Call<IAuthService, string, bool>(
            ServiceEndpoints.AuthServicePath, TimeOutLogout, string.Empty);

        Assert.Equal(FailureKind.Timeout, result.Failure);

        bool TimeOutLogout(IAuthService channel, string token)
        {
            calls++;
            throw new TimeoutException("The response was not received.");
        }
    }

    private static string RejectQuota(IStatisticsService service, string argument)
    {
        throw new CommunicationException("Test receiver rejection.", new QuotaExceededException("Test quota."));
    }
}
