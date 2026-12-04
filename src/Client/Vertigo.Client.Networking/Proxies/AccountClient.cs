using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class AccountClient : IAccountClient
{
    private readonly IServiceCaller _serviceCaller;

    public AccountClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<bool> RegisterAccount(AccountRegistration request)
    {
        return _serviceCaller.Call<IAccountService, AccountRegistration, bool>(
            ServiceEndpoints.AccountServicePath,
            RegisterAccountOperation,
            request);
    }

    public ClientResult<bool> ChangePassword(PasswordChange change, string sessionToken)
    {
        return _serviceCaller.CallForSession<IAccountService, (PasswordChange, string), bool>(
            ServiceEndpoints.AccountServicePath,
            (channel, args) => channel.ChangePassword(args.Item1, args.Item2),
            ((change, sessionToken), sessionToken));
    }

    public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string sessionToken)
    {
        return _serviceCaller.CallForSession<IAccountService, (ProfileUpdate Profile, string Token), bool>(
            ServiceEndpoints.AccountServicePath,
            (channel, args) => channel.UpdateProfile(args.Profile, args.Token),
            ((profile, sessionToken), sessionToken));
    }

    public ClientResult<bool> RevokeDeviceTrust(string sessionToken)
    {
        return _serviceCaller.CallForSession<IAccountService, string, bool>(
                ServiceEndpoints.AccountServicePath, static (channel, token) => channel.RevokeDeviceTrust(token),
                (sessionToken, sessionToken));
    }

    public ClientResult<AccessChallenge> BeginRegistration(AccountRegistration registration)
    {
        return _serviceCaller.Call<IAccountService, AccountRegistration, AccessChallenge>(
                ServiceEndpoints.AccountServicePath, static (client, value) => client.BeginRegistration(value),
                    registration);
    }

    public ClientResult<bool> ConfirmRegistration(AccessConfirmation confirmation)
    {
        return _serviceCaller.Call<IAccountService, AccessConfirmation, bool>(
                ServiceEndpoints.AccountServicePath, static (client, value) => client.ConfirmRegistration(value),
                    confirmation);
    }


    public ClientResult<AccountSecurityStatus> GetAccountSecurity(string token)
    {
        return _serviceCaller.CallForSession<IAccountService, string, AccountSecurityStatus>(
                ServiceEndpoints.AccountServicePath, static (channel, value) => channel.GetAccountSecurity(value),
                    (token, token));
    }

    public ClientResult<AccountSecurityStep> BeginPasswordChange(PasswordChange change, string token)
    {
        return CallSecurity<PasswordChange, AccountSecurityStep>((change, token), static (channel, request) => channel
            .BeginPasswordChange(request.Value, request.Token));
    }

    public ClientResult<AccountSecurityStep> BeginEmailChange(EmailChange change, string token)
    {
        return CallSecurity<EmailChange, AccountSecurityStep>((change, token), static (channel, request) => channel
            .BeginEmailChange(request.Value, request.Token));
    }

    public ClientResult<AccountSecurityStep> ConfirmSecurityChange(AccessConfirmation confirmation, string token)
    {
        return CallSecurity<AccessConfirmation, AccountSecurityStep>((confirmation, token), static (channel,
            request) => channel.ConfirmSecurityChange(request.Value, request.Token));
    }

    public ClientResult<AccountSecurityStep> ResendSecurityChange(Guid operationId, string token)
    {
        return CallSecurity<Guid, AccountSecurityStep>((operationId, token), static (channel, request) => channel
            .ResendSecurityChange(request.Value, request.Token));
    }

    public ClientResult<bool> CancelSecurityChange(Guid operationId, string token)
    {
        return CallSecurity<Guid, bool>((operationId, token), static (channel, request) => channel.CancelSecurityChange(
            request.Value, request.Token));
    }

    private static bool RegisterAccountOperation(IAccountService channel, AccountRegistration request)
    {
        return channel.RegisterAccount(request);
    }

    private ClientResult<TResult> CallSecurity<TValue, TResult>((TValue Value, string Token) request,
        Func<IAccountService, (TValue Value, string Token), TResult> call)
    {
        return _serviceCaller.CallForSession(ServiceEndpoints.AccountServicePath, call, (request, request.Token));
    }
}
