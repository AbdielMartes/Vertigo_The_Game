namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class QuotaProbe : IQuotaProbe
{
    public int ReadBytes(byte[] items)
    {
        return items.Length;
    }

    public int ReadItems(List<string> items)
    {
        return items.Count;
    }
}
