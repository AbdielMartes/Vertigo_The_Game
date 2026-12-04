namespace Vertigo.Contracts.Internal;

public interface IMatchSessionStarter
{
    MatchCreation Start(MatchStartRequest request);
}
