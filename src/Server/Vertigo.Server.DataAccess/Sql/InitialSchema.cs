using System.Reflection;

namespace Vertigo.Server.DataAccess.Sql;

internal static class InitialSchema
{
    public static string Inspect(bool allowHistorical)
    {
        int flag = allowHistorical ? 1 : 0;
        return $"DECLARE @AllowHistorical bit = {flag};\n" + Read("001_InspectInitialSchema.sql");
    }

    public static string Apply()
    {
        string create = Read("002_CreateInitialSchema.sql");
        string adopt = Read("003_AdoptHistoricalSchema.sql");
        string normalizeLegacy = Read("004_NormalizeLegacyKeyVariant.sql");
        return Inspect(allowHistorical: true) + $"""
            IF @HasApplicationTables = 0
            BEGIN
            {create}
            END
            ELSE
            BEGIN
            {adopt}
                IF @AdoptLegacyKeyVariant = 1
                BEGIN
                {normalizeLegacy}
                END;
            END;
            """;
    }

    private static string Read(string file)
    {
        Assembly assembly = typeof(InitialSchema).Assembly;
        using Stream stream = assembly.GetManifestResourceStream($"Vertigo.Server.DataAccess.Sql.{file}")
            ?? throw new InvalidOperationException("The embedded Vértigo schema script is unavailable.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
