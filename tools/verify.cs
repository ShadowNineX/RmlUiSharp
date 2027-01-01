#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:include NativeExportCheck.cs
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using RmlUiSharp.Tools;
using System.Xml.Linq;

var root = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(root, "RmlUiSharp.slnx"))) throw new InvalidOperationException("Run this script from the repository root.");
var command = args.Length == 0 ? "verify" : args[0];
var packageModules = new Dictionary<string, string[]>
{
    ["RmlUiSharp.Lua51"] = ["rmlui_lua51"],
    ["RmlUiSharp.Lua52"] = ["rmlui_lua52"],
    ["RmlUiSharp.Lua53"] = ["rmlui_lua53"],
    ["RmlUiSharp.Lua55"] = ["rmlui_lua55"],
    ["RmlUiSharp.LuaJit"] = ["rmlui_luajit"],
    ["RmlUiSharp"] = ["rmlui_rs", "rmlui_engine", "rmlui_debugger"],
    ["RmlUiSharp.OpenGL"] = ["rmlui_opengl"], ["RmlUiSharp.Direct3D11"] = ["rmlui_d3d11"],
    ["RmlUiSharp.SdlGpu"] = ["rmlui_sdlgpu", "SDL3"], ["RmlUiSharp.Svg"] = ["rmlui_svg"],
    ["RmlUiSharp.Direct3D12"] = [], ["RmlUiSharp.Vulkan"] = [],
    ["RmlUiSharp.MonoGame"] = [], ["RmlUiSharp.SkiaSharp"] = [],
    ["RmlUiSharp.Lottie"] = ["rmlui_lottie"], ["RmlUiSharp.Lua"] = ["rmlui_lua"]
};

static IEnumerable<string> RuntimeFiles(string rid, IEnumerable<string> modules)
{
    var windows = rid.StartsWith("win-", StringComparison.Ordinal);
    var suffix = windows ? ".dll" : rid.StartsWith("linux-", StringComparison.Ordinal) ? ".so" :
        rid.StartsWith("osx-", StringComparison.Ordinal) ? ".dylib" : throw new InvalidOperationException($"Unexpected RID {rid}.");
    foreach (var module in modules)
    {
        if (module == "rmlui_d3d11" && !windows) continue;
        yield return (windows ? "" : "lib") + module + suffix;
    }
}

void Run(string program, string workingDirectory, params string[] arguments)
{
    Console.WriteLine($"> {program} {string.Join(' ', arguments)}");
    var info = new ProcessStartInfo(program) { WorkingDirectory = workingDirectory, UseShellExecute = false };
    foreach (var argument in arguments) info.ArgumentList.Add(argument);
    using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {program}.");
    process.WaitForExit();
    if (process.ExitCode != 0) throw new InvalidOperationException($"{program} failed with exit code {process.ExitCode}.");
}

void Stage(string? stageRoot = null)
{
    var rid = RuntimeInformation.RuntimeIdentifier;
    var nativeDir = Path.Combine(root, "native", "rmlui-rs");
    var cargoTarget = Environment.GetEnvironmentVariable("CARGO_TARGET_DIR");
    var target = string.IsNullOrEmpty(cargoTarget) ? Path.Combine(nativeDir, "target") : Path.GetFullPath(cargoTarget, root);
    var destination = Path.Combine(stageRoot ?? Path.Combine(root, "artifacts", "runtimes"), rid, "native");
    Directory.CreateDirectory(destination);
    foreach (var name in RuntimeFiles(rid, packageModules.Values.SelectMany(names => names)))
    {
        File.Copy(Path.Combine(target, "release", name), Path.Combine(destination, name), true);
        Console.WriteLine($"Staged {rid}/{name}");
    }
}

static string PackageVersion(string packages)
{
    const string prefix = "RmlUiSharp.";
    var versions = Directory.EnumerateFiles(packages, "RmlUiSharp.*.nupkg")
        .Select(Path.GetFileNameWithoutExtension)
        .OfType<string>()
        .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) &&
            name.Length > prefix.Length && char.IsAsciiDigit(name[prefix.Length]))
        .Select(name => name[prefix.Length..])
        .ToArray();
    return versions.Length == 1 ? versions[0] : throw new InvalidOperationException(
        $"Expected one RmlUiSharp core package version in {packages}, found {versions.Length}. Verify each snapshot in its own folder.");
}

void Smoke(string packages, string? stageRoot = null)
{
    packages = Path.GetFullPath(packages);
    var version = PackageVersion(packages);
    // Verification packages have their own staging root; an explicit stage/smoke workflow
    // still uses artifacts/runtimes for multi-platform aggregation.
    var siblingStage = Path.Combine(Path.GetDirectoryName(packages) ?? root, "runtimes");
    stageRoot ??= Directory.Exists(siblingStage) ? siblingStage : Path.Combine(root, "artifacts", "runtimes");
    var stagedRids = Directory.GetDirectories(stageRoot).Select(path => Path.GetFileName(path)).ToArray();
    if (stagedRids.Length == 0) throw new InvalidOperationException("No staged runtime assets to validate.");
    foreach (var (package, names) in packageModules)
    {
        using var zip = ZipFile.OpenRead(Path.Combine(packages, $"{package}.{version}.nupkg"));
        void Require(string path)
        {
            if (zip.Entries.Count(entry => entry.FullName == path && entry.Length > 0) != 1)
                throw new InvalidOperationException($"{package} needs exactly one nonempty {path}.");
        }
        Require("README.md");
        Require("LICENSE");
        Require("licenses/RmlUi.txt");
        if (package == "RmlUiSharp")
        {
            foreach (var notice in new[] { "cxx", "foldhash", "link-cplusplus", "RmlUi-Debugger-Fonts",
                "FreeType", "FreeType-BDF", "FreeType-PCF", "FreeType-zlib" })
                Require($"licenses/{notice}.txt");
        }
        Require($"{package}.nuspec");
        using (var specification = zip.GetEntry($"{package}.nuspec")!.Open())
        {
            var metadata = XDocument.Load(specification).Root?.Elements().SingleOrDefault(element => element.Name.LocalName == "metadata");
            var id = metadata?.Elements().SingleOrDefault(element => element.Name.LocalName == "id")?.Value;
            var declaredVersion = metadata?.Elements().SingleOrDefault(element => element.Name.LocalName == "version")?.Value;
            if (id != package || declaredVersion != version)
                throw new InvalidOperationException($"Expected package identity {package} {version}, found {id} {declaredVersion}.");
            var license = metadata?.Elements().SingleOrDefault(element => element.Name.LocalName == "license");
            if (license?.Value != "MIT" || license.Attribute("type")?.Value != "expression")
                throw new InvalidOperationException($"{package} must declare the MIT SPDX license expression.");
        }
        foreach (var tfm in new[] { "net10.0", "net11.0" })
        {
            Require($"lib/{tfm}/{package}.dll");
            Require($"lib/{tfm}/{package}.xml");
            if (package == "RmlUiSharp")
            {
                using var xml = zip.GetEntry($"lib/{tfm}/{package}.xml")!.Open();
                var members = System.Xml.Linq.XDocument.Load(xml).Descendants("member");
                const string factory = "M:RmlUiSharp.RmlUi.CreateAnimationProperty(System.ReadOnlySpan{RmlUiSharp.RmlAnimation})";
                const string entry = "T:RmlUiSharp.RmlAnimation";
                foreach (var memberName in new[] { factory, entry })
                    if (!members.Any(member => (string?)member.Attribute("name") == memberName &&
                        !string.IsNullOrWhiteSpace(member.Element("summary")?.Value)))
                        throw new InvalidOperationException($"{package} needs XML documentation for {memberName} in {tfm}.");
            }
        }
        if (package == "RmlUiSharp") Require("analyzers/dotnet/cs/RmlUiSharp.Generators.dll");
        if (zip.Entries.Any(e => e.FullName.StartsWith("lib/", StringComparison.Ordinal) &&
            (e.Name.StartsWith("Microsoft.CodeAnalysis.", StringComparison.Ordinal) || e.Name == "RmlUiSharp.Generators.dll")))
            throw new InvalidOperationException($"{package} ships a compiler component as a runtime dependency.");

        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rid in stagedRids)
        foreach (var name in RuntimeFiles(rid, names))
        {
            var path = $"runtimes/{rid}/native/{name}";
            Require(path);
            expected.Add(path);
        }
        foreach (var entry in zip.Entries)
            if (entry.FullName.StartsWith("runtimes/", StringComparison.Ordinal) && !expected.Contains(entry.FullName))
                throw new InvalidOperationException($"{package} contains an unexpected runtime asset {entry.FullName}.");
    }
    Console.WriteLine($"Verified {packageModules.Count} packages for {string.Join(", ", stagedRids)}.");
    var (temporary, configPath) = PrepareSmokeWorkspace(packages);
    foreach (var tfm in new[] { "net10.0", "net11.0" })
    foreach (var extensions in new[] { false, true })
    {
        var consumer = PrepareConsumer(temporary, tfm, extensions);
        var properties = new[] { $"-p:SmokeExtensions={extensions.ToString().ToLowerInvariant()}", $"-p:RmlPackageVersion={version}" };
        Run("dotnet", consumer, ["restore", "PackageSmoke.csproj", "--configfile", configPath, "--packages", Path.Combine(temporary, "packages"), .. properties]);
        Run("dotnet", consumer, ["run", "--project", "PackageSmoke.csproj", "--no-restore", "-c", "Release", .. properties]);
    }
    Console.WriteLine($"Clean consumer and package layout passed. Temporary workspace: {temporary}");
}

(string Temporary, string ConfigPath) PrepareSmokeWorkspace(string packages)
{
    packages = Path.GetFullPath(packages);
    var temporary = Path.Combine(Path.GetTempPath(), "rmlui-package-smoke-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(temporary);
    // A project-local TEMP must not import the checkout's multi-targeting settings
    // into the single-target consumer built with the matching SDK.
    File.WriteAllText(Path.Combine(temporary, "Directory.Build.props"), "<Project />");
    File.WriteAllText(Path.Combine(temporary, "Directory.Build.targets"), "<Project />");
    var configPath = Path.Combine(temporary, "NuGet.Config");
    new XDocument(new XElement("configuration",
        new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "local"), new XAttribute("value", packages)),
            new XElement("add", new XAttribute("key", "nuget.org"), new XAttribute("value", "https://api.nuget.org/v3/index.json"))),
        new XElement("packageSourceMapping",
            new XElement("packageSource", new XAttribute("key", "local"), new XElement("package", new XAttribute("pattern", "RmlUiSharp*"))),
            new XElement("packageSource", new XAttribute("key", "nuget.org"), new XElement("package", new XAttribute("pattern", "*")))))).Save(configPath);
    return (temporary, configPath);
}

string PrepareConsumer(string temporary, string tfm, bool extensions, bool luaOnly = false, string? luaPackage = null)
{
    var mode = extensions ? "extensions" : luaOnly ? luaPackage ?? "lua" : "core";
    var consumer = Path.Combine(temporary, $"{tfm}-{mode}");
    Directory.CreateDirectory(consumer);
    // Exercise the matching C# compiler, including the oldest supported SDK.
    var sdk = tfm == "net10.0" ? "10.0.100" : "11.0.100";
    File.WriteAllText(Path.Combine(consumer, "global.json"), $$"""
        { "sdk": { "version": "{{sdk}}", "rollForward": "latestFeature" } }
        """);
    Run("dotnet", consumer, "--version");
    foreach (var name in new[] { "PackageSmoke.csproj", "Program.cs" })
        File.Copy(Path.Combine(root, "tools", "PackageSmoke", name), Path.Combine(consumer, name));
    var projectPath = Path.Combine(consumer, "PackageSmoke.csproj");
    var project = XDocument.Load(projectPath);
    project.Descendants("TargetFramework").Single().Value = tfm;
    project.Save(projectPath);
    return consumer;
}

void LuaSmoke(string packages)
{
    var version = PackageVersion(packages);
    var (temporary, configPath) = PrepareSmokeWorkspace(packages);
    (string Package, string Interpreter)[] variants =
    [
        ("RmlUiSharp.Lua51", "Lua 5.1"),
        ("RmlUiSharp.Lua52", "Lua 5.2"),
        ("RmlUiSharp.Lua53", "Lua 5.3"),
        ("RmlUiSharp.Lua", "Lua 5.4"),
        ("RmlUiSharp.Lua55", "Lua 5.5"),
        ("RmlUiSharp.LuaJit", "LuaJIT 2.1"),
    ];
    foreach (var tfm in new[] { "net10.0", "net11.0" })
    foreach (var (package, interpreter) in variants)
    {
        var consumer = PrepareConsumer(temporary, tfm, false, luaOnly: true, luaPackage: package);
        string[] properties = ["-p:SmokeLua=true", $"-p:SmokeLuaPackage={package}", $"-p:RmlPackageVersion={version}"];
        Run("dotnet", consumer, ["restore", "PackageSmoke.csproj", "--configfile", configPath, "--packages", Path.Combine(temporary, "packages"), .. properties]);
        Run("dotnet", consumer, ["run", "--project", "PackageSmoke.csproj", "--no-restore", "-c", "Release", .. properties, "--", interpreter]);
        Console.WriteLine($"Clean {package} package consumer passed for {tfm} and {RuntimeInformation.RuntimeIdentifier}.");
    }
    Console.WriteLine($"All {variants.Length} Lua package consumers passed on .NET 10 and 11. Temporary workspace: {temporary}");
}

void AotSmoke(string packages)
{
    var version = PackageVersion(packages);
    var (temporary, configPath) = PrepareSmokeWorkspace(packages);
    foreach (var tfm in new[] { "net10.0", "net11.0" })
    foreach (var luaOnly in new[] { false, true })
    {
        var consumer = PrepareConsumer(temporary, tfm, false, luaOnly);
        var output = Path.Combine(consumer, "published");
        Run("dotnet", consumer, "publish", "PackageSmoke.csproj", "-c", "Release", "-r", RuntimeInformation.RuntimeIdentifier,
            "-p:PublishAot=true", "-p:SmokeExtensions=false", $"-p:SmokeLua={luaOnly.ToString().ToLowerInvariant()}", $"-p:RmlPackageVersion={version}",
            "--configfile", configPath, "--packages", Path.Combine(temporary, "packages"), "-o", output);
        var executable = Path.Combine(output, OperatingSystem.IsWindows() ? "PackageSmoke.exe" : "PackageSmoke");
        Run(executable, output);
        var configuration = luaOnly ? "core with Lua" : "core";
        Console.WriteLine($"Native AOT package consumer passed for {tfm} and {RuntimeInformation.RuntimeIdentifier} ({configuration}).");
    }
    Console.WriteLine($"Temporary workspace: {temporary}");
}

switch (command)
{
    case "stage": Stage(); break;
    case "exports" when args.Length == 1: NativeExportCheck.Verify(root, RuntimeInformation.RuntimeIdentifier, packageModules, RuntimeFiles); break;
    case "exports" when args is [_, "--self-test"]: NativeExportCheck.SelfTest(); break;
    case "smoke" when args.Length == 2: Smoke(args[1]); break;
    case "smoke-lua" when args.Length == 2: LuaSmoke(args[1]); break;
    case "aot-smoke" when args.Length == 2: AotSmoke(args[1]); break;
    case "verify":
        Run("cargo", root, "test", "--release", "--locked", "--manifest-path", "native/rmlui-rs/Cargo.toml");
        Run("dotnet", root, "build", "RmlUiSharp.slnx", "-c", "Release");
        Run("dotnet", root, "test", "--solution", "RmlUiSharp.slnx", "-c", "Release", "--no-build");
        var verification = Path.Combine(root, "artifacts", "verify", Guid.NewGuid().ToString("N"));
        var stageRoot = Path.Combine(verification, "runtimes");
        var packages = Path.Combine(verification, "packages");
        Stage(stageRoot);
        Directory.CreateDirectory(packages);
        Run("dotnet", root, "pack", "RmlUiSharp.slnx", "-c", "Release", "--no-build",
            "-p:RmlUiPrebuilt=true", $"-p:RmlStage={stageRoot}", "-o", packages);
        Smoke(packages, stageRoot);
        break;
    default: throw new ArgumentException("Usage: dotnet run tools/verify.cs [verify|stage|exports [--self-test]|smoke <package-directory>|smoke-lua <package-directory>|aot-smoke <package-directory>]");
}
