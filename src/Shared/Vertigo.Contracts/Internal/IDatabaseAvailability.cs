namespace Vertigo.Contracts.Internal;

public interface IDatabaseAvailability
{
    bool IsReady { get; }
}
