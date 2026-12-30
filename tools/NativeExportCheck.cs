using System.Diagnostics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace RmlUiSharp.Tools;

internal static class NativeExportCheck
{
    private static readonly Regex PeExport = new Regex(
        @"^[ \t]*[0-9]+[ \t]+[0-9A-Fa-f]+[ \t]+[0-9A-Fa-f]{8}[ \t]+(?<name>[^\s\[\]]+)[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromSeconds(1));
    // Only a default version (@@) satisfies an unversioned ELF import.
    private static readonly Regex ElfExport = new Regex(
        @"^[ \t]*[0-9]+:[ \t]+[0-9A-Fa-f]+[ \t]+[0-9]+[ \t]+(?:FUNC|IFUNC)[ \t]+(?:GLOBAL|WEAK)[ \t]+(?:DEFAULT|PROTECTED)[ \t]+(?:[0-9]+|ABS)[ \t]+(?<name>[^\s@]+)(?:@@[^\s@]+)?[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromSeconds(1));
    private static readonly Regex MachExport = new Regex(
        @"^[ \t]*0x[0-9A-Fa-f]+[ \t]+_(?<name>\S+)(?:[ \t]+\[weak-def\])?[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromSeconds(1));

    public static void Verify(string root, string rid, IReadOnlyDictionary<string, string[]> packageModules,
        Func<string, IEnumerable<string>, IEnumerable<string>> runtimeFiles)
    {
        SelfTest();
        var stage = Path.Combine(root, "artifacts", "runtimes", rid, "native");
        var modules = packageModules.Values.SelectMany(names => names).Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, name => runtimeFiles(rid, [name]).SingleOrDefault(), StringComparer.Ordinal);
        foreach (var file in modules.Values.OfType<string>())
        {
            var path = Path.Combine(stage, file);
            if (!File.Exists(path)) throw new FileNotFoundException($"Missing staged native library for {rid}.", path);
        }

        var exports = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var tfm in new[] { "net10.0", "net11.0" })
        {
            int count = 0;
            foreach (var (package, ownedModules) in packageModules)
            {
                var assembly = Path.Combine(root, "src", package, "bin", "Release", tfm, package + ".dll");
                foreach (var (module, entry) in ReadImports(assembly).Distinct())
                {
                    if (!ownedModules.Contains(module, StringComparer.Ordinal))
                        throw new InvalidOperationException($"{package} ({tfm}) imports {module}!{entry}, outside its staged native modules.");
                    // RuntimeFiles omits Direct3D 11 on non-Windows hosts.
                    if (modules[module] is not { } nativeFile) continue;

                    count++;
                    if (!exports.TryGetValue(nativeFile, out var names))
                    {
                        names = ReadExports(rid, Path.Combine(stage, nativeFile));
                        exports.Add(nativeFile, names);
                    }
                    if (!names.Contains(entry))
                        missing.Add($"{package} ({tfm}): {nativeFile} does not export {entry}");
                }
            }
            if (count == 0) throw new InvalidOperationException($"No managed native imports checked for {tfm} on {rid}.");
            Console.WriteLine($"Checked {count} managed native imports in {packageModules.Count} assemblies for {tfm} on {rid}.");
        }
        if (missing.Count != 0)
            throw new InvalidOperationException($"Missing staged native exports for {rid}:\n{string.Join('\n', missing)}");
    }

    private static IEnumerable<(string Module, string Entry)> ReadImports(string assembly)
    {
        using var stream = File.OpenRead(assembly);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.MethodDefinitions)
        {
            var method = metadata.GetMethodDefinition(handle);
            if ((method.Attributes & MethodAttributes.PinvokeImpl) == 0) continue;
            var import = method.GetImport();
            yield return (metadata.GetString(metadata.GetModuleReference(import.Module).Name), metadata.GetString(import.Name));
        }
    }

    private static HashSet<string> ReadExports(string rid, string binary)
    {
        (string Tool, string[] Arguments) command = rid switch
        {
            "win-x64" => ("dumpbin.exe", ["/nologo", "/headers", "/exports", binary]),
            "linux-x64" or "linux-arm64" => ("readelf", ["--file-header", "--dyn-syms", "--wide", binary]),
            "osx-x64" => ("xcrun", ["dyld_info", "-arch", "x86_64", "-exports", binary]),
            "osx-arm64" => ("xcrun", ["dyld_info", "-arch", "arm64", "-exports", binary]),
            _ => throw new InvalidOperationException($"No staged export tool configured for {rid}.")
        };
        var startInfo = new ProcessStartInfo(command.Tool)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.Environment["LC_ALL"] = "C";
        foreach (var argument in command.Arguments) startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {command.Tool}.");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        var errorText = error.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{command.Tool} failed for {binary}: {errorText.Trim()}");
        var names = ParseExports(rid, output, binary);
        if (names.Count == 0) throw new InvalidOperationException($"No native exports found by {command.Tool} in {binary} for {rid}.");
        return names;
    }

    private static HashSet<string> ParseExports(string rid, string output, string source)
    {
        var (pattern, machine) = rid switch
        {
            "win-x64" => (PeExport, @"^[ \t]*8664 machine \(x64\)[ \t]*\r?$"),
            "linux-x64" => (ElfExport, @"^[ \t]*Machine:[ \t]+Advanced Micro Devices X86-64[ \t]*\r?$"),
            "linux-arm64" => (ElfExport, @"^[ \t]*Machine:[ \t]+AArch64[ \t]*\r?$"),
            "osx-x64" or "osx-arm64" => (MachExport, null),
            _ => throw new InvalidOperationException($"No staged export format configured for {rid}.")
        };
        if (machine is not null && !Regex.IsMatch(output, machine,
                RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking))
            throw new InvalidOperationException($"Native library machine does not match {rid}: {source}");

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in pattern.Matches(output))
            names.Add(match.Groups["name"].Value);
        return names;
    }

    public static void SelfTest()
    {
        Check("win-x64", """
            FILE HEADER VALUES
                       8664 machine (x64)
                ordinal hint RVA      name
                      1    0 00001520 sharp_function
                      2    1 00001530 sharp_Function
                      3    2 00001540 [NONAME]
                      4    3          sharp_forward (forwarded to other.sharp_forward)
            """.Replace("\n", "\r\n", StringComparison.Ordinal), ["sharp_function", "sharp_Function"]);
        const string elf = """
              Machine:                           AArch64
                Num:    Value          Size Type    Bind   Vis      Ndx Name
                  1: 0000000000000000     0 FUNC    GLOBAL DEFAULT  UND sharp_missing
                  2: 0000000000001890    48 FUNC    GLOBAL DEFAULT   11 sharp_function
                  3: 00000000000018c0    48 FUNC    WEAK   PROTECTED 11 sharp_default@@LIB_2
                  4: 0000000000001980    48 FUNC    GLOBAL DEFAULT   11 sharp_legacy@LIB_1
                  5: 0000000000001970    48 FUNC    GLOBAL HIDDEN    11 sharp_hidden
                  6: 0000000000001960    48 OBJECT  GLOBAL DEFAULT   11 sharp_data
            """;
        Check("linux-arm64", elf, ["sharp_function", "sharp_default"]);
        Check("linux-x64", elf.Replace("AArch64", "Advanced Micro Devices X86-64", StringComparison.Ordinal),
            ["sharp_function", "sharp_default"]);
        const string mach = """
            libexample.dylib [arm64]:
                -exports:
                offset      symbol
                0x00000810  _sharp_function
                0x00000814  __sharp_prefixed [weak-def]
                [re-export] _sharp_dependency (from libother.dylib)
            """;
        Check("osx-arm64", mach, ["sharp_function", "_sharp_prefixed"]);
        Check("osx-x64", mach.Replace("arm64", "x86_64", StringComparison.Ordinal), ["sharp_function", "_sharp_prefixed"]);
        Console.WriteLine("Native export parser self-tests passed.");

        static void Check(string rid, string output, string[] expected)
        {
            var actual = ParseExports(rid, output, "parser fixture");
            if (!actual.SetEquals(expected))
                throw new InvalidOperationException($"Native export parser self-test failed for {rid}: {string.Join(", ", actual)}");
        }
    }
}
