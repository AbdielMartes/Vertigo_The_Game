using Vertigo.Client.Networking.Results;

namespace Vertigo.Client.Networking.Interfaces;

public interface IServiceCaller
{
    ClientResult<TResult> Call<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        TArgument argument)
        where TChannel : class;

    ClientResult<TResult> CallWithoutDatabase<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        TArgument argument)
        where TChannel : class
    {
        return Call(servicePath, operation, argument);
    }

    ClientResult<TResult> CallForSession<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string Token) request)
        where TChannel : class
    {
        return Call(servicePath, operation, request.Argument);
    }
}
