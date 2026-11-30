namespace Vertigo.Contracts.Models;

public static class DirectoryPageLimits
{
    public const int DefaultSize = 25;
    public const int MaximumSize = 25;
    public const int TargetPayloadBytes = 32 * 1024;

    public static bool IsValidSize(int size)
    {
        return size > 0 && size <= MaximumSize;
    }
}
