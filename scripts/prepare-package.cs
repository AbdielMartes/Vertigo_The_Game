#:property PublishAot=false
using System.Text.Json;
using System.Xml.Linq;

try
{
    if (args is not [string application, string rid, string staging, string assets])
    {
        throw new ArgumentException("Expected application, RID, staging directory and project.assets.json.");
    }

    string assembly = application == "client" ? "Vertigo.Client.UI" : "Vertigo.Server.Host";
    string executable = rid.StartsWith("win-", StringComparison.Ordinal) ? assembly + ".exe" : assembly;
    if (!File.Exists(Path.Combine(staging, executable)))
    {
        throw new InvalidDataException("Published executable is missing.");
    }

    VerifyRuntime(staging, assembly, application == "server");
    VerifyPublishFiles(staging, executable, assembly);
    InstallSupportingFiles(staging, application);
    InstallNotices(staging, assembly, rid, assets);
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
    or JsonException or System.Xml.XmlException or ArgumentException or KeyNotFoundException)
{
    Console.Error.WriteLine($"Package verification failed. {ex.Message}");
    return 1;
}

static void VerifyRuntime(string staging, string assembly, bool isServer)
{
    using JsonDocument runtime = ReadJson(Path.Combine(staging, assembly + ".runtimeconfig.json"));
    JsonElement frameworks = runtime.RootElement.GetProperty("runtimeOptions").GetProperty("includedFrameworks");
    string[] required = isServer ? ["Microsoft.NETCore.App", "Microsoft.AspNetCore.App"] : ["Microsoft.NETCore.App"];
    foreach (string name in required)
    {
        JsonElement framework = frameworks.EnumerateArray().SingleOrDefault(item =>
            item.GetProperty("name").GetString() == name);
        string? version = framework.ValueKind == JsonValueKind.Object
            ? framework.GetProperty("version").GetString() : null;
        if (!IsSupportedPatch(version))
        {
            throw new InvalidDataException($"{name} must include a stable runtime 11.0.1 or later in 11.0.");
        }

        Console.WriteLine($"{name} {version}");
    }
}

static bool IsSupportedPatch(string? value)
{
    return Version.TryParse(value, out Version? version)
        && version.Major == 11 && version.Minor == 0 && version.Build >= 1 && version.Revision < 0;
}

static void VerifyPublishFiles(string directory, string executable, string assembly, string relative = "")
{
    foreach (string path in Directory.EnumerateFileSystemEntries(directory))
    {
        string name = Path.GetFileName(path);
        FileAttributes attributes = File.GetAttributes(path);
        string display = string.IsNullOrEmpty(relative) ? name : $"{relative}/{name}";
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidDataException($"Unexpected link in publish output: {display}");
        }

        if (attributes.HasFlag(FileAttributes.Directory))
        {
            if (name.ToUpperInvariant() is "LOGS" or "RECOVERY" or "SECRETS" or "BACKUPS" or ".IDEA" or ".SONARQUBE")
            {
                throw new InvalidDataException($"Unexpected private directory in publish output: {display}");
            }

            VerifyPublishFiles(path, executable, assembly, display);
        }
        else if (!IsRuntimeFile(display, name, executable, assembly))
        {
            throw new InvalidDataException($"Unexpected file in publish output: {display}");
        }
    }
}

static bool IsRuntimeFile(string relative, string name, string executable, string assembly)
{
    if (name == executable || name is "createdump" or "createdump.exe")
    {
        return true;
    }

    return Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".dll" or ".dylib" or ".so" => true,
        ".json" => name == assembly + ".runtimeconfig.json" || name == assembly + ".deps.json",
        ".ogg" => relative.StartsWith("Assets/Audio/", StringComparison.Ordinal),
        ".txt" => relative is "Assets/Audio/Licenses/kenney-impact.txt" or "Assets/Audio/Licenses/kenney-interface.txt"
            or "Assets/Audio/Licenses/miniaudio.txt",
        _ => false
    };
}

static void InstallSupportingFiles(string staging, string application)
{
    if (application == "server")
    {
        File.Copy("docs/appsettings.example.json", Path.Combine(staging, "appsettings.example.json"));
        const string template = "src/Server/Vertigo.Server.Host/Transport/Certificates/openssl.cnf";
        File.Copy(template, Path.Combine(staging, "openssl.cnf"));
    }

    string legal = Path.Combine(staging, "licenses");
    Directory.CreateDirectory(legal);
    if (application == "client")
    {
        File.Copy("docs/credits.md", Path.Combine(legal, "CREDITS.md"));
        File.Copy("docs/legal/Inter-OFL.txt", Path.Combine(legal, "Inter-OFL.txt"));
        const string outfit = "src/Client/Vertigo.Client.UI/Assets/Fonts/Outfit";
        foreach (string file in Directory.EnumerateFiles(outfit, "*.txt"))
        {
            File.Copy(file, Path.Combine(legal, "Outfit-" + Path.GetFileName(file)));
        }
    }
}

static void InstallNotices(string staging, string assembly, string rid, string assets)
{
    using JsonDocument dependencies = ReadJson(Path.Combine(staging, assembly + ".deps.json"));
    string? target = dependencies.RootElement.GetProperty("runtimeTarget").GetProperty("name").GetString();
    if (target is null || !target.EndsWith("/" + rid, StringComparison.Ordinal))
    {
        throw new InvalidDataException("The package RID does not match the requested platform.");
    }

    using JsonDocument project = ReadJson(assets);
    string[] packageFolders = project.RootElement.GetProperty("packageFolders").EnumerateObject()
        .Select(folder => folder.Name).ToArray();
    string legal = Path.Combine(staging, "licenses");
    using var inventory = File.CreateText(Path.Combine(legal, "packages.txt"));
    foreach (JsonProperty library in dependencies.RootElement.GetProperty("libraries").EnumerateObject())
    {
        string? type = library.Value.GetProperty("type").GetString();
        if (type is "package" or "runtimepack")
        {
            InstallPackageNotice(library, type, packageFolders, legal, inventory);
        }
    }
}

static void InstallPackageNotice(JsonProperty library, string type, string[] folders, string legal, TextWriter index)
{
    string package = type == "runtimepack" ? library.Name["runtimepack.".Length..] : library.Name;
    if (type == "runtimepack" && !IsSupportedPatch(package[(package.LastIndexOf('/') + 1)..]))
    {
        throw new InvalidDataException($"Unexpected runtime pack in publish output: {package}");
    }

    string relative = package.ToLowerInvariant();
    string folder = folders.Select(root => Path.Combine(root, relative)).FirstOrDefault(Directory.Exists)
        ?? throw new InvalidDataException($"Restored package not found: {package}");
    string spec = Directory.EnumerateFiles(folder, "*.nuspec").Single();
    XElement root = XDocument.Load(spec).Root!;
    XNamespace ns = root.Name.Namespace;
    XElement metadata = root.Element(ns + "metadata")!;
    XElement? license = metadata.Element(ns + "license");
    var files = Directory.EnumerateFiles(folder).Where(IsNotice).ToHashSet(StringComparer.Ordinal);
    if ((string?)license?.Attribute("type") == "file")
    {
        files.Add(ResolveLicenseFile(folder, license!.Value));
    }

    string? expression = (string?)license;
    if (files.Count == 0)
    {
        if (expression is not ("MIT" or "Apache-2.0"))
        {
            throw new InvalidDataException($"License text unavailable for {package}.");
        }

        string commonLicense = expression + ".txt";
        string destination = Path.Combine(legal, commonLicense);
        if (!File.Exists(destination))
        {
            File.Copy(Path.Combine("docs/legal", commonLicense), destination);
        }

        index.WriteLine($"  License text for {package}: {commonLicense}");
    }

    index.WriteLine(package);
    index.WriteLine($"  License: {expression ?? (string?)metadata.Element(ns + "licenseUrl") ?? "bundled notices"}");
    index.WriteLine($"  Copyright: {(string?)metadata.Element(ns + "copyright") ?? "see license or publisher"}");
    index.WriteLine($"  Publisher: {(string?)metadata.Element(ns + "authors") ?? "see license or publisher"}");
    foreach (string file in files.Order(StringComparer.Ordinal))
    {
        string name = $"{package.Replace('/', '-')}-{Path.GetFileName(file)}";
        File.Copy(file, Path.Combine(legal, name));
        index.WriteLine($"  Notice: {name}");
    }
    index.WriteLine();
}

static bool IsNotice(string path)
{
    string name = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
    return name.StartsWith("LICENSE", StringComparison.Ordinal) || name.StartsWith("LICENCE", StringComparison.Ordinal)
        || name is "COPYING" or "NOTICE" or "NOTICES"
        || name.Replace('_', '-').StartsWith("THIRD-PARTY-NOTICES", StringComparison.Ordinal);
}

static string ResolveLicenseFile(string folder, string relative)
{
    string path = Path.GetFullPath(Path.Combine(folder, relative.Replace('\\', '/')));
    if (!path.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)
        || !File.Exists(path))
    {
        throw new InvalidDataException("A restored package refers to a missing or invalid license file.");
    }
    return path;
}

static JsonDocument ReadJson(string path)
{
    using FileStream source = File.OpenRead(path);
    return JsonDocument.Parse(source);
}
