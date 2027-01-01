#:property TargetFramework=net11.0
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
var cargoTarget = Environment.GetEnvironmentVariable("CARGO_TARGET_DIR");
var target = string.IsNullOrEmpty(cargoTarget)
    ? Path.Combine(root, "native", "rmlui-rs", "target")
    : Path.GetFullPath(cargoTarget, root);
var build = Path.Combine(target, "release", "build");
// Cargo supports both <crate>/<hash>/out and <crate>-<hash>/out layouts.
var upstreamIncludes = Directory.Exists(build)
    ? Directory.EnumerateDirectories(build, "rmlui-rs*")
        .SelectMany(path => Path.GetFileName(path) == "rmlui-rs" ? Directory.EnumerateDirectories(path) : [path])
        .Select(path => Path.Combine(path, "out", "core"))
        .Where(Directory.Exists)
        .OrderByDescending(File.GetLastWriteTimeUtc)
        .Select(path =>
        {
            var manifest = Path.Combine(path, "upstream-include-path.txt");
            return File.Exists(manifest)
                ? File.ReadAllText(manifest).Trim()
                : Path.Combine(path, "_deps", "rmlui-src", "Include");
        })
        .FirstOrDefault(path => File.Exists(Path.Combine(path, "RmlUi", "Core", "Core.h")))
    : null;
var headerDirectory = Path.Combine(upstreamIncludes ?? Path.Combine(root, "artifacts", "upstream", $"RmlUi-{DeclarationManifest.CurrentPin}", "Include"), "RmlUi", "Core");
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
var headerSignatures = new Dictionary<string, Dictionary<(string Name, string Signature), SortedSet<int>>>(StringComparer.Ordinal);
var inventoryReferences = new Dictionary<(string Header, string Name), List<InventoryReference>>();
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
    // Keep source line numbers while ignoring documentation and local constructions in inline bodies.
    var lines = comments.Replace(File.ReadAllText(Path.Combine(headerDirectory, header)),
        match => " " + new string('\n', match.ValueSpan.Count('\n'))).Split('\n');
    if (!headerSignatures.TryGetValue(header, out var signatures)) headerSignatures[header] = signatures = [];
    int bodyDepth = 0;
    bool possibleBody = false;
    for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
    {
        var text = lines[lineIndex].Trim();
        if (text.Length == 0) continue;
        if (bodyDepth != 0 || (possibleBody && text.StartsWith('{')))
        {
            bodyDepth = Math.Max(0, bodyDepth + text.AsSpan().Count('{') - text.AsSpan().Count('}'));
            possibleBody = false;
            continue;
        }
        possibleBody = text.Contains(')') && !text.Contains(';') && !text.StartsWith('#') &&
            !text.StartsWith("class ", StringComparison.Ordinal) && !text.StartsWith("struct ", StringComparison.Ordinal) &&
            !text.StartsWith("template ", StringComparison.Ordinal);
        if (possibleBody && text.Contains('{')) bodyDepth = Math.Max(0, text.AsSpan().Count('{') - text.AsSpan().Count('}'));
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
        RecordSignature(signatures, name, lines, lineIndex);
    }
    foreach (var name in names.Order(StringComparer.Ordinal))
        if (!section.Contains($"`{name}`", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"{header}: missing `{name}`");
            missing++;
        }
    var inventoryPath = Path.GetRelativePath(root, item.Path).Replace('\\', '/');
    var firstLine = inventory.AsSpan(0, start).Count('\n') + 1;
    foreach (var (name, reference) in FindInventoryReferences(inventoryPath, section, firstLine, names))
    {
        if (!inventoryReferences.TryGetValue((header, name), out var references))
            inventoryReferences[(header, name)] = references = [];
        references.Add(reference);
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
var signatureCount = headerSignatures.Values.Sum(signatures => signatures.Count);
var evidencePath = Path.Combine(root, "docs", "header-test-evidence.json");
var evidence = ReadEvidence(evidencePath);
var evidenceValid = evidence is not null && ValidateEvidence(root, headerDirectory, pinnedRoot, evidence, headerSignatures);
var evidenceIndex = IndexEvidence(evidenceValid ? evidence!.Entries : []);
var linkedByHeader = evidenceIndex.Select(group => group.Key.Header).CountBy(header => header, StringComparer.Ordinal)
    .ToDictionary(StringComparer.Ordinal);
var report = new StringBuilder();
report.AppendLine($"# Pinned RmlUi {DeclarationManifest.CurrentPin} header inventory coverage").AppendLine();
report.AppendLine("This audit covers every `.h`, `.hpp` and `.inl` file under the pinned `Include/RmlUi` tree. CI checks each detected function name against its linked inventory. **Manual** covers files with no names detected by the line-based check, including type definitions and inline implementations. **Dependency** identifies third-party containers excluded by the native configuration. The linked inventories describe available APIs, narrowed implementations and remaining gaps. Review test and ownership evidence there.").AppendLine();
report.AppendLine("Run `dotnet run --file tools/inventory.cs` to verify the inventories and this report. After changing inventory scope or the pinned include tree, regenerate the report with `dotnet run --file tools/inventory.cs -- --write-header-coverage`. The normal check is read-only. Add `-p:NuGetAudit=false` when running offline if NuGet audit is unavailable.").AppendLine();
report.AppendLine("Run `dotnet run --file tools/inventory.cs -- --write-declaration-manifest` to export `artifacts/upstream-parity/header-declarations.json`. It records the scope and inventory pages for each header, and the function name, normalized signature text and one-based source lines for each detected spelling. Multiline parameter lists and trailing qualifiers are retained. Within a header, identical normalized spellings share a row with every occurrence recorded. For exact matching, use the header path and the signature text together. `unresolvedNames` lists detected names without a captured signature.").AppendLine();
report.AppendLine("Each detected spelling can link to matching inventory entries by repository path and line. `familyStatus` reports a table row's explicit Available, Partial, Gap or Internal label for the whole family. A null status links to a name reference without a classified row. Multiple references retain their own labels and context. Use the referenced rows and the exact behavioral evidence to assess individual overloads.").AppendLine();
report.AppendLine("Declaration extraction starts from the same name detector used in CI. It follows balanced function parameters through a declaration or inline body opening. It preserves parameter names, default arguments and qualifiers as written. C++ namespaces, class scopes, preprocessing, equivalent type spellings, constructors, operators, enums and fields still need manual review.").AppendLine();
report.AppendLine("The [behavioral test catalog](header-test-evidence.json) records the cases asserted in managed and native tests and the exact header signatures they exercise. The inventory check verifies that each cited signature and test case still exists. The catalog records the tested source revision and platform qualification. Unlisted declarations carry no catalog assessment.").AppendLine();
report.AppendLine($"The inventory covers **{files.Count(scoped.ContainsKey)} of {files.Length} files**. The automated check tracks **{declarations.Count} distinct names by file** across **{checkedNames.Count} files**, with **{signatureCount} distinct signature spellings by file** available in the manifest.").AppendLine();
report.AppendLine($"**{evidenceIndex.Count} spellings** have at least one linked test. **{signatureCount - evidenceIndex.Count} spellings** have no exact test link yet. A linked test can exercise only part of a declaration. These figures measure catalog coverage and cannot establish API parity.").AppendLine();
report.AppendLine("In manifest schema 4, each declaration's `testEvidenceIndices` contains zero-based positions in `behavioralTestEvidence.entries` for the same header and signature. Native evidence identifies its test kind separately. The last column below counts distinct linked spellings over detected spellings. A dash means no spellings were detected.").AppendLine();
foreach (var group in files.GroupBy(path => path.Contains('/') ? path[..path.LastIndexOf('/')] : ".", StringComparer.Ordinal)
    .OrderBy(group => group.Key, StringComparer.Ordinal))
{
    report.AppendLine($"## {(group.Key == "." ? "Root" : group.Key)}").AppendLine();
    report.AppendLine("| Header | Inventory status | Linked / detected |").AppendLine("| --- | --- | ---: |");
    foreach (var path in group)
    {
        var check = checkedNames.TryGetValue(path, out var count) ? $"{count} checked" :
            path.StartsWith("Core/Containers/", StringComparison.Ordinal) ? "Dependency" : "Manual";
        var status = scoped.TryGetValue(path, out var pages)
            ? check + " · " + string.Join(", ", pages.Select(page => $"[{page}]({page})"))
            : "Unmapped";
        var relative = Path.GetRelativePath(headerDirectory, Path.Combine(pinnedRoot, path)).Replace('\\', '/');
        int detected = headerSignatures.GetValueOrDefault(relative)?.Count ?? 0;
        var linked = detected == 0 ? "—" : $"{linkedByHeader.GetValueOrDefault(path)} / {detected}";
        report.AppendLine($"| `{path}` | {status} | {linked} |");
    }
    report.AppendLine();
}
var expectedReport = report.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
var writeReport = args.Contains("--write-header-coverage", StringComparer.Ordinal);
if (writeReport && !selfTest && missing == 0 && evidenceValid)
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
    var signatureTestPassed = TestSignatureExtraction();
    Console.WriteLine(signatureTestPassed ? "Signature overload and deduplication self-test passed." : "Signature overload and deduplication self-test failed.");
    var evidenceTestPassed = evidenceValid && TestEvidenceMatching(evidence!.Entries[0], headerDirectory, pinnedRoot, headerSignatures);
    Console.WriteLine(evidenceTestPassed ? "Signature and xUnit evidence matching self-test passed." : "Signature and xUnit evidence matching self-test failed.");
    var referenceTestPassed = TestInventoryReferences();
    Console.WriteLine(referenceTestPassed ? "Inventory reference self-test passed." : "Inventory reference self-test failed.");
    return passed && signatureTestPassed && evidenceValid && evidenceTestPassed && referenceTestPassed ? 0 : 1;
}
Console.WriteLine(missing == 0 ? "All detected names are recorded in the inventories." : $"Missing {missing} detected names.");
if (missing != 0 || !reportMatches || !evidenceValid) return 1;
var writeManifest = args.Contains("--write-declaration-manifest", StringComparer.Ordinal);
var writeChecklist = args.Contains("--write-parity-checklist", StringComparer.Ordinal);
var checkChecklist = args.Contains("--check-parity-checklist", StringComparer.Ordinal);
if (writeManifest || writeChecklist || checkChecklist)
{
    var manifestPath = Path.Combine(root, "artifacts", "upstream-parity", "header-declarations.json");
    var headers = files.Select(path =>
    {
        var relative = Path.GetRelativePath(headerDirectory, Path.Combine(pinnedRoot, path)).Replace('\\', '/');
        var signatures = headerSignatures.GetValueOrDefault(relative);
        var entries = signatures?.OrderBy(pair => pair.Key.Name, StringComparer.Ordinal)
            .ThenBy(pair => pair.Key.Signature, StringComparer.Ordinal)
            .Select(pair => new DeclarationEntry(pair.Key.Name, pair.Key.Signature, [.. pair.Value],
                inventoryReferences.GetValueOrDefault((relative, pair.Key.Name)) ?? [],
                [.. evidenceIndex[(path, pair.Key.Signature)]])).ToArray() ?? [];
        var scope = path switch
        {
            _ when checkedNames.ContainsKey(path) => "name-checked",
            _ when path.StartsWith("Core/Containers/", StringComparison.Ordinal) => "excluded-dependency",
            _ => "manual-only"
        };
        var unresolvedNames = declarations.Where(pair => pair.Header == relative).Select(pair => pair.Name)
            .Except(entries.Select(entry => entry.Name), StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return new HeaderEntry(path, scope, scoped[path], entries, unresolvedNames);
    }).ToArray();
    var manifest = new DeclarationManifest(4, DeclarationManifest.CurrentPin, "identifier-recorded", "linked-inventory-families", "selected-behavioral-tests", headers, evidence!);
    if (writeManifest)
    {
        var json = JsonSerializer.Serialize(manifest, InventoryJsonContext.Default.DeclarationManifest);
        Directory.CreateDirectory(Path.GetDirectoryName(manifestPath)!);
        File.WriteAllText(manifestPath, json.ReplaceLineEndings("\n") + "\n");
        Console.WriteLine($"Wrote {signatureCount} signatures to {Path.GetRelativePath(root, manifestPath)}.");
    }

    if (writeChecklist || checkChecklist)
    {
        var checklistPath = Path.Combine(root, "docs", "parity-checklist.md");
        var current = File.Exists(checklistPath) ? File.ReadAllText(checklistPath).ReplaceLineEndings("\n") : "";
        var recordedDate = Regex.Match(current, @"(?m)^Updated ([0-9]{4}-[0-9]{2}-[0-9]{2}) \(UTC\)\.$",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking).Groups[1].Value;
        var updated = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!writeChecklist && !DateOnly.TryParseExact(recordedDate, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out updated))
        {
            Console.Error.WriteLine("Parity checklist has no valid update date. Run with --write-parity-checklist.");
            return 1;
        }

        var checklist = RenderParityChecklist(root, manifest, signatureCount, evidenceIndex.Count, updated);
        if (writeChecklist)
            File.WriteAllText(checklistPath, checklist);
        else if (current != checklist)
        {
            Console.Error.WriteLine("Parity checklist is stale. Run with --write-parity-checklist.");
            return 1;
        }

        Console.WriteLine($"{(writeChecklist ? "Wrote" : "Verified")} {Path.GetRelativePath(root, checklistPath)}.");
    }
}
return 0;

static string RenderParityChecklist(string root, DeclarationManifest manifest, int signatureCount, int evidenceCount, DateOnly updated)
{
    const string linked = "Exact evidence linked";
    const string needs = "Needs exact evidence";
    const string gap = "Gap";
    const string manual = "Needs manual review";
    const string reviewed = "Reviewed manually";
    const string internalState = "Internal";
    const string excluded = "Excluded dependency";
    var counts = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [linked] = 0, [needs] = 0, [gap] = 0, [manual] = 0, [reviewed] = 0, [internalState] = 0, [excluded] = 0
    };
    var declarations = new StringBuilder("## Declarations\n\n");
    var reviews = new StringBuilder("## Manual header reviews and exclusions\n\n");
    var headers = new HashSet<string>(StringComparer.Ordinal);
    var keys = new HashSet<(string Header, string Signature)>();
    var inventoryLines = new Dictionary<string, string[]>(StringComparer.Ordinal);
    const string reviewFile = "manual-header-review.md";
    var reviewRows = File.ReadLines(Path.Combine(root, "docs", reviewFile))
        .Select((line, index) => (Match: Regex.Match(line, @"^\| `([^`]+)` \| (.+) \|$",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking), Line: index + 1))
        .Where(row => row.Match.Success)
        .ToDictionary(row => row.Match.Groups[1].Value, row => row.Line, StringComparer.Ordinal);
    int exact = 0;
    string upstream = $"https://github.com/mikke89/RmlUi/blob/{manifest.PinnedVersion}/Include/RmlUi";

    foreach (var header in manifest.Headers)
    {
        if (!headers.Add(header.Path))
            throw new InvalidDataException($"Duplicate checklist header {header.Path}.");
        var section = header.Scope == "name-checked" ? declarations : reviews;
        var pages = string.Join(" · ", header.InventoryPages.Select(page => $"[{page}]({page})"));
        section.AppendLine($"### `{header.Path}`").AppendLine()
            .AppendLine($"[Upstream header]({upstream}/{header.Path}) · {pages}").AppendLine();
        if (header.Scope != "name-checked")
        {
            if (header.Scope == "excluded-dependency")
                Item(section, excluded, "Vendored container disabled by `RMLUI_NO_THIRDPARTY_CONTAINERS` · No exact evidence");
            else if (reviewRows.Remove(header.Path, out int reviewLine))
                Item(section, reviewed, $"[Source review and managed coverage]({reviewFile}?plain=1#L{reviewLine})");
            else
                Item(section, manual, "Review the header and its inventory section for declarations the name check cannot extract · No exact evidence");
        }

        foreach (var entry in header.Declarations)
        {
            if (!keys.Add((header.Path, entry.Signature)))
                throw new InvalidDataException($"Duplicate checklist signature in {header.Path}: {entry.Signature}");
            var cases = entry.TestEvidenceIndices.Select(index => manifest.BehavioralTestEvidence.Entries[index])
                .DistinctBy(test => (test.TestKind, test.TestFile, test.TestMethod)).ToArray();
            if (cases.Length != 0) exact++;
            var statuses = entry.InventoryReferences.Select(reference => reference.FamilyStatus)
                .OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
            var state = statuses.Contains(gap, StringComparer.Ordinal) ? gap :
                statuses is [internalState] ? internalState : cases.Length != 0 ? linked : needs;
            var links = cases.Length == 0 ? "No exact evidence" : string.Join(", ", cases.Select(test => test.TestKind switch
            {
                "nativeFixture" => $"[`{test.TestMethod}`](../{test.TestFile}) (native fixture)",
                "nativeCompileFailure" => $"[`{test.TestMethod}`](../{test.TestFile}) (native compile rejection)",
                "upstreamUnit" => $"[`{test.TestMethod}`](https://github.com/mikke89/RmlUi/blob/{manifest.PinnedVersion}/{test.TestFile}) (upstream native test)",
                _ => $"[`{test.TestMethod}`](../{test.TestFile})"
            }));
            var references = string.Join(", ", entry.InventoryReferences.Where(reference => reference.FamilyStatus is not null)
                .Distinct().Select(reference =>
                    $"[{reference.FamilyStatus}]({Path.GetFileName(reference.Path)}?plain=1#L{reference.Line})"));
            var annotations = references.Length == 0 ? "" : $" · Inventory {references}";
            if (state == internalState)
            {
                var reference = entry.InventoryReferences.First(reference => reference.FamilyStatus == internalState);
                if (!inventoryLines.TryGetValue(reference.Path, out var lines))
                    inventoryLines[reference.Path] = lines = File.ReadAllLines(Path.Combine(root, reference.Path));
                var row = lines[reference.Line - 1];
                annotations += " · " + row[..row.LastIndexOf('|')].Split('|', 3)[2].Trim();
            }

            var source = string.Join(", ", entry.SourceLines);
            Item(section, state, $"{CodeSpan(entry.Signature)} · {(entry.SourceLines.Length == 1 ? "line" : "lines")} {source} · {links}{annotations}");
        }
        foreach (var name in header.UnresolvedNames)
            Item(section, manual, $"{CodeSpan(name)} · Signature extraction did not resolve this name · No exact evidence");
        section.AppendLine();
    }

    if (reviewRows.Count != 0)
        throw new InvalidDataException($"Unexpected manual header reviews: {string.Join(", ", reviewRows.Keys)}.");
    if (keys.Count != signatureCount || exact != evidenceCount)
        throw new InvalidDataException("Checklist signature and evidence totals differ from the header coverage report.");

    var result = new StringBuilder("# RmlUiSharp public parity checklist\n\n");
    result.AppendLine($"Updated {updated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} (UTC).").AppendLine()
        .AppendLine($"Pinned upstream [RmlUi {manifest.PinnedVersion} headers](https://github.com/mikke89/RmlUi/tree/{manifest.PinnedVersion}/Include/RmlUi).")
        .AppendLine()
        .AppendLine(FormattableString.Invariant($"**{headers.Count:N0} headers · {counts.Values.Sum():N0} checklist items · {keys.Count:N0} detected signature spellings.**"))
        .AppendLine($"{exact} spellings have exact linked evidence. {keys.Count - exact} have no exact link, including {counts[internalState]} classified internal.")
        .AppendLine()
        .AppendLine("| State | Items |").AppendLine("| --- | ---: |");
    foreach (var (state, count) in counts) result.AppendLine($"| {state} | {count} |");
    result.AppendLine().AppendLine("## How to use").AppendLine()
        .AppendLine("Take a batch of unchecked items from one header. Exercise the real behavior and link each exact signature to its test in [header-test-evidence.json](header-test-evidence.json). Update the relevant inventory and regenerate [header coverage](header-coverage.md) and this checklist. Regeneration checks items with valid exact evidence. Native links verify their stated C++ behavior. Managed links verify the binding route stated in their scope. One linked test may cover only part of a signature's behavior.")
        .AppendLine()
        .AppendLine("```powershell")
        .AppendLine("dotnet run --file tools/inventory.cs -- --write-header-coverage --write-declaration-manifest --write-parity-checklist")
        .AppendLine("dotnet run --file tools/inventory.cs -- --check-parity-checklist")
        .AppendLine("```").AppendLine()
        .AppendLine("Inventory labels apply to function families. A documented gap takes precedence over evidence. Other public spellings stay open until the exact header and signature pair has evidence. Manual review marks record a source audit. Excluded dependencies remain unchecked.")
        .AppendLine().Append(declarations).Append(reviews);
    return result.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";

    void Item(StringBuilder section, string state, string description)
    {
        counts[state]++;
        section.AppendLine($"- [{(state == linked || state == reviewed ? "x" : " ")}] **{state}** · {description}");
    }

    static string CodeSpan(string value)
    {
        int ticks = value.Count(character => character == '`');
        if (ticks == 0) return $"`{value}`";
        var fence = new string('`', ticks + 1);
        return $"{fence} {value} {fence}";
    }
}

static IEnumerable<(string Name, InventoryReference Reference)> FindInventoryReferences(string path, string section, int firstLine, IEnumerable<string> names)
{
    string[] lines = section.Split('\n');
    for (var index = 0; index < lines.Length; index++)
    {
        var line = lines[index];
        var row = Regex.Match(line, @"^\|\s*([^|]+?)\s*\|\s*(Available|Partial|Gap|Internal)\b.*\|\s*$",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        var members = row.Success ? row.Groups[1].Value : line;
        var reference = new InventoryReference(path, firstLine + index, row.Success ? row.Groups[2].Value : null);
        foreach (var name in names)
            if (members.Contains($"`{name}`", StringComparison.Ordinal))
                yield return (name, reference);
    }
}

static bool TestInventoryReferences()
{
    const string file = "docs/fixture.md";
    const string section = "\n| `Get`, `Set` | Partial through `GetValue`. |\n`GetValue` is described here.\n| `Release` | Internal. |";
    var references = FindInventoryReferences(file, section, 4, ["Get", "Set", "GetValue", "Release"]).ToArray();
    return references.SequenceEqual(new (string, InventoryReference)[]
    {
        ("Get", new(file, 5, "Partial")),
        ("Set", new(file, 5, "Partial")),
        ("GetValue", new(file, 6, null)),
        ("Release", new(file, 7, "Internal"))
    });
}

static ILookup<(string Header, string Signature), int> IndexEvidence(BehavioralTestEvidence[] entries) =>
    entries.SelectMany((entry, index) => entry.Signatures.Distinct(StringComparer.Ordinal)
        .Select(signature => (entry.Header, Signature: signature, Index: index)))
        .ToLookup(item => (item.Header, item.Signature), item => item.Index);

static TestEvidenceCatalog? ReadEvidence(string path)
{
    try
    {
        return JsonSerializer.Deserialize(File.ReadAllText(path), InventoryJsonContext.Default.TestEvidenceCatalog)
            ?? throw new JsonException("Expected a test evidence catalog.");
    }
    catch (Exception error) when (error is JsonException or IOException)
    {
        Console.Error.WriteLine($"Could not read header-test-evidence.json: {error.Message}");
        return null;
    }
}

static bool ValidateEvidence(string root, string headerDirectory, string pinnedRoot, TestEvidenceCatalog evidence,
    Dictionary<string, Dictionary<(string Name, string Signature), SortedSet<int>>> headerSignatures)
{
    if (evidence.PinnedVersion != DeclarationManifest.CurrentPin || evidence.Entries is not { Length: > 0 } ||
        evidence.Verification is null)
    {
        Console.Error.WriteLine("Test evidence requires the pinned version, verification details and at least one entry.");
        return false;
    }

    bool valid = true;
    foreach (var entry in evidence.Entries)
    {
        if (!HasEvidenceSignatures(entry, headerDirectory, pinnedRoot, headerSignatures))
        {
            Console.Error.WriteLine($"Test evidence contains an unresolved signature for {entry.Header} in {entry.TestMethod}.");
            valid = false;
        }

        if (!HasEvidenceTest(root, pinnedRoot, entry))
        {
            Console.Error.WriteLine($"Test evidence references an invalid or missing test: {entry.TestFile}::{entry.TestMethod}.");
            valid = false;
        }
    }

    if (valid) Console.WriteLine($"Validated {evidence.Entries.Length} test evidence entries.");
    return valid;
}

static bool HasEvidenceSignatures(BehavioralTestEvidence entry, string headerDirectory, string pinnedRoot,
    Dictionary<string, Dictionary<(string Name, string Signature), SortedSet<int>>> headerSignatures)
{
    var file = Path.GetFullPath(Path.Combine(pinnedRoot, entry.Header));
    if (Path.GetRelativePath(pinnedRoot, file).Replace('\\', '/') != entry.Header) return false;
    var relative = Path.GetRelativePath(headerDirectory, file).Replace('\\', '/');
    var known = headerSignatures.GetValueOrDefault(relative);
    return known is not null && entry.Signatures is { Length: > 0 } &&
        entry.Signatures.All(signature => known.Keys.Any(key => key.Signature == signature));
}

static bool HasEvidenceTest(string root, string pinnedRoot, BehavioralTestEvidence entry)
{
    var pattern = entry.TestKind switch
    {
        null => @"\Atests/(?:[A-Za-z0-9_][\w.-]*/)+[A-Za-z0-9_][\w.-]*\.cs\z",
        "nativeFixture" or "nativeCompileFailure" => @"\Anative/rmlui-rs/tests/[A-Za-z0-9_][\w.-]*\.cpp\z",
        "upstreamUnit" => @"\ATests/Source/UnitTests/[A-Za-z0-9_][\w.-]*\.cpp\z",
        _ => null
    };
    if (pattern is null || !Regex.IsMatch(entry.TestFile, pattern,
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)) return false;

    var testRoot = entry.TestKind == "upstreamUnit" ? Path.GetFullPath(Path.Combine(pinnedRoot, "..", "..")) : root;
    var testPath = Path.Combine(testRoot, entry.TestFile);
    if (!File.Exists(testPath)) return false;
    var source = File.ReadAllText(testPath);
    return entry.TestKind switch
    {
        "nativeFixture" or "nativeCompileFailure" => IsNativeFixtureCase(source, entry.TestMethod),
        "upstreamUnit" => IsUpstreamUnitCase(source, entry.TestMethod),
        _ => IsTestMethod(source, entry.TestMethod)
    };
}

static bool IsTestMethod(string source, string method) => Regex.IsMatch(source,
    $@"(?m)^\s*\[(?:Fact|Theory)\]\s*(?:\[[^\r\n]+\]\s*)*public\s+(?:async\s+)?(?:void|Task)\s+{Regex.Escape(method)}\s*\(",
    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

static bool IsNativeFixtureCase(string source, string method)
{
    var name = Regex.Escape(method);
    var entryPoint = Regex.Match(source, @"(?m)^\s*int\s+main\s*\([^)]*\)\s*\{",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    return Regex.IsMatch(method, @"\A[A-Za-z_]\w*\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking) &&
        entryPoint.Success &&
        Regex.IsMatch(source[..entryPoint.Index], $@"\b(?:void|bool)\s+{name}\s*\([^()]*\)\s*\{{",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking) &&
        Regex.IsMatch(source[(entryPoint.Index + entryPoint.Length)..], $@"\b{name}\s*\([^()]*\)",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
}

static bool IsUpstreamUnitCase(string source, string name) => Regex.IsMatch(source,
    $"(?m)^\\s*TEST_CASE\\s*\\(\\s*\"{Regex.Escape(name)}\"\\s*\\)",
    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

static bool TestEvidenceMatching(BehavioralTestEvidence entry, string headerDirectory, string pinnedRoot,
    Dictionary<string, Dictionary<(string Name, string Signature), SortedSet<int>>> headerSignatures)
{
    var changedOverload = entry with { Signatures = ["unlisted " + entry.Signatures[0]] };
    var index = IndexEvidence([entry, changedOverload, entry with { Header = "other.h" }, entry]);
    const string fixture = "[Fact]\npublic void UsesNativeLayer() {}\npublic void Helper() {}";
    return index[(entry.Header, entry.Signatures[0])].SequenceEqual([0, 3]) &&
        index[(entry.Header, changedOverload.Signatures[0])].SequenceEqual([1]) &&
        !index[("missing.h", entry.Signatures[0])].Any() &&
        HasEvidenceSignatures(entry, headerDirectory, pinnedRoot, headerSignatures) &&
        !HasEvidenceSignatures(changedOverload, headerDirectory, pinnedRoot, headerSignatures) &&
        IsTestMethod(fixture, "UsesNativeLayer") && !IsTestMethod(fixture, "Helper") && !IsTestMethod(fixture, "RenamedLayerTest") &&
        IsNativeFixtureCase("void ChecksProxy() {}\nint main() { ChecksProxy(); }", "ChecksProxy") &&
        !IsNativeFixtureCase("void ChecksProxy() {}\nint main() {}", "ChecksProxy") &&
        IsUpstreamUnitCase("TEST_CASE(\"native.case\") {}", "native.case") &&
        !IsUpstreamUnitCase("TEST_CASE(\"native.case.extra\") {}", "native.case");
}

static void RecordSignature(Dictionary<(string Name, string Signature), SortedSet<int>> signatures,
    string name, string[] lines, int lineIndex)
{
    if (SignatureReader.Read(lines.AsSpan(lineIndex)) is not { } signature) return;
    if (!signatures.TryGetValue((name, signature), out var occurrences)) signatures[(name, signature)] = occurrences = [];
    occurrences.Add(lineIndex + 1);
}

static bool TestSignatureExtraction()
{
    string[] lines =
    [
        "    virtual void Load(const String& path, ",
        "        Span<const byte> data = {}) const = 0;",
        "    virtual void Load(const String& path, Span<const byte> data = {}) const = 0;",
        "    virtual void Load(const String& path, Span<const byte> data = {}) const = 0;",
        "    virtual void Load(Span<const byte> data);",
        "    int Width(StringView label = \"semi; colon ( )  {\") const { return 1; }"
    ];
    var signatures = new Dictionary<(string Name, string Signature), SortedSet<int>>();
    for (int line = 0; line < lines.Length; line++)
        if (line != 1) RecordSignature(signatures, line == 5 ? "Width" : "Load", lines, line);
    RecordSignature(signatures, "Load", lines, 0); // Multiple inventory pages can reference one declaration.
    return signatures.Count == 3 &&
        signatures.TryGetValue(("Load", "virtual void Load(const String& path, Span<const byte> data = {}) const = 0"), out var repeated) &&
        repeated.SequenceEqual([1, 3, 4]) &&
        signatures.TryGetValue(("Load", "virtual void Load(Span<const byte> data)"), out var overload) && overload.SequenceEqual([5]) &&
        signatures.TryGetValue(("Width", "int Width(StringView label = \"semi; colon ( )  {\") const"), out var inline) && inline.SequenceEqual([6]);
}

sealed record InventoryReference(string Path, int Line, string? FamilyStatus);
sealed record DeclarationEntry(string Name, string Signature, int[] SourceLines, List<InventoryReference> InventoryReferences,
    int[] TestEvidenceIndices);
sealed record HeaderEntry(string Path, string Scope, List<string> InventoryPages, DeclarationEntry[] Declarations, string[] UnresolvedNames);
sealed record DeclarationManifest(int SchemaVersion, string PinnedVersion, string MappingEvidence, string ImplementationEvidence,
    string TestEvidence, HeaderEntry[] Headers, TestEvidenceCatalog BehavioralTestEvidence)
{
    public const string CurrentPin = "6.3";
}

sealed record TestEvidenceCatalog(string PinnedVersion, EvidenceVerification Verification, BehavioralTestEvidence[] Entries);
sealed record EvidenceVerification(string SourceRevision, string RuntimeIdentifier, string[] TargetFrameworks, string Command,
    string Log, string Result, string PlatformQualification);
sealed record BehavioralTestEvidence(string Header, string[] Signatures, string TestFile, string TestMethod, string Scope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TestKind = null);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(DeclarationManifest))]
[JsonSerializable(typeof(TestEvidenceCatalog))]
partial class InventoryJsonContext : JsonSerializerContext;

sealed class SignatureReader
{
    private readonly StringBuilder _text = new();
    private int _parentheses;
    private char _quote;
    private bool _sawParameters;
    private bool _pendingSpace;
    private bool _escaped;

    public static string? Read(ReadOnlySpan<string> lines)
    {
        var reader = new SignatureReader();
        foreach (var raw in lines)
        {
            var line = raw.AsSpan().Trim();
            if (line.StartsWith("#", StringComparison.Ordinal)) break;
            if (reader.AppendLine(line)) return reader._text.ToString();
        }
        return null;
    }

    private bool AppendLine(ReadOnlySpan<char> line)
    {
        foreach (var ch in line)
        {
            if (_quote == '\0' && _sawParameters && _parentheses == 0 && ch is ';' or '{') return true;
            if (_quote == '\0' && char.IsWhiteSpace(ch)) { _pendingSpace = true; continue; }

            if (_pendingSpace && _text.Length > 0) _text.Append(' ');
            _pendingSpace = false;
            _text.Append(ch);
            TrackDelimiter(ch);
        }
        _pendingSpace = true;
        return false;
    }

    private void TrackDelimiter(char ch)
    {
        if (_quote != '\0')
        {
            if (!_escaped && ch == _quote) _quote = '\0';
            _escaped = !_escaped && ch == '\\';
            return;
        }

        switch (ch)
        {
            case '\'' or '"': _quote = ch; break;
            case '(': _sawParameters = true; _parentheses++; break;
            case ')': _parentheses--; break;
        }
    }
}
