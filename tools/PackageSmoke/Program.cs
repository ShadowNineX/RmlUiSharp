using System.Collections.ObjectModel;
using System.Numerics;
using RmlUiSharp;

[assembly: RmlGenerateSchema<GenericSmokeModel<int>>]

#if SMOKE_EXTENSIONS
SmokeRendererPackages();
#endif
if (RmlStringUtilities.DecodeRml("&lt;&#128640;") != "<🚀")
    throw new InvalidOperationException("The packaged native string utilities did not decode RML entities.");
if (!RmlVariant.TryConvert("1.25px, -2", out Vector2 ownedVector) || ownedVector != new Vector2(1.25f, -2))
    throw new InvalidOperationException("The packaged owned variant converter did not parse a vector before session startup.");
if (!RmlVariant.ContentEquals(ownedVector, new Vector2(1.25f, -2)) || RmlVariant.ContentEquals(1, 1u))
    throw new InvalidOperationException("The packaged variant equality did not preserve exact storage types.");
if (!RmlVariant.TryConvert("2", out DayOfWeek weekday) || weekday != DayOfWeek.Tuesday)
    throw new InvalidOperationException("The packaged owned variant converter did not convert an enum.");
if (!RmlVariant.TryConvert(DayOfWeek.Tuesday, out long weekdayNumber) || weekdayNumber != 2)
    throw new InvalidOperationException("The packaged owned variant converter did not accept a boxed enum operand.");
var renderer = new SmokeRenderer();
var clock = new SmokeClock();
var builder = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock);
#if SMOKE_EXTENSIONS
var lottieImageOpened = false;
builder.WithSvg().WithLottie(useFileInterfaceForExternalImages: true).WithFileInterface(path =>
{
    if (Path.GetFileName(path) != "smoke-raster.png")
        return File.Exists(path) ? File.OpenRead(path) : null;

    lottieImageOpened = true;
    return new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAYAAACp8Z5+AAAAEklEQVR4nGP4z8DwHxkzkC4AADxAH+HggXe0AAAAAElFTkSuQmCC"));
});
#endif
#if SMOKE_LUA
builder.WithLua();
#endif
using var ui = builder.Build(static session => session.LogMessage(RmlLogType.Info, "Packaged RmlUi diagnostic."));
if (ui.FormatVariant(new Vector2(1.25f, -2)) != "1.25, -2")
    throw new InvalidOperationException("The packaged variant converter did not format a vector.");
if (!ui.TryParseVariant("1.25px, -2", out Vector2 parsedVector) || parsedVector != new Vector2(1.25f, -2))
    throw new InvalidOperationException("The packaged variant converter did not parse a vector.");
if (!ui.TryParseVariant("18446744073709551615px", out ulong parsedInteger) || parsedInteger != ulong.MaxValue)
    throw new InvalidOperationException("The packaged variant converter lost an unsigned 64-bit integer.");
if (!ui.TryParseVariant("#80ff00cc", out RmlColor parsedColor) || parsedColor != new RmlColor(128, 255, 0, 204))
    throw new InvalidOperationException("The packaged byte-color converter did not preserve the RCSS channels.");
if (!ui.TryParsePropertyDeclaration("transition", "width 1s linear-out", out var transitionProperties) ||
    transitionProperties is not [{ Value: RmlComputedTransitionList { Entries.Count: 1 } }])
    throw new InvalidOperationException("The packaged style parser did not return an owned authored transition.");
if (!ui.TryParsePropertyDeclaration("animation", "Pulse 1s linear-out", out var animationProperties) ||
    animationProperties.Count != 1 || animationProperties[0].Value is not IReadOnlyList<RmlComputedAnimation> animations ||
    animations.Count != 1 || animations[0].Name != "Pulse")
    throw new InvalidOperationException("The packaged style parser did not return an owned authored animation.");
ui.RegisterStyleShorthand("smoke-flex", ["flex-grow", "flex-shrink", "flex-basis"], RmlShorthandType.Flex);
if (!ui.TryParsePropertyDeclaration("smoke-flex", "2 3 4px", out var flexProperties) || flexProperties.Count != 3)
    throw new InvalidOperationException("The packaged style parser did not expand the custom Flex shorthand.");
var alpha = new byte[1];
new RmlConvolutionFilter(0, [0.5f]).Run([40], (1, 1), RmlGlyphBitmapFormat.A8, alpha, (1, 1), 1, RmlGlyphBitmapFormat.A8);
if (alpha[0] != 20)
    throw new InvalidOperationException("The packaged convolution filter did not write the expected alpha.");
if (ui.FormatUnit(RmlUnit.Px) != "px" || ui.FormatNumericValue(new(12.5f, RmlUnit.Percent)) != "12.5%")
    throw new InvalidOperationException("The packaged native formatter lost a numeric unit.");
if (ui.TryMeasureText("x", "unregistered-smoke-face", 16, out var missingFace) || missingFace != default)
    throw new InvalidOperationException("The packaged font engine unexpectedly resolved an unregistered face.");
#if SMOKE_LUA
if (args is [var interpreter])
{
    var pluginVersion = LuaExtensions.LuaVersion;
    if (interpreter == "LuaJIT 2.1")
    {
        if (!pluginVersion.StartsWith(interpreter, StringComparison.Ordinal))
            throw new InvalidOperationException($"Expected {interpreter}, loaded {pluginVersion}.");
        using var version = ui.CompileLua("assert(jit and _VERSION == 'Lua 5.1'); return jit.version", "packaged-interpreter");
        if (version.Invoke([], resultCount: 1) is not [string runningVersion] || runningVersion != pluginVersion)
            throw new InvalidOperationException($"The running LuaJIT interpreter did not match {pluginVersion}.");
    }
    else
    {
        using var version = ui.CompileLua("assert(jit == nil); return _VERSION", "packaged-interpreter");
        if (pluginVersion != interpreter || version.Invoke([], resultCount: 1) is not [string runningVersion] || runningVersion != interpreter)
            throw new InvalidOperationException($"Expected {interpreter} in the plugin and running interpreter. Loaded {pluginVersion}.");
    }
    Console.WriteLine($"Verified packaged interpreter {pluginVersion}.");
}
if (ui.TryCompileLua("local =", out var invalidChunk, "packaged-invalid-chunk") || invalidChunk is not null)
    throw new InvalidOperationException("The packaged Lua compiler accepted invalid source.");
if (!ui.TryCompileLua("return 'compiled'", out var compiledChunk, "packaged-try-chunk"))
    throw new InvalidOperationException("The packaged Lua compiler rejected valid source after a syntax error.");
using (compiledChunk)
{
    if (!compiledChunk.TryInvoke([], out var result, 1) || result[0] is not "compiled")
        throw new InvalidOperationException("The packaged Lua compiler returned an unusable chunk.");
}
using (var chunk = ui.CompileLua("local value = ...; return value .. ' Lua'", "packaged-chunk"))
{
    if (chunk.Invoke(["RmlUi"], resultCount: 1) is not ["RmlUi Lua"])
        throw new InvalidOperationException("The packaged Lua chunk did not return its typed result.");
}
using (var chunk = ui.CompileLua("local value = ...; return value.x + value.y", "packaged-vector"))
{
    if (!ui.TryExecuteLua("smoke_chunk_ran = true") || chunk.Invoke([new Vector2(1.5f, 0.5f)], resultCount: 1) is not [2d])
        throw new InvalidOperationException("The packaged Lua chunk did not convert its owned vector argument.");
}
var luaState = ui.GetLuaState();
var stackDepth = luaState.StackDepth;
ui.ExecuteLua("local prefix = 'hello '; _G['smoke.greet'] = function(name) return prefix .. name end");
using (var greeting = ui.CaptureLuaFunction("smoke.greet"))
{
    ui.ExecuteLua("_G['smoke.greet'] = function() return 'replacement' end; collectgarbage()");
    using var replacement = ui.CaptureLuaFunction("smoke.greet");
    if (greeting.Invoke(["Lua"], resultCount: 1) is not ["hello Lua"] ||
        replacement.Invoke([], resultCount: 1) is not ["replacement"])
        throw new InvalidOperationException("The packaged Lua module lost a captured closure after global reassignment.");
}
ui.SetLuaGlobalVariant("caption", "A\0B");
if (ui.GetLuaGlobalScalar("caption") is not "A\0B" || ui.GetLuaGlobalVariant("caption") is not "A")
    throw new InvalidOperationException("The packaged Lua scalar and variant readers lost their distinct string conversions.");
ui.SetLuaGlobalVariant("offset", new Vector2(1.5f, -2))
    .SetLuaGlobalVariant("tint", new RmlColor(255, 0, 128, 64))
    .SetLuaGlobalVariant("linear", new RmlColorF(0, 0.25f, 0.5f))
    .SetLuaGlobalVariant("integer_point", (16_777_217, -16_777_219));
ui.ExecuteLua("assert(offset.x == 1.5 and offset.y == -2 and tint.alpha == 64 and linear.green == 0.25)");
ui.ExecuteLua("assert(getmetatable(integer_point) == Vector2i and integer_point.x == 16777217 and integer_point.y == -16777219)");
if (ui.GetLuaGlobalVariant("integer_point") is not ValueTuple<int, int> point || point != (16_777_217, -16_777_219))
    throw new InvalidOperationException("The packaged Lua module did not preserve the integer vector coordinates.");
ui.SetLuaGlobalIndex("selected", 1);
if (ui.GetLuaGlobalIndex("selected") != 1 || luaState.StackDepth != stackDepth)
    throw new InvalidOperationException("The packaged Lua helpers did not preserve the active interpreter stack.");
var counter = new LuaSmokeCounter();
ui.BindLuaObject("counter", counter, new RmlLuaObject<LuaSmokeCounter>()
    .AllowVectorAndColorArguments()
    .Property("value", target => target.Value, (target, value) => target.Value = Convert.ToInt64(value))
    .Method("sum", (_, arguments) => arguments[0] is Vector2 vector ? (double)vector.X + vector.Y : null)
    .Method("next", (target, _) => ++target.Value));
ui.ExecuteLua("counter.value = 41; assert(counter:next() == 42); assert(counter:sum(offset) == -0.5)");
if (counter.Value != 42 || luaState.StackDepth != stackDepth)
    throw new InvalidOperationException("The packaged managed Lua object lost its callbacks or changed the stack depth.");
var luaMenu = new LuaSmokeMenu();
ui.BindLuaObject("lua_menu", luaMenu).ExecuteLua("""
    lua_menu.selection = 4
    assert(lua_menu:next_item(2) == 6 and lua_menu.hidden == nil)
    local found, selection = lua_menu:read_selection()
    assert(found == true and selection == 6 and select('#', lua_menu:read_selection()) == 2)
    """);
if (luaMenu.Selection != 6 || luaState.StackDepth != stackDepth)
    throw new InvalidOperationException("The packaged Lua generator did not bind the annotated menu.");
int createdMenus = 0;
ui.BindLuaFactory("make_menu", () => new LuaSmokeMenu { Selection = ++createdMenus }).ExecuteLua("""
    local first, second = make_menu(), make_menu()
    assert(first.selection == 1 and second.selection == 2)
    assert(first:next_item(5) == 6 and second.selection == 2 and first.hidden == nil)
    """);
if (createdMenus != 2 || luaState.StackDepth != stackDepth)
    throw new InvalidOperationException("The packaged Lua factory did not create independent annotated objects.");
#endif
ui.RegisterStyleParser("smoke-parser", (value, parameters) =>
    parameters.TryGetValue(value, out var number) ? RmlParserValue.FromNumber(number, RmlUnit.Px) : null);
var customStyle = ui.RegisterStyleProperty("smoke-length", "small", "smoke-parser", "small=8,large=16");
if (!ui.TryParseProperty(customStyle, "large", out var customValue))
    throw new InvalidOperationException("The packaged RCSS parser failed.");
using (customValue)
    if (customValue.Value.NumericValue != new RmlNumericValue(16, RmlUnit.Px) ||
        customValue.GetDefinitionValue() != ("16px", true))
        throw new InvalidOperationException("The packaged RCSS parser did not return the expected value.");
if (!ui.TryParsePropertyDeclaration(RmlPropertyId.Width, "var(--panel-width)", out var typedDeclaration) ||
    typedDeclaration is not [{ Name: "width", Unit: RmlUnit.VarExpression }])
    throw new InvalidOperationException("The packaged typed declaration parser lost the deferred expression.");
if (!ui.TryParseStyleValue("length", "18px", out var standaloneLength) ||
    standaloneLength.NumericValue != new RmlNumericValue(18, RmlUnit.Px))
    throw new InvalidOperationException("The packaged standalone parser did not preserve the parsed length.");
using var context = ui.CreateContext("package-smoke", 128, 128);
context.Update();
using (var framedStream = new MemoryStream())
{
    var markup = "<rml><body><p id='segment'>framed</p></body></rml>"u8;
    framedStream.Write(markup);
    framedStream.WriteByte((byte)'!');
    framedStream.Position = 0;
    using var segment = context.LoadDocument(framedStream, "smoke/segment.rml", markup.Length);
    if (segment.Root.GetChildren() is not [{ ElementId: "segment" }] || framedStream.ReadByte() != '!')
        throw new InvalidOperationException("The packaged bounded loader or child snapshot lost the document boundary.");
}

var day = DayOfWeek.Monday;
using (var enumModel = context.CreateDataModel("smoke-enum").BindFunc("day", () => day, value => day = value))
{
    var dayVariable = enumModel.Variable("day");
    if (!dayVariable.TryGetValue(out var dayValue) || dayValue is not 1L ||
        !dayVariable.TrySetValue(5) || day != DayOfWeek.Friday)
        throw new InvalidOperationException("The packaged enum binding did not round-trip an exact native scalar.");
}

var quad = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, new(255, 255, 255));
var combined = RmlMesh.Combine(quad, quad);
if (combined.Vertices.Length != 8 || combined.Indices.Length != 12 || combined.Indices[6] != quad.Indices[0] + 4)
    throw new InvalidOperationException("The packaged mesh builder did not rebase the second quad.");

object?[] variantSlots = ["label"];
string?[] variantItems = ["listed"];
using (var changing = context.CreateDataModel("smoke-structured-variant").BindStructure("row", variantSlots, schema =>
    schema.MemberVariant("value", values => values[0], (values, value) => values[0] = value)
        .CollectionOfVariants("items", _ => variantItems)))
{
    var member = changing.Variable("row").Member("value");
    if (!member.TryGetValue(out var label) || label is not "label" ||
        !member.TrySetValue(ulong.MaxValue) || variantSlots[0] is not ulong.MaxValue ||
        !member.TrySetValue(null) || !member.TryGetValue(out var cleared) || cleared is not null)
        throw new InvalidOperationException("The packaged structured variant lost its exact numeric or empty value.");
    var listed = changing.Variable("row").Member("items").At(0);
    if (!listed.TryGetValue(out var item) || item is not "listed" || listed.TrySetValue(ulong.MaxValue) ||
        !listed.TrySetValue(null) || variantItems[0] is not null)
        throw new InvalidOperationException("The packaged variant collection did not respect its list's storage type.");

    object?[] rootItems = [ulong.MaxValue, null];
    changing.BindVariants("mixed", rootItems);
    var mixed = changing.Variable("mixed");
    if (mixed.GetArraySize() != 2 || !mixed.At(0).TryGetValue(out var wide) || wide is not ulong.MaxValue ||
        !mixed.At(1).TryGetValue(out var empty) || empty is not null ||
        !mixed.At(1).TrySetValue("ready") || rootItems[1] is not "ready")
        throw new InvalidOperationException("The packaged root variant list did not retain its scalar values and writable storage.");
}

int rootEventId = ui.RegisterEventType("smoke-root", interruptible: true, bubbles: true);
int receivedRootEvent = 0;
using (context.Subscribe(rootEventId, e => receivedRootEvent = e.Id))
{
    if (!context.DispatchEvent(rootEventId, new Dictionary<string, object?>()) || receivedRootEvent != rootEventId)
        throw new InvalidOperationException("The packaged context did not dispatch an event to its document-free root.");
}
var smokeManager = context.GetRenderManager();
if (smokeManager.GetViewport() != (128, 128))
    throw new InvalidOperationException("The packaged render manager did not report its native viewport.");
var smokeTexture = smokeManager.GetTexture(new("unused-smoke-texture.tga"));
if (!smokeTexture.SharesTextureWith(smokeManager.GetTexture(new("unused-smoke-texture.tga"))))
    throw new InvalidOperationException("The packaged render manager did not recognize the shared texture cache entry.");
bool sawTextureContext = false;
using (var contextTexture = smokeManager.MakeCallbackTextureWithContext(info =>
{
    sawTextureContext = info.ManagerIdentity == smokeManager.Identity && info.Viewport == (128, 128) &&
        ReferenceEquals(info.Renderer, renderer);
    return default;
}))
{
    if (contextTexture.GetDimensions() != (0, 0) || !sawTextureContext)
        throw new InvalidOperationException("The packaged texture callback did not receive its generating render manager.");
}
if (!ReferenceEquals(context.HitTest(new(5, 5)).ContextRoot, context.RootElement) ||
    context.HitTest(new(-1, -1)) != default)
    throw new InvalidOperationException("The packaged hit test did not distinguish the context root from no target.");
using (var submission = context.LoadDocumentFromMemory(
    "<rml><body><form id='form' style='width:32px'><input name='query' value='rocket'/></form></body></rml>").Show())
{
    context.Update();
    if (!submission["form"].TryGetParsedLocalStyleProperty(RmlPropertyId.Width, out var retainedWidth))
        throw new InvalidOperationException("The packaged bridge did not retain a native local style property.");
    using (retainedWidth)
    {
        if (retainedWidth.Value.NumericValue != new RmlNumericValue(32, RmlUnit.Px))
            throw new InvalidOperationException("The packaged bridge did not preserve the retained property's unit.");
    }

    var fields = submission["form"].GetFormSubmissionValues("action", "search");
    if (fields.Count != 2 || fields["action"] != "search" || fields["query"] != "rocket")
        throw new InvalidOperationException("The packaged form preview did not return native submission fields.");

    int eventId = ui.RegisterEventType("smoke-finished", interruptible: true, bubbles: true);
    int deliveredId = 0;
    using var subscription = submission["form"].Subscribe(eventId, e => deliveredId = e.Id);
    if (!submission["form"].DispatchEvent(eventId, new Dictionary<string, object?>()) || deliveredId != eventId)
        throw new InvalidOperationException("The packaged listener did not receive the registered event ID.");
}
using (var late = context.CreateDataModel("late", allowMissingVariables: true))
using (var lateDocument = context.LoadDocumentFromMemory(
    "<rml><body data-model='late'><p id='caption'>{{caption}}</p></body></rml>").Show())
{
    context.Update();
    if (lateDocument["caption"].TextContent.Length != 0)
        throw new InvalidOperationException("The packaged data model did not allow an initially missing variable.");
    late.Bind("caption", "Ready").DirtyVariable("caption");
    context.Update();
    if (lateDocument["caption"].TextContent != "Ready" ||
        context.GetDataModelNames() is not ["late"] ||
        !late.GetVariableKinds().TryGetValue("caption", out var captionKind) || captionKind != RmlDataVariableKind.Scalar)
        throw new InvalidOperationException("The packaged data model lost a late-bound variable or its registry entry.");
}
var dynamicItems = new List<RmlDataTreeNode> { new RmlDataTreeLeaf(() => 7) };
using (var dynamicModel = context.CreateDataModel("smoke-dynamic")
    .BindDynamicDataTree("rows", new RmlDataTreeArray(() => dynamicItems.Count, index => dynamicItems[index])))
{
    var rows = dynamicModel.Variable("rows");
    var first = rows.At(0);
    dynamicItems[0] = new RmlDataTreeLeaf(() => 11);
    if (rows.GetArraySize() != 1 || !first.TryGetValue(out var current) || current is not 11)
        throw new InvalidOperationException("The packaged dynamic data tree did not read an updated leaf through its original address.");
}
using (var map = context.CreateDataModel("smoke-map").BindMap("settings",
    new Dictionary<string, object?> { ["value"] = "first" }))
{
    var address = context.GetDataModelVariable("smoke-map", "settings").Member("value");
    map.ReplaceMap("settings", new Dictionary<string, object?> { ["value"] = "updated" });
    if (!address.TryGetValue(out var value) || value is not "updated")
        throw new InvalidOperationException("The packaged native map did not resolve replaced members through a live address.");

    map.BindMap("typed", new Dictionary<string, object?>
    {
        ["token"] = ulong.MaxValue,
        ["offset"] = new Vector2(1.25f, -2f)
    });
    var typedMap = map.Variable("typed");
    var mapToken = typedMap.Member("token");
    if (!mapToken.TryGetValue(out var originalToken) || originalToken is not ulong.MaxValue ||
        !mapToken.TrySetValue(9_007_199_254_740_993UL) ||
        !mapToken.TryGetValue(out var updatedToken) || updatedToken is not 9_007_199_254_740_993UL ||
        !typedMap.Member("offset").TryGetValue(out var mapOffset) || mapOffset is not Vector2 { X: 1.25f, Y: -2f })
        throw new InvalidOperationException("The packaged native map did not preserve exact scalar types.");

    map.BindMapRows("rows", [new Dictionary<string, object?> { ["label"] = "old row" }]);
    var row = map.Variable("rows").At(0).Member("label");
    map.ReplaceMapRows("rows", [new Dictionary<string, object?> { ["label"] = "new row" }]);
    if (!row.TryGetValue(out var label) || label is not "new row")
        throw new InvalidOperationException("The packaged native map array did not expose replaced rows at existing addresses.");
    context.Update();
    if (context.IsDataModelVariableDirty("smoke-map", "rows") ||
        !context.DirtyDataModelVariable("smoke-map", "rows") ||
        !context.IsDataModelVariableDirty("smoke-map", "rows"))
        throw new InvalidOperationException("The packaged named root did not update its native dirty state.");
    map.RegisterListMapDefinition("signals", ["speed"])
        .BindListMap("signal", "signals", new Dictionary<string, double[]> { ["speed"] = [1.25] });
    if (!map.Variable("signal").Member("speed").At(0).TryGetValue(out var sample) || sample is not 1.25d)
        throw new InvalidOperationException("The packaged list map did not bind a registered native definition from arrays.");

    map.BindDataTree("tree", new Dictionary<string, object?>
    {
        ["rows"] = new object?[] { new Dictionary<string, object?> { ["id"] = ulong.MaxValue } }
    });
    var treeId = map.Variable("tree").Member("rows").At(0).Member("id");
    if (!treeId.TryGetValue(out var previousId) || previousId is not ulong.MaxValue)
        throw new InvalidOperationException("The packaged data tree did not read an exact value through nested addresses.");
    map.ReplaceDataTree("tree", new Dictionary<string, object?>
    {
        ["rows"] = new object?[] { new Dictionary<string, object?> { ["id"] = null } }
    });
    if (!treeId.TryGetValue(out var nextId) || nextId is not null)
        throw new InvalidOperationException("The packaged data tree did not resolve an empty variant after replacement.");
}
using (var removedModel = context.CreateDataModel("smoke-native-removal").Bind("ready", true))
{
    if (!context.RemoveNativeDataModel("smoke-native-removal") || !removedModel.IsDisposed ||
        context.RemoveNativeDataModel("smoke-native-removal"))
        throw new InvalidOperationException("The packaged native model registry did not retire the existing model exactly once.");
}
#if SMOKE_LUA
using (var savedContext = ui.CreateContext("smoke-retired-context", 32, 32))
{
    ui.ExecuteLua("smoke_saved_context = assert(rmlui.contexts['smoke-retired-context'])");
    savedContext.Dispose();
    ui.ExecuteLua("assert(not pcall(function() return smoke_saved_context.dimensions.x end))");
}
using (var sharedModel = context.CreateDataModel("smoke-shared").Bind("caption", "initial"))
{
    ui.ExecuteLua("""
        smoke_context = rmlui.contexts['package-smoke']
        smoke_backing = { first = 1, title = 'original' }
        smoke_alias = assert(smoke_context:OpenDataModel('smoke-shared', { row = smoke_backing, ready = false }))
        smoke_row = smoke_alias.row
        assert(smoke_row.first == 1)
        smoke_row.first = nil
        smoke_row.second = 2
        assert(smoke_row.first == nil and smoke_row.second == 2)
        """);
    if (!context.GetWritableDataModelVariable("smoke-shared", "ready").TrySetValue(true) ||
        context.GetWritableDataModelVariable("smoke-shared", "row").TrySetValue("rejected") ||
        !context.GetWritableDataModelVariable("smoke-shared", "row").Member("second").TrySetValue(3.5d) ||
        !context.GetWritableDataModelVariable("smoke-shared", "caption").TrySetValue("updated") ||
        sharedModel.GetString("caption") != "updated")
        throw new InvalidOperationException("The packaged writer did not distinguish native Lua and managed variables.");
    ui.ExecuteLua("assert(smoke_alias.ready == true and smoke_alias.row.second == 3.5)");
    var title = context.GetWritableDataModelVariable("smoke-shared", "row").Member("title");
    if (title.TrySetValue("uncached") || !title.TryMaterializeLuaScalar() || !title.TrySetValue("updated"))
        throw new InvalidOperationException("The packaged Lua model could not materialize and write an existing scalar.");
    ui.ExecuteLua("assert(smoke_alias.row.title == 'updated' and smoke_backing.title == 'original')");
    sharedModel.Dispose();
    using var replacementModel = context.CreateDataModel("smoke-shared").Bind("ready", true);
    ui.ExecuteLua("""
        assert(not pcall(function() return smoke_row.second end))
        smoke_context:CloseDataModel('smoke-shared')
        """);
    if (!replacementModel.GetBoolean("ready"))
        throw new InvalidOperationException("The packaged Lua model removed an unrelated replacement.");
}
#endif
using (var callbackTexture = context.GetRenderManager().MakeCallbackTexture(backend =>
{
    if (!ReferenceEquals(renderer, backend))
        throw new InvalidOperationException("The packaged callback texture selected a different renderer.");
    return new(renderer.GenerateTexture([255, 0, 0, 255], 1, 1), 1, 1);
}))
{
    var before = renderer.GeneratedTextures;
    if (callbackTexture.GetDimensions() != (1, 1) || callbackTexture.GetDimensions() != (1, 1) ||
        renderer.GeneratedTextures != before + 1)
        throw new InvalidOperationException("The packaged callback texture did not generate once.");
}
if (renderer.ReleasedTextures != 1)
    throw new InvalidOperationException("The packaged callback texture did not release its renderer handle.");
var xmlHandler = new RmlXmlNodeHandler();
ui.RegisterXmlNodeHandler("smoke-node", xmlHandler);
if (!ui.TryGetXmlNodeHandler("SMOKE-NODE", out var registeredHandler) || !ReferenceEquals(registeredHandler, xmlHandler))
    throw new InvalidOperationException("The packaged XML handler lookup did not return the registered callbacks.");
var replacementHandler = new RmlXmlNodeHandler();
ui.ReplaceXmlNodeHandler("smoke-node", replacementHandler);
if (!ui.TryGetXmlNodeHandler("smoke-node", out registeredHandler) || !ReferenceEquals(registeredHandler, replacementHandler))
    throw new InvalidOperationException("The packaged XML handler retained its previous callbacks after replacement.");
ui.RegisterXmlNodeHandler("smoke-control", new() { SelectElementTag = _ => "input" });
using (var selectedInput = context.LoadDocumentFromMemory(
    "<rml><body><smoke-control id='control' type='text' value='ready'/></body></rml>"))
{
    var control = selectedInput["control"];
    if (control.TagName != "input" || control.Value != "ready")
        throw new InvalidOperationException("The packaged XML handler did not instantiate the selected native widget.");
}
string? capturedCData = null;
ui.RegisterXmlNodeHandler("smoke-raw", new(OnData: data =>
{
    if (data.Kind != RmlXmlDataKind.CData) return RmlXmlNodeDataAction.Forward;
    capturedCData = data.Text;
    return RmlXmlNodeDataAction.Suppress;
}));
using (var doc = context.LoadDocumentFromMemory("<rml><body/></rml>"))
using (var markup = RmlMemoryStream.FromReadOnly("<smoke-raw><b>launch</b></smoke-raw>"u8, "smoke/raw.rml"))
{
    if (!doc.Root.InstanceElementStreamWithCData(markup, ["smoke-raw"]) || capturedCData != "<b>launch</b>")
        throw new InvalidOperationException("The packaged stream did not apply its local CDATA rule.");
}
var localSpecification = ui.CreatePropertySpecification("smoke-options")
    .RegisterProperty(3, "thickness", "2px", "length")
    .RegisterProperty(12, "radius", "6px", "length");
if (!localSpecification.View.TryParseValue(3, "9px", out var directLocal, out _) ||
    directLocal.NumericValue != new RmlNumericValue(9, RmlUnit.Px))
    throw new InvalidOperationException("The packaged local property definition did not parse a direct value.");
using (var declarations = localSpecification.View.CreatePropertyDictionary())
using (var overrides = localSpecification.View.CreatePropertyDictionary())
{
    if (!overrides.TryParseDeclaration(3, "9px"))
        throw new InvalidOperationException("The packaged local property dictionary did not parse a local ID.");
    var values = declarations.SetPropertyDefaults().Merge(overrides, 1).Snapshot().Properties;
    if (values[3].NumericValue != new RmlNumericValue(9, RmlUnit.Px) ||
        values[12].NumericValue != new RmlNumericValue(6, RmlUnit.Px))
        throw new InvalidOperationException("The packaged local property dictionary did not preserve its value and default.");
    overrides.SetSource(new("smoke.rcss", 12, "smoke"));
    if (!declarations.CopyFrom(overrides, "thickness") || declarations.Get("thickness")?.Source?.LineNumber != 12 ||
        !declarations.Remove("thickness") || declarations.Get("thickness") is not null)
        throw new InvalidOperationException("The packaged local property dictionary did not preserve named entries.");
}
using (var declarations = ui.CreatePropertyDictionary())
using (var defaults = ui.CreatePropertyDictionary())
{
    if (!declarations.TryParseDeclaration("width", "24px") || !defaults.TryParseDeclaration("width", "12px") ||
        !declarations.TryParseDeclaration("--gap", "4px") || !declarations.TryParseDeclaration("margin", "var(--gap)"))
        throw new InvalidOperationException("The packaged property dictionary did not parse declarations.");
    declarations.SetSource(new("test.rcss", 5, ".menu"));
    defaults.Import(declarations, 10);
    if (defaults.Get("width")?.NumericValue != new RmlNumericValue(24, RmlUnit.Px) || defaults.Get("margin")?.Source?.LineNumber != 5)
        throw new InvalidOperationException("The packaged property dictionary did not retain specificity and source information.");
}
var elementBehavior = new SmokeElement();
ui.RegisterElementInstancer("smoke-element", args =>
{
    if (!Equals(args.Attributes["label"], "probe")) throw new InvalidOperationException("Custom element attributes failed.");
    return elementBehavior;
});
using (var customDocument = context.LoadDocumentFromMemory("<rml><body><smoke-element id='probe' label='probe'/></body></rml>"))
{
    customDocument.ProcessHeader(new("package-smoke.rml", "Packaged header")).Show();
    if (customDocument.Title != "Packaged header" || customDocument.SourceUrl != "package-smoke.rml")
        throw new InvalidOperationException("The packaged document did not process its header.");
    var probe = customDocument["probe"];
    using (var importingDocument = context.LoadDocumentFromMemory("<rml><body/></rml>"))
    {
        var sourceText = customDocument.CreateTextNode("Package <&> 🦊");
        var importedText = importingDocument.ImportElement(sourceText);
        if (importedText.GetTextNodeText() != "Package <&> 🦊")
            throw new InvalidOperationException("The packaged DOM importer did not preserve the source text.");
        importedText.ReleaseDetached();
        sourceText.ReleaseDetached();
    }
    using var transition = ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
        [new(RmlPropertyId.Opacity, 1, -0.5f, new RmlTween())]);
    probe.SetStyle(transition);
    if (probe.GetLocalStyleProperty("transition")?.Value is not RmlComputedTransitionList { Entries.Count: 1 })
        throw new InvalidOperationException("The packaged transition property did not apply through the normal style path.");
    using var animation = ui.CreateAnimationProperty([new("ProbePulse", 1, -0.5f, new RmlTween(), -1, true, true)]);
    probe.SetStyle(animation);
    if (probe.GetLocalStyleProperty("animation")?.Value is not IReadOnlyList<RmlComputedAnimation> { Count: 1 } animationEntries ||
        animationEntries[0] is not { Name: "ProbePulse", DelaySeconds: -0.5f, Iterations: -1, Alternate: true, Paused: true })
        throw new InvalidOperationException("The packaged animation property did not apply through the normal style path.");
    if (context.RootElement.Query("#probe")?.ElementId != "probe")
        throw new InvalidOperationException("The packaged context root did not find a document descendant.");
    if (customDocument.Root.GetChildSnapshot(0) is not { ElementId: "probe", IsDomChild: true })
        throw new InvalidOperationException("The packaged child snapshot did not identify a DOM child.");
    var eventId = ui.RegisterEventType("smoke-resolve-elements", true, true);
    probe.SetClass("selected").SetPseudoClass("checked");
    var inspectedEndpoint = false;
    using var endpointReader = context.InterceptWithEndpoints("smoke-resolve-elements", (_, elements) =>
    {
        inspectedEndpoint = elements.CurrentTarget.IsContextRoot && elements.Target.HasClass("selected") &&
            elements.Target.HasPseudoClass("checked") &&
            elements.Target.TryGetAttribute("label", out var label) && label is "probe" &&
            elements.Target.TryGetParent(out var documentRoot) && documentRoot.TagName == "body" &&
            documentRoot.TryGetParent(out var contextRoot) && contextRoot.IsSameElement(elements.CurrentTarget);
        return RmlEventPropagation.Continue;
    }, capture: true);
    RmlEventElements endpoints = default;
    var interruptible = true;
    var payload = false;
    var number = 0d;
    using var rootListener = context.SubscribeWithElements("smoke-resolve-elements", (e, elements) =>
    {
        interruptible = e.IsInterruptible;
        payload = e.GetParameter("payload");
        number = e.GetNumericParameter("number");
        endpoints = elements;
    }, capture: true);
    if (!probe.DispatchEvent("smoke-resolve-elements", new Dictionary<string, object?>(), interruptible: false, bubbles: false) ||
        !inspectedEndpoint || interruptible || endpoints.Target.Element?.ElementId != "probe" ||
        !ReferenceEquals(endpoints.CurrentTarget.ContextRoot, context.RootElement))
        throw new InvalidOperationException("The packaged event listener did not preserve dispatch options and endpoints.");
    if (!probe.DispatchEvent(eventId, new Dictionary<string, object?> { ["payload"] = "TrUe", ["number"] = 42 }) ||
        !interruptible || !payload || !(Math.Abs(number - 42d) < 1e-10))
        throw new InvalidOperationException("The packaged event listener did not preserve ID dispatch or parameter conversion.");
    if (!ReferenceEquals(probe.GetScriptObject(), elementBehavior))
        throw new InvalidOperationException("The packaged custom element lost its script association.");
    var textNode = customDocument.CreateTextNode("Before");
    if (textNode.SetTextNodeText("After 🚀").GetTextNodeText() != "After 🚀")
        throw new InvalidOperationException("The packaged native text-node accessors did not preserve the raw text.");
    textNode.ReleaseDetached();
    var shear = RmlMatrix.Compose(Vector3.Zero, Vector3.One, new(2, 0, 3), Vector4.UnitW, Quaternion.Identity);
    if (Vector4.Transform(Vector4.UnitZ, shear) != new Vector4(0, 6, 1, 0))
        throw new InvalidOperationException("The packaged matrix helper did not match the pinned shear composition.");
    using var transform = new RmlTransformBuilder()
        .Add(RmlTransformPrimitiveKind.TranslateX, new RmlNumericValue(2, RmlUnit.Px)).Build(ui);
    probe.SetStyle(transform);
    context.Update().Render();
    if (probe.TryGetFontMetrics(out var probeMetrics) != (probe.FontFaceHandle != 0) ||
        probe.FontFaceHandle == 0 && probeMetrics != default)
        throw new InvalidOperationException("The packaged font metrics lookup did not match the element's face.");
    if (probe.GetComputedStyle().Transform is not [{ Kind: RmlTransformPrimitiveKind.TranslateX }])
        throw new InvalidOperationException("The packaged typed transform did not reach computed style.");
    if (renderer.Draws == 0) throw new InvalidOperationException("The packaged custom element did not render geometry.");
    if (!probe.TryGetIntrinsicDimensions(out var dimensions, out var ratio) ||
        dimensions != new Vector2(32, 16) || ratio != 2 || elementBehavior.Updates == 0)
        throw new InvalidOperationException("The packaged custom element instancer failed.");
}
context.Update();
if (elementBehavior.Releases != 1) throw new InvalidOperationException("The packaged custom element did not release.");
var decorator = new SmokeDecorator();
ui.RegisterDecoratorInstancerWithResources("smoke-decorator", [new("tint", "red", "color")], resources =>
{
    if (!Equals(resources.Properties["tint"].Value, new RmlColor(0, 0, 255)))
        throw new InvalidOperationException("The packaged decorator did not receive parsed properties.");
    if (resources.GetSpriteMetadata("badge") is not { ImageSource: "smoke-atlas.tga" })
        throw new InvalidOperationException("The packaged decorator did not read an unloaded sprite declaration.");
    return decorator;
});
using (var decorated = context.LoadDocumentFromMemory("""
    <rml><head><style>
        @spritesheet smoke { src: smoke-atlas.tga; badge: 0px 0px 8px 8px; }
        body { display: block; width: 32px; height: 16px; decorator: smoke-decorator(blue); }
    </style></head><body/></rml>
    """).Show())
{
    var draws = renderer.Draws;
    context.Update().Render();
    if (renderer.Draws <= draws || decorator.Generates == 0)
        throw new InvalidOperationException("The packaged decorator did not render retained geometry.");
}
context.Update();
if (decorator.Releases != 1) throw new InvalidOperationException("The packaged decorator did not release.");
var filter = new SmokeFilter();
ui.RegisterFilterInstancer("smoke-filter", [new("amount", "1", "number")], properties =>
{
    if (!(MathF.Abs(properties["amount"].NumericValue.Number - 0.5f) < 1e-6f))
        throw new InvalidOperationException("The packaged filter did not receive parsed properties.");
    return filter;
});
using (var filtered = context.LoadDocumentFromMemory("<rml><head><style>body{display:block;width:32px;height:16px;background-color:red;filter:smoke-filter(0.5);}</style></head><body/></rml>").Show())
{
    context.Update().Render();
    if (filter.Compiles == 0 || renderer.FilterComposites == 0)
        throw new InvalidOperationException("The packaged filter was not compiled and applied.");
}
context.Update();
if (filter.Releases != 1 || renderer.ReleasedFilters != 1)
    throw new InvalidOperationException("The packaged filter did not release.");
var fontEffect = new SmokeFontEffect();
ui.RegisterFontEffectInstancer("smoke-font-effect", [new("tint", "red", "color")], properties =>
{
    if (!Equals(properties["tint"].Value, new RmlColor(0, 0, 255)))
        throw new InvalidOperationException("The packaged font effect did not receive parsed properties.");
    return fontEffect;
});
if (!ui.TryParseProperty(RmlPropertyId.FontEffect, "smoke-font-effect(blue)", out var fontEffectProperty))
    throw new InvalidOperationException("The packaged native font effect did not parse.");
using (fontEffectProperty)
{
    if (fontEffectProperty.Value.Unit != RmlUnit.FontEffect)
        throw new InvalidOperationException("The packaged font effect did not preserve its native unit.");
    var replacementFontEffect = new SmokeFontEffect();
    ui.ReplaceFontEffectInstancer("smoke-font-effect", _ => replacementFontEffect);
    if (!ui.TryParseProperty(RmlPropertyId.FontEffect, "smoke-font-effect(blue)", out var replacementFontEffectProperty))
        throw new InvalidOperationException("The packaged native font effect did not parse after replacement.");
    using (replacementFontEffectProperty)
        if (replacementFontEffectProperty.Value.Unit != RmlUnit.FontEffect)
            throw new InvalidOperationException("The packaged replacement font effect did not preserve its native unit.");
    if (fontEffect.Releases != 0 || replacementFontEffect.Releases != 1)
        throw new InvalidOperationException("The packaged font effect generations did not retire independently.");
}
if (fontEffect.Releases != 1) throw new InvalidOperationException("The packaged font effect did not release.");
using (var view = context.LoadViewFromMemory("""
    <rml><body data-model="menu"><button id="ready"/><div style="display:none">
      <p id="status">{{status}}</p><p id="score">{{players[0].score}}</p>
      <p id="command_count">{{command_count}}</p><button id="increment" data-event-click="increment()"/>
    </div></body></rml>
    """, new Menu()).Show(RmlModalFlag.None, RmlFocusFlag.None))
{
    context.Update();
    if (view.Document["status"].TextContent != "Waiting") throw new InvalidOperationException("The generated property lost its initializer.");
    view.ViewModel.Players[0].Score = 42;
    view.Document["ready"].Click();
    context.Update();
    if (view.Document["score"].TextContent != "42") throw new InvalidOperationException("The generated row binding did not refresh.");
    if (view.Document["status"].TextContent != "Ready") throw new InvalidOperationException("The generated setter did not refresh the view.");
    if (view.Document["command_count"].TextContent != "0") throw new InvalidOperationException("The attributed command counter lost its initial value.");
    view.Document["increment"].Click();
    context.Update();
    if (view.Document["command_count"].TextContent != "1") throw new InvalidOperationException("The packaged attributed command did not refresh the view.");
    var button = view.Document["ready"].SetAttribute("count", 42).SetStyle("display", "block").SetStyle("width", "24px");
    context.Update();
    if (button.GetAttribute("count", 0) != 42 || button.GetStyleProperty("width")?.NumericValue != new RmlNumericValue(24, RmlUnit.Px))
        throw new InvalidOperationException("The package did not preserve typed element properties.");
    if (!ui.TryParseProperty(RmlPropertyId.Width, "32px", out var width))
        throw new InvalidOperationException("The package did not include the native property parser.");
    using (width) button.SetStyle(width);
    if (button.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue != new RmlNumericValue(32, RmlUnit.Px))
        throw new InvalidOperationException("The package did not apply a pre-parsed style.");
    if (button.GetStyle().GetSpecifiedProperty(RmlPropertyId.Width)?.NumericValue != new RmlNumericValue(32, RmlUnit.Px))
        throw new InvalidOperationException("The packaged style view did not report the assigned declaration.");
    var projected = button.PrepareEvent("click").WithMousePosition(new(2, 3)).WithoutCurrentElement().Build();
    if (projected.Phase != RmlEventPhase.None || projected.UnprojectedMousePosition != new Vector2(2, 3))
        throw new InvalidOperationException("The packaged event projection lost the original screen coordinates.");
    using var sheet = ui.LoadStyleSheetFromMemory("#ready { height: 18px; }"u8, "menu.rcss");
    using var originalSheet = sheet.ReloadFromMemory("#ready { height: 19px; }"u8, "menu-reload.rcss");
    view.Document.SetStyleSheetContainer(sheet);
    context.Update();
    var activeSheet = view.Document.GetStyleSheet();
    if (activeSheet is null || activeSheet.GetElementProperties(button).Single(p => p.Name == "height").NumericValue != new RmlNumericValue(19, RmlUnit.Px))
        throw new InvalidOperationException("The package did not reload and match a stylesheet.");
    using var matched = activeSheet.CopyElementDeclarations(button);
    using var media = ui.LoadStyleSheetFromMemory("@media (min-width: 1px) { #ready { height: 20px; } }"u8, "media.rcss");
    if (media.GetMediaQueries() is not { IsCompiled: false, Queries: [{ IsActive: null }] })
        throw new InvalidOperationException("The packaged media snapshot did not preserve its uncompiled state.");
    var mediaBlock = media.GetMediaBlocks().Blocks.Single(block => block.Features.ContainsKey("min-width"));
    using var mediaRules = media.OpenMediaBlockStyleSheet(mediaBlock.Index);
    if (mediaRules.GetElementProperties(button).Single(property => property.Name == "height").NumericValue != new RmlNumericValue(20, RmlUnit.Px))
        throw new InvalidOperationException("The packaged bridge did not match declarations in an individual uncompiled media block.");
    media.UpdateCompiledStyleSheet(context);
    if (media.GetMediaQueries() is not { IsCompiled: true, Queries: [{ IsActive: true } query] } ||
        query.Features["min-width"].NumericValue != new RmlNumericValue(1, RmlUnit.Px))
        throw new InvalidOperationException("The packaged media snapshot did not preserve the matched feature.");
    view.Document.ClearStyleSheetContainer();
    context.Update();
    if (view.Document.GetStyleSheet() is not null || view.Document.GetStyleSheetContainer() is not null)
        throw new InvalidOperationException("The packaged bridge did not clear the native stylesheet container.");
    button.SetStyles(matched);
    if (button.GetLocalStyleProperty(RmlPropertyId.Height)?.NumericValue != new RmlNumericValue(19, RmlUnit.Px))
        throw new InvalidOperationException("The packaged bridge did not retain the copied stylesheet declarations.");
    if (!ui.IsStructuralDataView("for") || ui.GetFilterSpecification("brightness")?.GetPropertyId("value") is null)
        throw new InvalidOperationException("The package could not inspect the factory registry.");
    var ease = new RmlTween(static t => t * t);
    if (MathF.Abs(ease.Evaluate(.5f) - .25f) is not < 1e-6f || ease.Reverse().ToString() != "callback-out")
        throw new InvalidOperationException("The package did not preserve custom easing callbacks.");
    if (button.GetComputedStyle().Width != new RmlComputedLength(RmlComputedLengthUnit.Pixels, 32))
        throw new InvalidOperationException("The packaged computed style did not report native width.");
    if (button.GetBox().Content.X != 32 || !button.Animate("opacity", "0.5", TimeSpan.FromSeconds(1), ease))
        throw new InvalidOperationException("The package did not expose native layout and animation.");
}
using (var tweenDocument = context.LoadDocumentFromMemory("""
    <rml><head><style>@keyframes SmokeEase { from { opacity: 0; } to { opacity: 1; } }</style></head>
    <body><div id="probe"/></body></rml>
    """).Show())
{
    var probe = tweenDocument["probe"];
    var calls = 0;
    var tween = new RmlTween(progress =>
    {
        ++calls;
        return progress * progress;
    });
    using (var declaration = ui.CreateAnimationProperty([new("SmokeEase", 1, 0, tween)]))
        probe.SetStyle(declaration);
    context.Update();
    for (var i = 0; i < 10; ++i)
    {
        clock.Time += .05;
        context.Update();
    }

    if (calls == 0 || MathF.Abs(probe.GetComputedStyle().Opacity - .25f) is not <= .002f)
        throw new InvalidOperationException("The packaged authored easing callback did not run during native playback.");
}
using (var constants = context.CreateDataModel("constants").BindIntConstant("limit", int.MinValue))
{
    if (!constants.Variable("limit").TryGetValue(out var limit) || limit is not int.MinValue ||
        context.GetDataModelVariableKinds("constants")?["limit"] != RmlDataVariableKind.Scalar)
        throw new InvalidOperationException("The packaged integer constant did not retain its native type.");

    ulong identifier = ulong.MaxValue;
    constants.BindFunc("identifier", () => identifier, value => identifier = value);
    var variable = constants.Variable("identifier");
    if (!variable.TryGetValue(out var original) || original is not ulong.MaxValue ||
        variable.TrySetValue(-1L) || !variable.TrySetValue("9007199254740995") || identifier != 9_007_199_254_740_995UL)
        throw new InvalidOperationException("The packaged function binding did not preserve the unsigned identifier.");

    object? computed = "ready";
    constants.BindVariantFunc("computed", () => computed, value => computed = value);
    var variant = constants.Variable("computed");
    if (!variant.TryGetValue(out var initialVariant) || initialVariant is not "ready" ||
        !variant.TrySetValue(ulong.MaxValue) || !variant.TryGetValue(out var integerVariant) || integerVariant is not ulong.MaxValue ||
        !variant.TrySetValue(null) || !variant.TryGetValue(out var emptyVariant) || emptyVariant is not null)
        throw new InvalidOperationException("The packaged computed variant binding did not preserve changing value types.");
}
using (var tree = context.CreateDataModel("workspace").BindStructure("workspace", new Menu(), schema => schema
    .Collection("players", value => value.Players, row => row
        .Member("score", value => value.Score, (value, score) => value.Score = score))))
using (var treeDocument = context.LoadDocumentFromMemory("""
    <rml><body data-model="workspace"><p id="score">{{workspace.players[0].score}}</p>
      <div data-alias-player="workspace.players[0]"><button id="edit" data-event-click="player.score = 27"/></div>
    </body></rml>
    """).Show())
{
    context.Update();
    treeDocument["edit"].Click();
    context.Update();
    if (treeDocument["score"].TextContent != "27")
        throw new InvalidOperationException("The packaged native tree binding did not round-trip an RML edit.");
    var score = tree.Variable("workspace").Member("players").At(0).Member("score");
    if (!score.TrySetValue(28) || !score.TryGetValue(out var value) || value is not 28d)
        throw new InvalidOperationException("The packaged model did not resolve and update a native variable address.");
    context.Update();
    if (treeDocument["score"].TextContent != "28")
        throw new InvalidOperationException("The packaged native variable write did not refresh the view.");
    double scale = 1;
    tree.RegisterScalar<double, double>(static value => value, DecodeScale)
        .BindScalar("scale", () => scale, value => scale = value);
    if (!tree.Variable("scale").TrySetValue("2.5") || Math.Abs(scale - 2.5) > 1e-10)
        throw new InvalidOperationException("The packaged scalar definition did not convert its native numeric value.");
    tree.BindScalars<double>("scales", [scale]);
    if (!tree.Variable("scales").At(0).TryGetValue(out var firstScale) || firstScale is not 2.5d)
        throw new InvalidOperationException("The packaged collection did not reuse the registered scalar codec.");
    var measurement = (Width: 10d, Height: 20d);
    tree.BindValueStructure("measurement", () => measurement, schema => schema.Member("width", value => value.Width));
    if (!tree.Variable("measurement").Member("width").TryGetValue(out var measuredWidth) || measuredWidth is not 10d)
        throw new InvalidOperationException("The packaged value structure did not read its typed member.");
    (double Width, double Height)[] measurements = [(10d, 20d)];
    tree.BindValueStructures("measurements", measurements, schema => schema
        .Member("width", value => value.Width, (value, width) => (width, value.Height)));
    var width = tree.Variable("measurements").At(0).Member("width");
    if (!width.TrySetValue(12d) || measurements[0] != (12d, 20d))
        throw new InvalidOperationException("The packaged value structure collection did not replace its row.");
    var listedWidth = context.GetDataModelVariable("workspace", "measurements").At(0).Member("width");
    if (!listedWidth.TryGetValue(out var currentWidth) || currentWidth is not 12d)
        throw new InvalidOperationException("The packaged context did not read its named model address.");

    var nestedMeasurements = new List<(double Width, double Height)> { (30d, 40d) };
    var board = (Group: (Rows: nestedMeasurements, Name: "survey"), Caption: "measurements");
    tree.BindValueStructure("board", () => board, schema => schema
        .ValueStructure("group", static value => value.Group, group => group
            .CollectionOfValueStructures("rows", static value => value.Rows, row => row
                .Member("width", static value => value.Width, static (value, next) => (next, value.Height)))));
    var nestedWidth = tree.Variable("board").Member("group").Member("rows").At(0).Member("width");
    if (!nestedWidth.TryGetValue(out var originalNestedWidth) || originalNestedWidth is not 30d ||
        !nestedWidth.TrySetValue(32d) || nestedMeasurements[0] != (32d, 40d) ||
        !nestedWidth.TryGetValue(out var currentNestedWidth) || currentNestedWidth is not 32d)
        throw new InvalidOperationException("The packaged nested value collection did not update its row through the getter-only parent.");

    using var headerInput = new MemoryStream("<head><title>Package header</title></head>"u8.ToArray());
    if (ui.ParseDocumentHeader(headerInput)?.Title != "Package header" || !headerInput.CanRead)
        throw new InvalidOperationException("The packaged parser did not read the standalone RML header.");

    static bool DecodeScale(double value, out double result)
    {
        result = value;
        return double.IsFinite(result);
    }
}
using (var manualView = context.LoadViewFromMemory("""
    <rml><body data-model="manual"><p id="count">{{rows[0].count}}</p></body></rml>
    """, new ManualModel()).Show())
{
    context.Update();
    if (manualView.Document["count"].TextContent != "17")
        throw new InvalidOperationException("The packaged manual row metadata was trimmed or did not bind.");
}
using (var nestedView = context.LoadViewFromMemory("""
    <rml><body data-model="nested"><p id="nested-score">{{party.players[0].score}}</p>
    <div data-alias-player="party.players[0]"><button id="nested-edit" data-event-click="player.score = 24"/></div></body></rml>
    """, new NestedModel()).Show())
{
    context.Update();
    if (nestedView.Document["nested-score"].TextContent != "7")
        throw new InvalidOperationException("The generated nested schema was trimmed or did not bind.");
    nestedView.Document["nested-edit"].Click();
    context.Update();
    if (nestedView.ViewModel.Party.Players[0].Score != 24 || nestedView.Document["nested-score"].TextContent != "24")
        throw new InvalidOperationException("The packaged nested binding did not round-trip an RML edit.");
    nestedView.ViewModel.Party = new();
    context.Update();
    if (nestedView.Document["nested-score"].TextContent != "7")
        throw new InvalidOperationException("The packaged nested schema lost root replacement notifications.");
}
var smokeQuantity = new SmokeQuantity(8);
using (var scalarModel = context.CreateDataModel("registered_scalar")
    .RegisterScalar<SmokeQuantity, int>(static quantity => quantity.Value, SmokeQuantity.TryDecode)
    .BindScalar("quantity", () => smokeQuantity, value => smokeQuantity = value))
using (var scalarDocument = context.LoadDocumentFromMemory("""
    <rml><body data-model="registered_scalar"><p id="quantity">{{quantity}}</p>
      <button id="scalar-edit" data-event-click="quantity = '25'"/>
      <button id="scalar-reject" data-event-click="quantity = '2147483648'"/>
    </body></rml>
    """).Show())
{
    context.Update();
    if (scalarDocument["quantity"].TextContent != "8") throw new InvalidOperationException("The packaged scalar did not bind.");
    scalarDocument["scalar-edit"].Click();
    context.Update();
    if (smokeQuantity.Value != 25 || scalarDocument["quantity"].TextContent != "25")
        throw new InvalidOperationException("The packaged scalar lost native conversion.");
    scalarDocument["scalar-reject"].Click();
    context.Update();
    if (smokeQuantity.Value != 25) throw new InvalidOperationException("The packaged scalar accepted an overflowing integer.");
}

ui.RegisterDataViewInstancer("highlight", _ => new SmokeHighlight())
    .RegisterDataControllerInstancer("toggle", _ => new SmokeToggle());
using (var bindings = context.CreateDataModel("custom_bindings").Bind("active", false))
using (var bindingDocument = context.LoadDocumentFromMemory("""
    <rml><body data-model="custom_bindings">
      <button id="switch" data-toggle-click="active" data-highlight="active"/>
    </body></rml>
    """).Show())
{
    context.Update();
    var button = bindingDocument["switch"];
    if (button.HasClass("active")) throw new InvalidOperationException("The view started with the wrong state.");
    button.Click();
    context.Update();
    if (!button.HasClass("active")) throw new InvalidOperationException("The packaged controller did not update its view.");
}

using (var transformModel = context.CreateDataModel("direct_transform")
    .RegisterTransform("double_integer", values => (int)values[0]! * 2))
{
    if (!transformModel.TryInvokeTransform("double_integer", [21], out var transformed) || transformed is not 42)
        throw new InvalidOperationException("The packaged standalone transform did not preserve the native integer value.");
}

var sharedRegistry = ui.CreateDataModelRegistry();
using (var registrarContext = ui.CreateContext("smoke-registry-owner", 32, 32))
using (var registrar = registrarContext.CreateDataModelWithRegistry("registered", sharedRegistry))
    registrar.RegisterTransform("shared_increment", values => (int)values[0]! + 1);
using (var peer = context.CreateDataModelWithRegistry("smoke-registry-peer", sharedRegistry))
{
    if (!peer.TryInvokeTransform("shared_increment", [41], out var transformed) || transformed is not 42)
        throw new InvalidOperationException("The packaged shared registry lost its native transform when the registrar closed.");
}

var attributedRegistry = ui.CreateDataModelRegistry()
    .RegisterTransform("flight_label", static values => $"[{values[0]}]");
SmokeFlightPlan[] plans = [new(80, "Scout"), new(90, "Delta")];
using (var flightContext = ui.CreateContext("smoke-flight-rows", 64, 64))
using (var flightModel = flightContext.CreateDataModelWithRegistry(new SmokeFlightModel { Plans = plans }, attributedRegistry))
using (var flight = flightContext.LoadDocumentFromMemory("""
    <rml><body data-model="smoke_flight">
      <p id="plan">{{plans[0].altitude}}/{{plans[0].call_sign | flight_label}}</p>
      <div data-alias-selected="plans[0]"><button id="edit" data-event-click="selected.altitude = 120"/></div>
    </body></rml>
    """).Show())
{
    flightContext.Update();
    if (flight["plan"].TextContent != "80/[Scout]")
        throw new InvalidOperationException("The packaged attributed value rows did not bind with the shared registry.");
    flight["edit"].Click();
    flightContext.Update();
    if (plans[0] != new SmokeFlightPlan(120, "Scout") || plans[1] != new SmokeFlightPlan(90, "Delta") ||
        flight["plan"].TextContent != "120/[Scout]")
        throw new InvalidOperationException("The packaged value row binding did not copy the edited item back intact.");
}

PrivateNestedModelSmoke.Verify(context);
using (var genericView = context.LoadViewFromMemory("""
    <rml><body data-model="closed_generic"><p id="generic-value">{{current.value}}</p>
      <div data-alias-selected="current"><button id="generic-edit" data-event-click="selected.value = 23"/></div>
    </body></rml>
    """, new GenericSmokeModel<int> { Current = new() { Value = 9 } }).Show())
{
    context.Update();
    if (genericView.Document["generic-value"].TextContent != "9")
        throw new InvalidOperationException("The packaged closed generic schema did not bind.");
    genericView.Document["generic-edit"].Click();
    context.Update();
    if (genericView.ViewModel.Current.Value != 23 || genericView.Document["generic-value"].TextContent != "23")
        throw new InvalidOperationException("The packaged generic binding did not round-trip an RML edit.");
    genericView.ViewModel.Current = new() { Value = 12 };
    context.Update();
    if (genericView.Document["generic-value"].TextContent != "12")
        throw new InvalidOperationException("The packaged generic binding lost change notifications.");
}
context.RegisterDataStructure<NestedPlayer>(schema => schema.Member("score", player => player.Score, (player, score) => player.Score = score));
context.RegisterDataStructure<NestedParty>(schema => schema.CollectionOfStructures("players", party => party.Players));
using (var registered = context.CreateDataModel("registered").BindStructure("party", new NestedParty()))
using (var registeredDocument = context.LoadDocumentFromMemory("""
    <rml><body data-model="registered"><p id="registered-score">{{party.players[0].score}}</p></body></rml>
    """).Show())
{
    context.Update();
    if (registeredDocument["registered-score"].TextContent != "7")
        throw new InvalidOperationException("The packaged context-wide schema registry did not bind.");
    if (!context.UnregisterDataStructure<NestedPlayer>()) throw new InvalidOperationException("The packaged schema was not registered.");
    context.Update();
    if (registeredDocument["registered-score"].TextContent != "7")
        throw new InvalidOperationException("Removing a schema invalidated an existing native definition.");
}
#if SMOKE_EXTENSIONS
File.WriteAllText("smoke-animation.json", """
    {"v":"5.7.4","fr":24,"ip":0,"op":24,"w":4,"h":4,
     "assets":[{"id":"image","w":4,"h":4,"u":"","p":"smoke-raster.png","e":0}],
     "layers":[{"ty":2,"ind":1,"refId":"image","sr":1,"ip":0,"op":24,"st":0,
     "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[0,0,0]},
     "a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
    """);
const string extensions = """
    <svg id="smoke-svg" xmlns="http://www.w3.org/2000/svg" width="16" height="16"><rect width="16" height="16" fill="#ff0000" /></svg><button id="button" onclick="document.title = 'after'"></button>
    <lottie id="smoke-lottie" src="smoke-animation.json" style="display:block;width:16px;height:16px"></lottie>
    """;
#else
const string extensions = "";
#endif
using var document = context.LoadDocumentFromMemory(
    "<rml><head><title>before</title></head><body><div style='display:block;width:32px;height:32px;background-color:#ff0000'></div>" + extensions + "</body></rml>",
    Path.Combine(Directory.GetCurrentDirectory(), "smoke.rml").Replace('\\', '/')).Show();
var previousDraws = renderer.Draws;
context.Update().Render();
if (renderer.Draws <= previousDraws) throw new InvalidOperationException("The package produced no draw calls for the final document.");
#if SMOKE_EXTENSIONS
var smokeSvg = document["smoke-svg"];
if (!smokeSvg.TryEnsureSvgSourceLoaded() || !document["smoke-lottie"].TryEnsureLottieSourceLoaded())
    throw new InvalidOperationException("The packaged extensions did not resolve their attached source elements.");
if (!lottieImageOpened)
    throw new InvalidOperationException("The packaged Lottie extension did not request the raster through the managed provider.");
if (!smokeSvg.TryGetInlineSvg(out var svgMarkup) || !svgMarkup.Contains("<rect", StringComparison.Ordinal) || !smokeSvg.TrySetInlineSvg(svgMarkup))
    throw new InvalidOperationException("The packaged SVG module could not access inline child XML.");
document["button"].Click();
if (document.Title != "after") throw new InvalidOperationException("Lua event did not execute.");
if (renderer.GeneratedTextures < 2) throw new InvalidOperationException("SVG and Lottie did not both produce textures.");
#endif
ui.ReleaseCompiledGeometry(renderer);
if (renderer.GeometryDraws == 0 || renderer.ReleasedGeometries == 0 || renderer.LiveGeometries != 0)
    throw new InvalidOperationException("The packaged compiled geometry callbacks did not draw and release their handles.");
SmokeCompiledEffects(ui, renderer);
Console.WriteLine($"Package smoke passed: RmlUi {ui.Version}, {renderer.Draws} draw calls.");

static void SmokeCompiledEffects(RmlUi session, SmokeRenderer effectsRenderer)
{
    using var effectsContext = session.CreateContext("compiled-effects-smoke", 32, 32);
    var effectsManager = effectsContext.GetRenderManager();
    using (var effectShader = effectsManager.CompileShader("smoke-compiled-shader")
        ?? throw new InvalidOperationException("The packaged renderer did not compile the smoke shader."))
    {
        using var mask = effectsManager.MakeGeometry(new(
            [new(new(0, 0), new(255, 0, 0)), new(new(8, 0), new(255, 0, 0)), new(new(0, 8), new(255, 0, 0))],
            [0, 1, 2], "?smoke-compiled-texture"));
        var texture = effectsManager.GetTexture(new("?smoke-compiled-texture"));
        session.RegisterElementInstancer("smoke-compiled-effects", _ => new SmokeCompiledEffectsElement(effectShader, mask, texture));
        using var effectsDocument = effectsContext.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
            <smoke-compiled-effects style="position:absolute;left:6px;top:7px;width:16px;height:16px;clip:none"/>
            </body></rml>
            """).Show();
        var priorMaskDraws = effectsRenderer.CompiledMaskDraws;
        var priorShaderDraws = effectsRenderer.CompiledShaderDraws;
        effectsContext.Update().Render();
        if (effectsRenderer.CompiledMaskDraws <= priorMaskDraws || effectsRenderer.CompiledShaderDraws <= priorShaderDraws ||
            effectsRenderer.LiveGeometries != 1 || effectsRenderer.ClipMaskEnabled)
            throw new InvalidOperationException("The packaged compiled effects did not draw with one retained mask or restore the clip state.");
        var priorReleases = effectsRenderer.ReleasedGeometries;
        mask.ReplaceMesh(new(
            [new(new(0, 0), new(0, 255, 0)), new(new(16, 0), new(0, 255, 0)), new(new(0, 16), new(0, 255, 0))],
            [0, 1, 2], "?smoke-compiled-texture"));
        if (effectsRenderer.ReleasedGeometries != priorReleases + 1 || effectsRenderer.LiveGeometries != 0)
            throw new InvalidOperationException("The packaged replacement did not release its previous geometry.");
        effectsContext.Render();
        if (effectsRenderer.LiveGeometries != 1)
            throw new InvalidOperationException("The packaged replacement did not compile on the next retained draw.");
    }
    if (effectsRenderer.CompiledShaderActive || effectsRenderer.LiveGeometries != 0)
        throw new InvalidOperationException("The packaged compiled effects did not release their shader and retained geometry.");
}

#if SMOKE_EXTENSIONS
static void SmokeRendererPackages()
{
    Type[] adapters =
    [
        typeof(RmlUiSharp.Direct3D11.Direct3D11Renderer),
        typeof(RmlUiSharp.Direct3D12.Direct3D12Renderer),
        typeof(RmlUiSharp.MonoGame.MonoGameRenderer),
        typeof(RmlUiSharp.OpenGL.OpenGL2Renderer),
        typeof(RmlUiSharp.OpenGL.OpenGL3Renderer),
        typeof(RmlUiSharp.SdlGpu.SdlGpuRenderer),
        typeof(RmlUiSharp.SkiaSharp.SkiaRenderer),
        typeof(RmlUiSharp.Vulkan.VulkanRenderer),
    ];
    foreach (var adapter in adapters)
    {
        if (!typeof(IRmlRenderer).IsAssignableFrom(adapter) && !typeof(RmlNativeRenderer).IsAssignableFrom(adapter))
            throw new InvalidOperationException($"The packaged renderer {adapter.FullName} has an unexpected contract.");
    }

    using var bitmap = new SkiaSharp.SKBitmap(16, 16, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul);
    using var canvas = new SkiaSharp.SKCanvas(bitmap);
    using var backend = new RmlUiSharp.SkiaSharp.SkiaRenderer(canvas);
    using var ui = RmlUi.CreateBuilder().WithRenderer(backend).Build();
    using var context = ui.CreateContext("packaged-renderer", 16, 16);
    using var document = context.LoadDocumentFromMemory("""
        <rml><head><style>body { margin: 0; width: 8px; height: 8px; background-color: #ff0000; }</style></head><body/></rml>
        """).Show();
    context.Update().Render();
    if (bitmap.GetPixel(4, 4) != SkiaSharp.SKColors.Red)
        throw new InvalidOperationException("The packaged SkiaSharp renderer did not draw the document.");
    Console.WriteLine("Renderer package contracts and SkiaSharp pixel smoke passed.");
}
#endif

[RmlModel("menu")]
sealed partial class Menu
{
    [RmlBind] public partial string Status { get; private set; } = "Waiting";
    [RmlBind] public partial ObservableCollection<Player> Players { get; set; } = [new()];
    [RmlBind] public int CommandCount { get; private set; }
    [RmlOn("click", "#ready")] public void Ready() => Status = "Ready";
    [RmlCommand(DirtyAllVariables = true)] public void Increment() => CommandCount++;
}

sealed partial class Player
{
    [RmlBind] public partial int Score { get; set; }
}

[RmlModel("manual")]
sealed class ManualModel
{
    [RmlBind, RmlRowType<ManualRow>] public IReadOnlyList<ManualRow> Rows { get; } = [new()];
}

sealed class ManualRow
{
    [RmlBind] public int Count => 17;
}

[RmlModel("nested")]
sealed partial class NestedModel
{
    [RmlBind] public partial NestedParty Party { get; set; } = new();
}

sealed class NestedParty
{
    [RmlBind] public ObservableCollection<NestedPlayer> Players { get; } = [new()];
}

sealed partial class NestedPlayer
{
    [RmlBind] public partial int Score { get; set; } = 7;
    [RmlBind] public IReadOnlyList<int> Scores { get; } = [1, 2];
}

partial record struct PrivateNestedModelSmoke
{
    public static void Verify(RmlContext context)
    {
        var model = new PrivateModel();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="private_nested"><p id="score">{{party.captain.points}}/{{reserves[0].captain.points}}</p>
              <div data-alias-captain="party.captain"><button id="edit" data-event-click="captain.points = 21"/></div>
            </body></rml>
            """, model).Show();
        context.Update();
        if (view.Document["score"].TextContent != "4/6")
            throw new InvalidOperationException("The packaged private nested schemas did not bind.");
        view.Document["edit"].Click();
        context.Update();
        if (model.Party.Captain.Score != 21 || view.Document["score"].TextContent != "21/6")
            throw new InvalidOperationException("The packaged private nested binding did not round-trip an RML edit.");
        model.Party = new();
        model.Reserves[0].Captain.Score = 8;
        context.Update();
        if (view.Document["score"].TextContent != "4/8")
            throw new InvalidOperationException("The packaged private nested binding lost change notifications.");
    }

    [RmlModel("private_nested")]
    private sealed partial class PrivateModel
    {
        [RmlBind] public partial PrivateParty Party { get; set; } = new();
        [RmlBind] public PrivateParty[] Reserves { get; } = [new() { Captain = new PrivatePlayer { Score = 6 } }];
    }

    private sealed class PrivateParty
    {
        [RmlBind] public PrivatePlayer Captain { get; init; } = new();
    }

    private sealed partial class PrivatePlayer
    {
        [RmlBind("points")] public partial int Score { get; set; } = 4;
    }
}

[RmlModel("closed_generic")]
sealed partial class GenericSmokeModel<T>
{
    [RmlBind] public partial GenericSmokeRow<T> Current { get; set; } = new();
}

sealed class GenericSmokeRow<T>
{
    [RmlBind] public T Value { get; set; } = default!;
}

[RmlModel("smoke_flight")]
sealed partial class SmokeFlightModel
{
    [RmlBind] public partial IReadOnlyList<SmokeFlightPlan> Plans { get; set; } = [];
}

readonly record struct SmokeFlightPlan([property: RmlBind] int Altitude, [property: RmlBind] string CallSign);

readonly record struct SmokeQuantity(int Value)
{
    public static bool TryDecode(int value, out SmokeQuantity result)
    {
        result = new(value);
        return value >= 0;
    }
}

sealed class SmokeHighlight : IRmlCustomDataView
{
    public RmlDataViewMutation Update(object? value) => RmlDataViewMutation.ToggleClass("active", value is true);
}

sealed class SmokeToggle : IRmlCustomDataController
{
    public object ProcessEvent(RmlEvent eventData, object? currentValue) => currentValue is false;
}

sealed class SmokeElement : IRmlCustomElement
{
    public object ScriptObject => this;
    public int Updates { get; private set; }
    public int Releases { get; private set; }
    public RmlIntrinsicDimensions? GetIntrinsicDimensions() => new(new Vector2(32, 16), 2);
    public void OnUpdate() => Updates++;
    public void OnRender(RmlElementRenderContext context) => context.Draw(
        [new(new(0, 0), new(255, 0, 0)), new(new(8, 0), new(255, 0, 0)), new(new(0, 8), new(255, 0, 0))], [0, 1, 2]);
    public void OnRelease() => Releases++;
}

sealed class SmokeDecorator : IRmlCustomDecorator
{
    public int Generates { get; private set; }
    public int Releases { get; private set; }
    public void GenerateGeometry(RmlDecoratorGeometryContext context)
    {
        Generates++;
        context.AddMesh([new(new(0, 0), new(0, 0, 255)), new(new(8, 0), new(0, 0, 255)), new(new(0, 8), new(0, 0, 255))], [0, 1, 2]);
    }
    public void OnRelease() => Releases++;
}

sealed class SmokeFilter : IRmlCustomFilter
{
    public int Compiles { get; private set; }
    public int Releases { get; private set; }
    public RmlCustomFilterPlan Compile(RmlFilterContext context)
    {
        Compiles++;
        return new("opacity", new(0.5f, 0, default, default));
    }
    public void OnRelease() => Releases++;
}

sealed class SmokeFontEffect : IRmlCustomFontEffect
{
    public RmlColor Color => new(0, 0, 255);
    public int Releases { get; private set; }
    public void OnRelease() => Releases++;
}

#if SMOKE_LUA
sealed class LuaSmokeCounter
{
    public long Value { get; set; }
}

[RmlLuaObject]
sealed partial class LuaSmokeMenu
{
    [RmlLuaProperty(Writable = true)] public int Selection { get; set; }
    [RmlLuaMethod] public int NextItem(int step) => Selection += step;
    [RmlLuaMethod] public RmlLuaResults ReadSelection() => RmlLuaResults.From([Selection > 0, Selection]);
    public string Hidden => "private";
}
#endif

sealed class SmokeCompiledEffectsElement(RmlCompiledShader shader, RmlGeometry mask, RmlTextureView texture) : IRmlCustomElement
{
    public void OnRender(RmlElementRenderContext context)
    {
        context.SetClipMasks([new(mask, RmlClipMaskOperation.Set)]);
        var clips = context.GetActiveClipMasks();
        if (clips.Count != 1 || clips[0].Mesh.Indices.Length != 3)
            throw new InvalidOperationException("The packaged clip snapshot did not include its retained mask geometry.");
        context.DrawWithFileTexture(texture, mask, new(2.4f, -1.4f), shader);
    }
}

sealed class SmokeClock : IRmlSystemInterface
{
    public double Time { get; set; }
    public double? GetElapsedTime() => Time;
}

sealed class SmokeRenderer : IRmlCompiledClipMaskRenderer, IRmlCompiledShaderRenderer
{
    private readonly HashSet<nuint> _geometry = [];
    private nuint _nextGeometry;
    public int Draws { get; private set; }
    public int GeometryDraws { get; private set; }
    public int ReleasedGeometries { get; private set; }
    public int LiveGeometries => _geometry.Count;
    public int CompiledMaskDraws { get; private set; }
    public int CompiledShaderDraws { get; private set; }
    public bool ClipMaskEnabled { get; private set; }
    public bool CompiledShaderActive { get; private set; }

    public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        if (vertices.IsEmpty || indices.IsEmpty) return 0;
        var handle = ++_nextGeometry;
        _geometry.Add(handle);
        return handle;
    }

    public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
    {
        RequireGeometry(geometry);
        GeometryDraws++;
        Draws++;
    }

    public void ReleaseGeometry(nuint geometry)
    {
        if (!_geometry.Remove(geometry)) throw new InvalidOperationException("The packaged renderer released an unknown geometry handle.");
        ReleasedGeometries++;
    }

    private void RequireGeometry(nuint geometry)
    {
        if (!_geometry.Contains(geometry)) throw new InvalidOperationException("The packaged renderer received an expired geometry handle.");
    }

    public void EnableClipMask(bool enable) => ClipMaskEnabled = enable;

    public void RenderCompiledToClipMask(RmlClipMaskOperation operation, nuint geometry, Vector2 translation)
    {
        RequireGeometry(geometry);
        if (!ClipMaskEnabled) throw new InvalidOperationException("The packaged renderer drew a disabled compiled mask.");
        CompiledMaskDraws++;
    }

    private const int CompiledShaderHandle = 102;
    private const int CompiledTextureHandle = 103;

    public nuint CompileShader(string name, RmlShaderParameters parameters)
    {
        if (name != "smoke-compiled-shader") return 0;
        if (CompiledShaderActive) throw new InvalidOperationException("The packaged renderer compiled a second smoke shader.");
        CompiledShaderActive = true;
        return CompiledShaderHandle;
    }

    public void RenderCompiledShader(nuint shader, nuint geometry, Vector2 translation, nuint texture, double elapsedTime)
    {
        RequireGeometry(geometry);
        if (!CompiledShaderActive || shader != CompiledShaderHandle || texture != CompiledTextureHandle ||
            translation != new Vector2(8, 6) || !double.IsFinite(elapsedTime) || !ClipMaskEnabled)
            throw new InvalidOperationException("The packaged renderer received invalid compiled shader draw arguments.");
        CompiledShaderDraws++;
    }

    public void ReleaseShader(nuint shader)
    {
        if (!CompiledShaderActive || shader != CompiledShaderHandle)
            throw new InvalidOperationException("The packaged renderer released an unknown shader handle.");
        CompiledShaderActive = false;
    }

    public RmlTexture LoadTexture(string source) => source == "?smoke-compiled-texture" ? new(CompiledTextureHandle, 1, 1) : default;

    public int GeneratedTextures { get; private set; }
    public int ReleasedTextures { get; private set; }
    public int ReleasedFilters { get; private set; }
    public int FilterComposites { get; private set; }
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
        RmlRendererCapabilities.Transform | RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters |
        RmlRendererCapabilities.ClipMask | RmlRendererCapabilities.Shaders;
    public nuint PushLayer() => 100;
    public nuint CompileFilter(string name, RmlFilterParameters parameters) => name == "opacity" && MathF.Abs(parameters.Value - 0.5f) < 1e-6f ? 101u : 0u;
    public void CompositeLayers(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters)
    {
        if (filters.Contains((nuint)101)) FilterComposites++;
    }
    public void ReleaseFilter(nuint filter) { if (filter == 101) ReleasedFilters++; }
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (width <= 0 || height <= 0 || pixels.Length != width * height * 4) throw new InvalidOperationException("Invalid generated texture.");
        return (nuint)(++GeneratedTextures);
    }
    public void ReleaseTexture(nuint handle)
    {
        if (handle != 0) ReleasedTextures++;
    }
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
    {
        if (!vertices.IsEmpty && !indices.IsEmpty) Draws++;
    }
}
