using System.Reflection;

namespace Vertigo.Server.DataAccess.Sql;

internal static class InitialSchema
{
    public static string Inspect(bool allowHistorical)
    {
        int flag = allowHistorical ? 1 : 0;
        return $"DECLARE @AllowHistorical bit = {flag};\n" + Read("001_InspectInitialSchema.sql");
    }

    internal static string InspectWithEmailVerification()
    {
        const string initial = "0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF";
        const string current = "0x85042EA78D70D09DAA766A0798FFF38A6BC634D0CC3837981566BE144D8519AB";
        return Inspect(allowHistorical: false).Replace(initial, current, StringComparison.Ordinal);
    }

    internal static string InspectWithVerifiedAccess()
    {
        const string initial = "0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF";
        const string current = "0x423414A9DBD9078DE8B32DF84594DFD0A031822946F68BC66DAC9AAE2C57475C";
        return Inspect(allowHistorical: false).Replace(initial, current, StringComparison.Ordinal);
    }

    internal static string InspectWithSecurityChanges()
    {
        const string initial = "0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF";
        const string current = "0x23F205D737A0956B0F8143E475224CA427BD797B727FFA402A9BD2A61C0233FE";
        return Inspect(allowHistorical: false).Replace(initial, current, StringComparison.Ordinal);
    }

    internal static string InspectWithSignInVerification()
    {
        const string initial = "0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF";
        const string current = "0x818B7ABA5F1EE8396E43577D784668654E6555A22699DA3C5C24220E01D000BA";
        return Inspect(allowHistorical: false).Replace(initial, current, StringComparison.Ordinal);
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
