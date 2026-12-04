namespace Vertigo.Testing;

internal static class TestValue
{
    public static T Require<T>(T? value) where T : class
    {
        return Assert.IsType<T>(value, exactMatch: false);
    }

    public static T Require<T>(T? value) where T : struct
    {
        return Assert.NotNull(value);
    }
}
