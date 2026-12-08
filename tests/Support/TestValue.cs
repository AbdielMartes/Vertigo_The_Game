namespace Vertigo.Testing;

internal static class TestValue
{
    public static T Require<T>(T? value) where T : class
    {
        return value ?? throw new InvalidOperationException("A reference required by the test fixture was missing.");
    }

    public static T Require<T>(T? value) where T : struct
    {
        return value ?? throw new InvalidOperationException("A value required by the test fixture was missing.");
    }
}
