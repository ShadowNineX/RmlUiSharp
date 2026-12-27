#:property TargetFramework=net11.0
using System.Text;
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
    (Path: Path.Combine(root, "docs", "interface-inventory.md"), Headers: new[] { "SystemInterface.h", "FontEngineInterface.h", "RenderInterface.h", "FileInterface.h", "Event.h", "EventListener.h", "TextInputContext.h", "TextInputHandler.h", "Plugin.h" }),
    (Path: Path.Combine(root, "docs", "control-inventory.md"), Headers: new[] { "Elements/ElementForm.h", "Elements/ElementFormControl.h", "Elements/ElementFormControlInput.h", "Elements/ElementFormControlSelect.h", "Elements/ElementFormControlTextArea.h", "Elements/ElementProgress.h", "Elements/ElementTabSet.h" }),
    (Path: Path.Combine(root, "docs", "style-inventory.md"), Headers: new[] { "Box.h", "RenderBox.h", "Tween.h", "Property.h", "PropertyDefinition.h", "StyleSheetSpecification.h" }),
    (Path: Path.Combine(root, "docs", "data-inventory.md"), Headers: new[] { "DataModelHandle.h", "DataStructHandle.h", "DataTypeRegister.h", "DataVariable.h", "../Debugger/Debugger.h" }),
    (Path: Path.Combine(root, "docs", "stylesheet-inventory.md"), Headers: new[] { "StyleSheetContainer.h", "StyleSheet.h", "Factory.h" }),
    (Path: Path.Combine(root, "docs", "effect-inventory.md"), Headers: new[] { "Decorator.h", "Filter.h", "FontEffect.h", "FontEffectInstancer.h", "EffectSpecification.h", "PropertySpecification.h", "PropertyDictionary.h", "Spritesheet.h" }),
    (Path: Path.Combine(root, "docs", "factory-inventory.md"), Headers: new[] { "ContextInstancer.h", "ElementInstancer.h", "EventInstancer.h", "EventListenerInstancer.h", "ElementText.h", "ElementScroll.h", "ElementUtilities.h", "Stream.h" }),
    (Path: Path.Combine(root, "docs", "graphics-inventory.md"), Headers: new[] { "RenderManager.h", "Geometry.h", "Mesh.h", "MeshUtilities.h", "Texture.h", "CallbackTexture.h", "CompiledFilterShader.h", "Transform.h" }),
    (Path: Path.Combine(root, "docs", "value-inventory.md"), Headers: new[] { "Colour.h", "Colour.inl", "Math.h", "Matrix4.h", "Matrix4.inl", "NumericValue.h", "Rectangle.h", "TypeConverter.h", "TypeConverter.inl", "Variant.h", "Variant.inl", "Vector2.h", "Vector2.inl", "Vector3.h", "Vector3.inl", "Vector4.h", "Vector4.inl", "Vertex.h", "Unit.h", "TransformPrimitive.h" }),
    (Path: Path.Combine(root, "docs", "style-types-inventory.md"), Headers: new[] { "Animation.h", "ComputedValues.h", "ConvolutionFilter.h", "DataTypes.h", "DecorationTypes.h", "Element.inl", "FontGlyph.h", "FontMetrics.h", "ID.h", "Input.h", "PropertiesIteratorView.h", "PropertyIdSet.h", "PropertyParser.h", "RenderInterfaceCompatibility.h", "ScrollTypes.h", "StyleSheetTypes.h", "StyleTypes.h", "TextShapingContext.h" }),
    (Path: Path.Combine(root, "docs", "extension-inventory.md"), Headers: new[] { "BaseXMLParser.h", "ScriptInterface.h", "StreamMemory.h", "StringUtilities.h", "URL.h", "Utilities.h", "XMLNodeHandler.h", "XMLParser.h", "../Lottie/ElementLottie.h", "../Lua/IncludeLua.h", "../Lua/Interpreter.h", "../Lua/Lua.h", "../Lua/LuaType.h", "../Lua/LuaType.inl", "../Lua/Utilities.h", "../SVG/ElementSVG.h" }),
    (Path: Path.Combine(root, "docs", "foundation-inventory.md"), Headers: new[] { "../Core.h", "../Debugger.h", "../Lua.h", "../Config/Config.h", "Debug.h", "Dictionary.h", "Header.h", "Log.h", "ObserverPtr.h", "Platform.h", "Profiling.h", "Span.h", "StableVector.h", "Traits.h", "Types.h", "UniqueRenderResource.h", "Containers/robin_hood.h", "Containers/itlib/flat_map.hpp", "Containers/itlib/flat_set.hpp", "../Debugger/Header.h", "../Lua/Header.h" })
};
if (!Directory.Exists(headerDirectory) || inventories.Any(item => !File.Exists(item.Path)))
{
    Console.Error.WriteLine("Run from the repository root after building the release native bridge.");
    return 2;
}

var namePattern = new Regex(@"(?<name>[A-Za-z_]\w*)\s*\(", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
var declarationPrefix = new Regex(@"^[A-Za-z_][\w\s:<>,*&]*$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
var comments = new Regex(@"/\*[\s\S]*?\*/|//[^\r\n]*", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
var missing = 0;
var selfTest = args.Contains("--self-test", StringComparer.Ordinal);
var probes = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["Context.h"] = "`Update`",
    ["SystemInterface.h"] = "`GetElapsedTime`",
    ["Elements/ElementForm.h"] = "`Submit`",
    ["RenderBox.h"] = "`GetFillSize`",
    ["DataStructHandle.h"] = "`RegisterMember`",
    ["../Debugger/Debugger.h"] = "`SetVisible`",
    ["StyleSheet.h"] = "`GetKeyframes`",
    ["PropertySpecification.h"] = "`GetProperty`",
    ["ElementUtilities.h"] = "`GetStringWidth`",
    ["RenderManager.h"] = "`GetViewport`",
    ["CompiledFilterShader.h"] = "`AddHandleTo`",
    ["Log.h"] = "`ParseError`",
    ["Math.h"] = "`Round`",
    ["PropertyParser.h"] = "`ParseValue`",
    ["../Lua/Interpreter.h"] = "`DoString`",
    ["../Lua/Lua.h"] = "`Initialise`"
};
var declarations = new HashSet<(string Header, string Name)>();
var injectedMissing = 0;
foreach (var item in inventories)
foreach (var header in item.Headers)
{
    var inventory = File.ReadAllText(item.Path);
    if (selfTest && probes.TryGetValue(header, out var marker))
    {
        if (inventory.Contains(marker, StringComparison.Ordinal)) injectedMissing++;
        inventory = inventory.Replace(marker, "`removed-for-self-test`", StringComparison.Ordinal);
    }
    var title = $"## {header}";
    var start = inventory.IndexOf(title, StringComparison.Ordinal);
    if (start < 0) { Console.Error.WriteLine($"Missing section {title}"); missing++; continue; }
    start += title.Length;
    var end = inventory.IndexOf("\n## ", start, StringComparison.Ordinal);
    var section = inventory[start..(end < 0 ? inventory.Length : end)];
    if (string.IsNullOrWhiteSpace(section)) { Console.Error.WriteLine($"Empty section {title}"); missing++; continue; }
    // Container dependencies are accounted for in the report but disabled in our native build.
    if (header.StartsWith("Containers/", StringComparison.Ordinal)) continue;
    var names = new HashSet<string>(StringComparer.Ordinal);
    var freeFunctions = header is "Core.h" or "../Debugger/Debugger.h" or "Math.h" or "Utilities.h" or "Dictionary.h"
        or "../Lua/Lua.h" or "../Lua/Interpreter.h" or "../Lua/Utilities.h" or "Unit.h" or "Debug.h";
    var publicSection = freeFunctions || header == "StringUtilities.h";
    var privateSections = 0;
    // Ignore documentation examples and local constructions inside inline method bodies.
    var source = comments.Replace(File.ReadAllText(Path.Combine(headerDirectory, header)), " ");
    int bodyDepth = 0;
    bool possibleBody = false;
    foreach (var line in source.AsSpan().EnumerateLines())
    {
        var text = line.Trim().ToString();
        if (text.Length == 0) continue;
        if (bodyDepth != 0 || (possibleBody && text.StartsWith('{')))
        {
            bodyDepth = Math.Max(0, bodyDepth + line.Count('{') - line.Count('}'));
            possibleBody = false;
            continue;
        }
        possibleBody = text.Contains(')') && !text.Contains(';') && !text.StartsWith('#') &&
            !text.StartsWith("class ", StringComparison.Ordinal) && !text.StartsWith("struct ", StringComparison.Ordinal) &&
            !text.StartsWith("template ", StringComparison.Ordinal);
        if (possibleBody && text.Contains('{')) bodyDepth = Math.Max(0, line.Count('{') - line.Count('}'));
        if (!freeFunctions)
        {
            if (text == "public:") { publicSection = true; continue; }
            if (text is "protected:" or "private:")
            {
                publicSection = false;
                if (header == "DataModelHandle.h" && ++privateSections == 2) break;
                continue;
            }
        }
        if (header == "StringUtilities.h" && text.StartsWith("class ", StringComparison.Ordinal) && !text.EndsWith(';')) publicSection = false;
        if (!publicSection || text.StartsWith('/') || text.StartsWith('#') || text.StartsWith("return ", StringComparison.Ordinal)) continue;
        if (header == "Debug.h" && !text.Contains("RMLUICORE_API", StringComparison.Ordinal)) continue;
        if (header == "Core.h" && !text.StartsWith("RMLUICORE_API ", StringComparison.Ordinal)) continue;
        if (header == "../Debugger/Debugger.h" && !text.StartsWith("RMLUIDEBUGGER_API ", StringComparison.Ordinal)) continue;
        var match = namePattern.Match(text);
        if (!match.Success) continue;
        var name = match.Groups["name"].Value;
        if (name is "operator" or "constexpr" or "if" || name == Path.GetFileNameWithoutExtension(header)) continue;
        var prefix = text[..match.Groups["name"].Index].Trim();
        if (prefix.Length == 0 || prefix == "explicit" || prefix.StartsWith("typedef", StringComparison.Ordinal) ||
            prefix.EndsWith("::", StringComparison.Ordinal) || prefix.Contains("operator", StringComparison.Ordinal) ||
            !declarationPrefix.IsMatch(prefix)) continue;
        names.Add(name);
        declarations.Add((header, name));
    }
    foreach (var name in names.Order(StringComparer.Ordinal))
        if (!section.Contains($"`{name}`", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"{header}: missing `{name}`");
            missing++;
        }
    Console.WriteLine(names.Count == 0 ? $"{header}: manual inventory" : $"{header}: checked {names.Count} distinct declaration names");
}
// Use the very same tree as the declaration checks, including on clean CI runners.
var pinnedRoot = Directory.GetParent(headerDirectory)!.FullName;
var reportPath = Path.Combine(root, "docs", "header-coverage.md");
var scoped = new Dictionary<string, List<string>>(StringComparer.Ordinal);
foreach (var item in inventories)
foreach (var header in item.Headers)
{
    var file = Path.GetFullPath(Path.Combine(pinnedRoot, "Core", header));
    var relative = Path.GetRelativePath(pinnedRoot, file).Replace('\\', '/');
    if (!scoped.TryGetValue(relative, out var pages)) scoped[relative] = pages = [];
    pages.Add(Path.GetFileName(item.Path));
}
var files = Directory.EnumerateFiles(pinnedRoot, "*", SearchOption.AllDirectories)
    .Where(path => Path.GetExtension(path) is ".h" or ".hpp" or ".inl")
    .Select(path => Path.GetRelativePath(pinnedRoot, path).Replace('\\', '/'))
    .Order(StringComparer.Ordinal).ToArray();
var absent = scoped.Keys.Except(files, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
if (absent.Length != 0)
{
    foreach (var header in absent) Console.Error.WriteLine($"Scoped header missing from pinned tree: {header}");
    return 1;
}
var checkedNames = declarations.GroupBy(pair => Path.GetRelativePath(pinnedRoot,
    Path.GetFullPath(Path.Combine(headerDirectory, pair.Header))).Replace('\\', '/'), StringComparer.Ordinal)
    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
var report = new StringBuilder();
report.AppendLine("# Pinned RmlUi 6.3 header inventory coverage").AppendLine();
report.AppendLine("This audit covers every `.h`, `.hpp` and `.inl` file under the pinned `Include/RmlUi` tree. CI checks each detected function name against its linked inventory. **Manual** covers files with no declarations detected by the single-line check, including type definitions and inline implementations. **Dependency** identifies third-party containers excluded by the native configuration. Check the linked pages for gaps. Name counts do not measure overloads, behavioral parity or test coverage.").AppendLine();
report.AppendLine("Run `dotnet run --file tools/inventory.cs` to verify the inventories and this report. After changing inventory scope or the pinned include tree, regenerate the report with `dotnet run --file tools/inventory.cs -- --write-header-coverage`. The normal check is read-only. Add `-p:NuGetAudit=false` when running offline if NuGet audit is unavailable.").AppendLine();
report.AppendLine($"The inventory covers **{files.Count(scoped.ContainsKey)} of {files.Length} files**. The automated check tracks **{declarations.Count} distinct names by file** across **{checkedNames.Count} files**.").AppendLine();
foreach (var group in files.GroupBy(path => path.Contains('/') ? path[..path.LastIndexOf('/')] : ".", StringComparer.Ordinal)
    .OrderBy(group => group.Key, StringComparer.Ordinal))
{
    report.AppendLine($"## {(group.Key == "." ? "Root" : group.Key)}").AppendLine();
    report.AppendLine("| Header | Inventory status |").AppendLine("| --- | --- |");
    foreach (var path in group)
    {
        var check = checkedNames.TryGetValue(path, out var count) ? $"{count} checked" :
            path.StartsWith("Core/Containers/", StringComparison.Ordinal) ? "Dependency" : "Manual";
        var status = scoped.TryGetValue(path, out var pages)
            ? check + " · " + string.Join(", ", pages.Select(page => $"[{page}]({page})"))
            : "Unmapped";
        report.AppendLine($"| `{path}` | {status} |");
    }
    report.AppendLine();
}
var expectedReport = report.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
var writeReport = args.Contains("--write-header-coverage", StringComparer.Ordinal);
if (writeReport && !selfTest && missing == 0)
{
    File.WriteAllText(reportPath, expectedReport);
    Console.WriteLine($"Updated {Path.GetRelativePath(root, reportPath)}.");
}
var currentReport = File.Exists(reportPath) ? File.ReadAllText(reportPath).ReplaceLineEndings("\n") : "";
var reportMatches = currentReport == expectedReport && files.All(scoped.ContainsKey);
if (!reportMatches) Console.Error.WriteLine("Header coverage report is missing or stale. Run with --write-header-coverage.");
Console.WriteLine($"Pinned include audit: {files.Length} files, {files.Count(scoped.ContainsKey)} scoped, {files.Count(path => !scoped.ContainsKey(path))} unmapped. Checked {declarations.Count} distinct header/name pairs.");
if (selfTest)
{
    var passed = injectedMissing == probes.Count && missing == probes.Count && reportMatches;
    Console.WriteLine(passed ? "Missing-name detection self-test passed." : "Missing-name detection self-test failed.");
    return passed ? 0 : 1;
}
Console.WriteLine(missing == 0 ? "All detected names are recorded. Review overloads and behavior separately." : $"Missing {missing} detected names.");
return missing == 0 && reportMatches ? 0 : 1;
