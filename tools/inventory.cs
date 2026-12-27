#:property TargetFramework=net11.0
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
var target = Environment.GetEnvironmentVariable("CARGO_TARGET_DIR") ?? Path.Combine(root, "native", "rmlui-rs", "target");
var build = Path.Combine(target, "release", "build");
// Cargo supports both <crate>/<hash>/out and <crate>-<hash>/out layouts.
var includes = Directory.Exists(build)
    ? Directory.EnumerateDirectories(build, "rmlui-rs*")
        .SelectMany(path => Path.GetFileName(path) == "rmlui-rs" ? Directory.EnumerateDirectories(path) : [path])
        .Select(path => Path.Combine(path, "out", "core", "include-path.txt"))
        .Where(File.Exists)
        .OrderByDescending(File.GetLastWriteTimeUtc)
        .Select(path => File.ReadAllText(path).Trim())
        .FirstOrDefault(path => File.Exists(Path.Combine(path, "RmlUi", "Core", "Core.h")))
    : null;
var headerDirectory = Path.Combine(includes ?? Path.Combine(root, "artifacts", "upstream", "RmlUi-6.3", "Include"), "RmlUi", "Core");
var inventories = new[]
{
    (Path: Path.Combine(root, "docs", "api-inventory.md"), Headers: new[] { "Core.h", "Context.h", "ElementDocument.h", "Element.h", "DataModelHandle.h" }),
    (Path: Path.Combine(root, "docs", "interface-inventory.md"), Headers: new[] { "SystemInterface.h", "FontEngineInterface.h", "RenderInterface.h", "FileInterface.h", "Event.h", "EventListener.h", "TextInputContext.h", "TextInputHandler.h" }),
    (Path: Path.Combine(root, "docs", "control-inventory.md"), Headers: new[] { "Elements/ElementForm.h", "Elements/ElementFormControl.h", "Elements/ElementFormControlInput.h", "Elements/ElementFormControlSelect.h", "Elements/ElementFormControlTextArea.h", "Elements/ElementProgress.h", "Elements/ElementTabSet.h" })
};
if (!Directory.Exists(headerDirectory) || inventories.Any(item => !File.Exists(item.Path)))
{
    Console.Error.WriteLine("Run from the repository root after building the release native bridge.");
    return 2;
}

var namePattern = new Regex(@"(?<name>[A-Za-z_]\w*)\s*\(", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
var declarationPrefix = new Regex(@"^[A-Za-z_][\w\s:<>,*&]*$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
var missing = 0;
var selfTest = args.Contains("--self-test", StringComparer.Ordinal);
var injectedMissing = 0;
foreach (var item in inventories)
foreach (var header in item.Headers)
{
    var inventory = File.ReadAllText(item.Path);
    if (selfTest && header is "SystemInterface.h" or "Elements/ElementForm.h")
    {
        var marker = header == "SystemInterface.h" ? "`GetElapsedTime`" : "`Submit`";
        if (inventory.Contains(marker, StringComparison.Ordinal)) injectedMissing++;
        inventory = inventory.Replace(marker, "`removed-for-self-test`", StringComparison.Ordinal);
    }
    var title = $"## {header}";
    var start = inventory.IndexOf(title, StringComparison.Ordinal);
    if (start < 0) { Console.Error.WriteLine($"Missing section {title}"); missing++; continue; }
    start += title.Length;
    var end = inventory.IndexOf("\n## ", start, StringComparison.Ordinal);
    var section = inventory[start..(end < 0 ? inventory.Length : end)];
    var names = new HashSet<string>(StringComparer.Ordinal);
    var publicSection = header == "Core.h";
    var privateSections = 0;
    foreach (var line in File.ReadLines(Path.Combine(headerDirectory, header)))
    {
        var text = line.Trim();
        if (header != "Core.h")
        {
            if (text == "public:") { publicSection = true; continue; }
            if (text is "protected:" or "private:")
            {
                publicSection = false;
                if (header == "DataModelHandle.h" && ++privateSections == 2) break;
                continue;
            }
        }
        if (!publicSection || text.StartsWith('/') || text.StartsWith('#') || text.StartsWith("return ", StringComparison.Ordinal)) continue;
        if (header == "Core.h" && !text.StartsWith("RMLUICORE_API ", StringComparison.Ordinal)) continue;
        var match = namePattern.Match(text);
        if (!match.Success) continue;
        var prefix = text[..match.Groups["name"].Index].Trim();
        if (prefix.Length == 0 || prefix.EndsWith("operator", StringComparison.Ordinal) || !declarationPrefix.IsMatch(prefix)) continue;
        names.Add(match.Groups["name"].Value);
    }
    foreach (var name in names.Order(StringComparer.Ordinal))
        if (!section.Contains($"`{name}`", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"{header}: missing `{name}`");
            missing++;
        }
    Console.WriteLine($"{header}: checked {names.Count} distinct declaration names");
}
if (selfTest)
{
    Console.WriteLine(injectedMissing == 2 && missing == 2 ? "Missing-name detection self-test passed." : "Missing-name detection self-test failed.");
    return injectedMissing == 2 && missing == 2 ? 0 : 1;
}
Console.WriteLine(missing == 0 ? "All detected names are recorded. Review overloads and behavior separately." : $"Missing {missing} detected names.");
return missing == 0 ? 0 : 1;
