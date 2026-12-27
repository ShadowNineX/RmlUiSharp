#:property TargetFramework=net11.0
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Xml.Linq;

var root = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(root, "RmlUiSharp.slnx"))) throw new InvalidOperationException("Run this script from the repository root.");
var command = args.Length == 0 ? "verify" : args[0];
var version = XDocument.Load(Path.Combine(root, "Directory.Build.props")).Descendants("Version").First().Value;
var modules = new[] { "rmlui_rs", "rmlui_engine", "rmlui_debugger", "rmlui_svg", "rmlui_lottie", "rmlui_lua" };
var packageModules = new Dictionary<string, string[]>
{
    ["RmlUiSharp.Lua51"] = ["rmlui_lua51"],
    ["RmlUiSharp.Lua52"] = ["rmlui_lua52"],
    ["RmlUiSharp.Lua53"] = ["rmlui_lua53"],
    ["RmlUiSharp.Lua55"] = ["rmlui_lua55"],
    ["RmlUiSharp.LuaJit"] = ["rmlui_luajit"],
    ["RmlUiSharp"] = modules[..3], ["RmlUiSharp.Svg"] = ["rmlui_svg"],
    ["RmlUiSharp.Lottie"] = ["rmlui_lottie"], ["RmlUiSharp.Lua"] = ["rmlui_lua"]
};

void Run(string program, string workingDirectory, params string[] arguments)
{
    Console.WriteLine($"> {program} {string.Join(' ', arguments)}");
    var info = new ProcessStartInfo(program) { WorkingDirectory = workingDirectory, UseShellExecute = false };
    foreach (var argument in arguments) info.ArgumentList.Add(argument);
    using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {program}.");
    process.WaitForExit();
    if (process.ExitCode != 0) throw new InvalidOperationException($"{program} failed with exit code {process.ExitCode}.");
}

void Stage()
{
    var rid = RuntimeInformation.RuntimeIdentifier;
    var suffix = OperatingSystem.IsWindows() ? ".dll" : OperatingSystem.IsLinux() ? ".so" : OperatingSystem.IsMacOS() ? ".dylib" : throw new PlatformNotSupportedException();
    var prefix = OperatingSystem.IsWindows() ? "" : "lib";
    var nativeDir = Path.Combine(root, "native", "rmlui-rs");
    var cargoTarget = Environment.GetEnvironmentVariable("CARGO_TARGET_DIR");
    var target = string.IsNullOrEmpty(cargoTarget) ? Path.Combine(nativeDir, "target") : Path.GetFullPath(cargoTarget, nativeDir);
    var destination = Path.Combine(root, "artifacts", "runtimes", rid, "native");
    Directory.CreateDirectory(destination);
    foreach (var module in packageModules.Values.SelectMany(names => names))
    {
        var name = prefix + module + suffix;
        File.Copy(Path.Combine(target, "release", name), Path.Combine(destination, name), true);
        Console.WriteLine($"Staged {rid}/{name}");
    }
    foreach (var module in new[] { "rmlui_opengl", "rmlui_d3d11", "rmlui_sdlgpu", "SDL3" })
    {
        var name = prefix + module + suffix;
        var source = Path.Combine(target, "release", name);
        if (!File.Exists(source)) continue;
        File.Copy(source, Path.Combine(destination, name), true);
        Console.WriteLine($"Staged {rid}/{name}");
    }
}

void Smoke(string packages)
{
    packages = Path.GetFullPath(packages);
    var stageRoot = Path.Combine(root, "artifacts", "runtimes");
    var stagedRids = Directory.GetDirectories(stageRoot).Select(Path.GetFileName).ToArray();
    if (stagedRids.Length == 0) throw new InvalidOperationException("No staged runtime assets to validate.");
    foreach (var (package, names) in packageModules)
    {
        using var zip = ZipFile.OpenRead(Path.Combine(packages, $"{package}.{version}.nupkg"));
        if (package == "RmlUiSharp" && zip.GetEntry("analyzers/dotnet/cs/RmlUiSharp.Generators.dll") is null)
            throw new InvalidOperationException("The core package is missing its binding generator.");
        if (zip.Entries.Any(e => e.FullName.StartsWith("lib/") &&
            (e.Name.StartsWith("Microsoft.CodeAnalysis.") || e.Name == "RmlUiSharp.Generators.dll")))
            throw new InvalidOperationException($"{package} ships a compiler component as a runtime dependency.");
        foreach (var rid in stagedRids)
        {
            var suffix = rid!.StartsWith("win-") ? ".dll" : rid.StartsWith("linux-") ? ".so" : rid.StartsWith("osx-") ? ".dylib" : throw new InvalidOperationException($"Unexpected RID {rid}.");
            foreach (var name in names)
            {
                var expected = $"runtimes/{rid}/native/{(suffix == ".dll" ? "" : "lib")}{name}{suffix}";
                if (zip.Entries.Count(entry => entry.FullName == expected && entry.Length > 0) != 1)
                    throw new InvalidOperationException($"{package} is missing {expected}, or contains duplicates.");
            }
        }
        if (zip.Entries.Any(e => e.FullName.StartsWith("runtimes/") && e.FullName.Split('/').Length != 4))
            throw new InvalidOperationException($"{package} has a malformed native asset path.");
        if (zip.GetEntry("README.md") is null) throw new InvalidOperationException($"{package} is missing README.md.");
    }
    foreach (var (package, names) in new Dictionary<string, string[]>
    {
        ["RmlUiSharp.OpenGL"] = ["rmlui_opengl"], ["RmlUiSharp.Direct3D11"] = ["rmlui_d3d11"],
        ["RmlUiSharp.SdlGpu"] = ["rmlui_sdlgpu", "SDL3"]
    })
    {
        var path = Path.Combine(packages, $"{package}.{version}.nupkg");
        if (!File.Exists(path)) continue;
        using var zip = ZipFile.OpenRead(path);
        foreach (var rid in stagedRids)
        {
            var suffix = rid!.StartsWith("win-") ? ".dll" : rid.StartsWith("linux-") ? ".so" : ".dylib";
            foreach (var name in names)
            {
                var filename = (suffix == ".dll" ? "" : "lib") + name + suffix;
                if (!File.Exists(Path.Combine(stageRoot, rid, "native", filename))) continue;
                var expected = $"runtimes/{rid}/native/{filename}";
                if (zip.Entries.Count(entry => entry.FullName == expected && entry.Length > 0) != 1)
                    throw new InvalidOperationException($"{package} is missing {expected}, or contains duplicates.");
            }
        }
    }
    foreach (var package in Directory.EnumerateFiles(packages, "*.nupkg"))
    {
        using var zip = ZipFile.OpenRead(package);
        if (zip.GetEntry("README.md") is null) throw new InvalidOperationException($"{package} is missing README.md.");
        if (zip.Entries.Any(e => e.FullName.StartsWith("runtimes/") && e.FullName.Split('/').Length != 4))
            throw new InvalidOperationException($"{package} has a malformed native asset path.");
    }
    var temporary = Path.Combine(Path.GetTempPath(), "rmlui-package-smoke-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(temporary);
    var configPath = Path.Combine(temporary, "NuGet.Config");
    new XDocument(new XElement("configuration",
        new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "local"), new XAttribute("value", packages)),
            new XElement("add", new XAttribute("key", "nuget.org"), new XAttribute("value", "https://api.nuget.org/v3/index.json"))),
        new XElement("packageSourceMapping",
            new XElement("packageSource", new XAttribute("key", "local"), new XElement("package", new XAttribute("pattern", "RmlUiSharp*"))),
            new XElement("packageSource", new XAttribute("key", "nuget.org"), new XElement("package", new XAttribute("pattern", "*")))))).Save(configPath);
    foreach (var tfm in new[] { "net10.0", "net11.0" })
    foreach (var extensions in new[] { false, true })
    {
        var consumer = Path.Combine(temporary, tfm + (extensions ? "-extensions" : "-core"));
        Directory.CreateDirectory(consumer);
        // Exercise the matching C# compiler, including the oldest supported SDK.
        var sdk = tfm == "net10.0" ? "10.0.100" : "11.0.100";
        File.WriteAllText(Path.Combine(consumer, "global.json"), $$"""
            { "sdk": { "version": "{{sdk}}", "rollForward": "latestFeature" } }
            """);
        Run("dotnet", consumer, "--version");
        foreach (var name in new[] { "PackageSmoke.csproj", "Program.cs" })
            File.Copy(Path.Combine(root, "tools", "PackageSmoke", name), Path.Combine(consumer, name));
        var properties = new[] { $"-p:TargetFramework={tfm}", $"-p:SmokeExtensions={extensions.ToString().ToLowerInvariant()}", $"-p:RmlPackageVersion={version}" };
        Run("dotnet", consumer, ["restore", "PackageSmoke.csproj", "--configfile", configPath, "--packages", Path.Combine(temporary, "packages"), .. properties]);
        Run("dotnet", consumer, ["run", "--project", "PackageSmoke.csproj", "--no-restore", "-c", "Release", .. properties]);
    }
    Console.WriteLine($"Clean consumer and package layout passed. Temporary workspace: {temporary}");
}

switch (command)
{
    case "stage": Stage(); break;
    case "smoke" when args.Length == 2: Smoke(args[1]); break;
    case "verify":
        Run("cargo", root, "test", "--release", "--locked", "--manifest-path", "native/rmlui-rs/Cargo.toml");
        Run("dotnet", root, "build", "RmlUiSharp.slnx", "-c", "Release");
        Run("dotnet", root, "test", "--solution", "RmlUiSharp.slnx", "-c", "Release", "--no-build");
        Stage();
        var packages = Path.Combine(root, "artifacts", "verify", Guid.NewGuid().ToString("N"), "packages");
        Directory.CreateDirectory(packages);
        Run("dotnet", root, "pack", "RmlUiSharp.slnx", "-c", "Release", "--no-build", "-p:RmlUiPrebuilt=true", "-o", packages);
        Smoke(packages);
        break;
    default: throw new ArgumentException("Usage: dotnet run tools/verify.cs [verify|stage|smoke <package-directory>]");
}
