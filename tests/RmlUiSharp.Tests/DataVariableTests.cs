using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataVariableTests
{
    private enum ByteMode : byte { Ready = 1 }
    private enum SignedMode : long { Minimum = long.MinValue }
    private enum WideMode : ulong { Maximum = ulong.MaxValue }

    [Fact]
    public void EnumFunctionBindingRendersAndRejectsOutOfRangeAssignmentsWithoutDirtying()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-enum", 200, 80);
        ByteMode mode = ByteMode.Ready;
        int writes = 0;
        using var model = context.CreateDataModel("model")
            .BindFunc("mode", () => mode, value =>
            {
                mode = value;
                writes++;
            })
            .BindFunc("readonly_mode", static () => SignedMode.Minimum)
            .RegisterTransform("format_mode", static values => ((long)values[0]!).ToString(CultureInfo.InvariantCulture));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="mode">{{mode | format_mode}}</p></body></rml>
            """).Show();
        context.Update();

        var variable = model.Variable("mode");
        var readOnly = model.Variable("readonly_mode");
        Assert.Equal("1", document["mode"].TextContent);
        Assert.True(variable.TryGetValue(out var original));
        Assert.Equal(1L, Assert.IsType<long>(original));
        Assert.True(readOnly.TryGetValue(out var minimum));
        Assert.Equal(long.MinValue, Assert.IsType<long>(minimum));
        Assert.False(readOnly.TrySetValue(1L));
        Assert.False(model.IsDirty("readonly_mode"));

        Assert.False(variable.TrySetValue(256L));
        Assert.False(variable.TrySetValue(-1L));
        Assert.False(variable.TrySetValue(1.5));
        Assert.Equal(ByteMode.Ready, mode);
        Assert.Equal(0, writes);
        Assert.False(model.IsDirty("mode"));

        Assert.True(variable.TrySetValue("255"));
        Assert.Equal((ByteMode)255, mode);
        Assert.Equal(1, writes);
        Assert.True(model.IsDirty("mode"));
        context.Update();
        Assert.Equal("255", document["mode"].TextContent);
        Assert.False(model.IsDirty("mode"));
    }

    [Fact]
    public void WideEnumFunctionBindingKeepsAllBitsAlongsideAnExplicitCodec()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-wide-enum", 200, 80);
        WideMode mode = WideMode.Maximum;
        using var model = context.CreateDataModel("model")
            .BindFunc("mode", () => mode, value => mode = value);
        var variable = model.Variable("mode");
        Assert.True(variable.TryGetValue(out var original));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(original));
        Assert.Null(context.GetRegisteredScalarDefinition<WideMode>());

        model.RegisterScalar<WideMode, string>(static mode => mode == WideMode.Maximum ? "maximum" : "other")
            .BindScalar("custom", () => mode);
        Assert.True(model.Variable("custom").TryGetValue(out var encoded));
        Assert.Equal("maximum", Assert.IsType<string>(encoded));

        Assert.False(variable.TrySetValue(-1L));
        Assert.False(variable.TrySetValue("18446744073709551616"));
        Assert.False(model.IsDirty("mode"));
        Assert.Equal(WideMode.Maximum, mode);

        Assert.True(variable.TrySetValue("9223372036854775809"));
        Assert.Equal((WideMode)9_223_372_036_854_775_809UL, mode);
        Assert.True(variable.TrySetValue(ulong.MaxValue));
        Assert.Equal(WideMode.Maximum, mode);
        Assert.True(variable.TryGetValue(out var roundTrip));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(roundTrip));
    }

    [Fact]
    public void TypedFunctionBindingPreservesIdentifiersAndKeepsModelsIndependent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-variants", 200, 80);
        ulong identifier = ulong.MaxValue;
        const ulong otherIdentifier = 9_007_199_254_740_993UL;
        using var model = context.CreateDataModel("model")
            .BindFunc("identifier", () => identifier, value => identifier = value)
            .RegisterTransform("format_identifier", static values => ((ulong)values[0]!).ToString(CultureInfo.InvariantCulture));
        using var other = context.CreateDataModel("other")
            .BindFunc("identifier", () => otherIdentifier);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="identifier">{{identifier | format_identifier}}</p></body></rml>
            """).Show();
        context.Update();

        var variable = model.Variable("identifier");
        var otherVariable = other.Variable("identifier");
        Assert.True(variable.TryGetValue(out var original));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(original));
        Assert.Equal("18446744073709551615", document["identifier"].TextContent);
        Assert.False(model.IsDirty("identifier"));

        Assert.False(variable.TrySetValue(-1L));
        Assert.False(variable.TrySetValue("18446744073709551616"));
        Assert.False(otherVariable.TrySetValue(1UL));
        Assert.Equal(ulong.MaxValue, identifier);
        Assert.False(model.IsDirty("identifier"));
        Assert.False(other.IsDirty("identifier"));

        Assert.True(variable.TrySetValue("9007199254740995"));
        Assert.Equal(9_007_199_254_740_995UL, identifier);
        Assert.True(model.IsDirty("identifier"));
        context.Update();
        Assert.Equal("9007199254740995", document["identifier"].TextContent);
        Assert.True(otherVariable.TryGetValue(out var unchanged));
        Assert.Equal(otherIdentifier, Assert.IsType<ulong>(unchanged));
        Assert.Null(context.GetRegisteredScalarDefinition<ulong>());

        model.RegisterScalar<ulong, string>(static value => value == 7UL ? "encoded" : "different")
            .BindScalar("custom", static () => 7UL);
        Assert.True(model.Variable("custom").TryGetValue(out var encoded));
        Assert.Equal("encoded", Assert.IsType<string>(encoded));
        Assert.True(variable.TryGetValue(out var stillExact));
        Assert.Equal(identifier, Assert.IsType<ulong>(stillExact));
    }

    [Fact]
    public void TypedFunctionBindingUsesExactVectorValuesAndRetainsExistingNumberBehavior()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-vector", 200, 80);
        var position = new Vector2(2, 3);
        using var model = context.CreateDataModel("model")
            .BindFunc("position", () => position, value => position = value)
            .BindFunc("legacy", static () => 7);
        var variable = model.Variable("position");

        Assert.True(variable.TryGetValue(out var original));
        Assert.Equal(new Vector2(2, 3), Assert.IsType<Vector2>(original));
        Assert.False(variable.TrySetValue(new Vector3(4, 5, 0)));
        Assert.Equal(new Vector2(2, 3), position);
        Assert.True(variable.TrySetValue(new Vector2(4, 5)));
        Assert.Equal(new Vector2(4, 5), position);
        Assert.True(model.Variable("legacy").TryGetValue(out var legacy));
        Assert.Equal(7d, Assert.IsType<double>(legacy));
    }

    [Fact]
    public void TypedFunctionBindingsRoundTripTheRemainingVariantRepresentations()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-variant-kinds", 200, 80);
        using var model = context.CreateDataModel("model");

        Check("unsigned", uint.MaxValue, 123u);
        Check("signed", long.MinValue, long.MaxValue);
        Check("position", new Vector3(1, 2, 3), new Vector3(4, -5, 6));
        Check("bounds", new Vector4(2, 4, 6, 8), new Vector4(1, 3, 5, 7));
        Check("tint", new RmlColor(1, 2, 3, 4), new RmlColor(255, 0, 100, 128));
        Check("linear_tint", new RmlColorF(0, .25f, .5f, 1), new RmlColorF(.25f, .5f, .75f, 1));

        void Check<T>(string name, T initial, T replacement)
        {
            T value = initial;
            model.BindFunc(name, () => value, next => value = next);
            var variable = model.Variable(name);
            Assert.True(variable.TryGetValue(out var original));
            Assert.Equal(initial, Assert.IsType<T>(original));
            Assert.True(variable.TrySetValue(replacement));
            Assert.Equal(replacement, value);
            Assert.True(variable.TryGetValue(out var updated));
            Assert.Equal(replacement, Assert.IsType<T>(updated));
        }
    }

    [Fact]
    public void TypedFunctionBindingKeepsItsSlotAfterFailuresAndReleasesItWithTheModel()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-lifetime", 200, 80);
        using var model = context.CreateDataModel("model")
            .BindFunc("identifier", static () => 11UL, static _ => throw new InvalidOperationException("Write rejected."));
        var original = model.Variable("identifier");

        Assert.Throws<RmlException>(() => model.BindFunc("identifier", static () => 12UL));
        var failure = Assert.Throws<InvalidOperationException>(() => original.TrySetValue(13UL));
        Assert.Equal("Write rejected.", failure.Message);
        Assert.False(model.IsDirty("identifier"));
        Assert.True(original.TryGetValue(out var current));
        Assert.Equal(11UL, Assert.IsType<ulong>(current));

        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => original.TryGetValue(out _));
        using var replacement = context.CreateDataModel("model").BindFunc("identifier", static () => 14UL);
        Assert.True(replacement.Variable("identifier").TryGetValue(out var next));
        Assert.Equal(14UL, Assert.IsType<ulong>(next));
    }

    [Fact]
    public void RootKindSnapshotsReadNativeShapesWithoutEvaluatingBindings()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-variable-kinds", 200, 150);
        using var model = context.CreateDataModel("model", allowMissingVariables: true);
        Assert.Empty(model.GetVariableKinds());

        var items = new ObservableCollection<string>();
        var source = new Player { Name = "Amy", Score = 2 };
        model.Bind("first", "ready")
            .Bind("items", items)
            .BindStructure("player", source, schema => schema.Member("name", value => value.Name))
            .BindFunc<string>("computed", () => throw new InvalidOperationException("The getter was evaluated."))
            .BindEventCallback("submit", _ => throw new InvalidOperationException("The event was evaluated."));

        var kinds = model.GetVariableKinds();
        Assert.Equal(4, kinds.Count);
        Assert.Equal(RmlDataVariableKind.Scalar, kinds["first"]);
        Assert.Equal(RmlDataVariableKind.Array, kinds["items"]);
        Assert.Equal(RmlDataVariableKind.Struct, kinds["player"]);
        Assert.Equal(RmlDataVariableKind.Scalar, kinds["computed"]);
        Assert.DoesNotContain("submit", kinds.Keys);
        Assert.DoesNotContain("name", kinds.Keys);

        model.Bind("later", false);
        Assert.Equal(RmlDataVariableKind.Scalar, model.GetVariableKinds()["later"]);
        Assert.DoesNotContain("later", kinds.Keys);

        model.Dispose();
        Assert.Equal(RmlDataVariableKind.Array, kinds["items"]);
        Assert.Throws<ObjectDisposedException>(() => model.GetVariableKinds());
    }

    [Fact]
    public void IntConstantsKeepTheirNativeTypeAndRejectWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-int-constants", 200, 150);
        using var model = context.CreateDataModel("model")
            .BindIntConstant("lowest", int.MinValue)
            .BindIntConstant("highest", int.MaxValue)
            .Bind("mutable", 3);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="output">{{lowest}} {{highest}}</p></body></rml>
            """).Show();
        context.Update();

        var lowest = model.Variable("lowest");
        var highest = model.Variable("highest");
        Assert.True(lowest.TryGetValue(out var minimum));
        Assert.Equal(int.MinValue, Assert.IsType<int>(minimum));
        Assert.True(highest.TryGetValue(out var maximum));
        Assert.Equal(int.MaxValue, Assert.IsType<int>(maximum));
        Assert.Equal("-2147483648 2147483647", document["output"].TextContent);
        Assert.Equal(RmlDataVariableKind.Scalar, model.GetVariableKinds()["lowest"]);

        Assert.False(lowest.TrySetValue(42));
        Assert.False(model.IsDirty("lowest"));
        Assert.Throws<RmlException>(() => model.BindIntConstant("lowest", 0));
        Assert.Throws<RmlException>(() => model.Bind("highest", 0));
        Assert.Throws<RmlException>(() => model.BindIntConstant("mutable", 0));
        Assert.Throws<RmlException>(() => model.BindIntConstant("invalid name", 0));
        Assert.DoesNotContain("invalid name", model.GetVariableKinds().Keys);
        Assert.True(lowest.TryGetValue(out var retained));
        Assert.Equal(int.MinValue, Assert.IsType<int>(retained));

        model.DirtyVariable("lowest");
        Assert.True(model.IsDirty("lowest"));
        context.Update();
        Assert.False(model.IsDirty("lowest"));
        Assert.Equal("-2147483648 2147483647", document["output"].TextContent);

        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => lowest.TryGetValue(out _));
    }

    [Fact]
    public void ReadsNativeShapesAndUpdatesWritableVariables()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-variables", 200, 150);
        var source = new Player { Name = "Amy", Score = 2 };
        using var model = context.CreateDataModel("model").BindStructure("player", source, schema => schema
            .Member("name", value => value.Name, (value, name) => value.Name = name)
            .Member("score", value => value.Score));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="name">{{player.name}}</p></body></rml>
            """).Show();
        context.Update();

        var root = model.Variable("player");
        var definition = Assert.IsType<RmlDataVariableDefinition>(root.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Struct, definition.Kind);
        Assert.Equal(["name", "score"], definition.MemberNames);
        Assert.Null(root.GetArraySize());
        Assert.False(root.TryGetValue(out _));
        Assert.False(root.TrySetValue("Sonic"));
        Assert.False(root.Member("score").TrySetValue(5));
        Assert.False(model.IsDirty("player"));

        var name = root.Member("name");
        Assert.Equal(RmlDataVariableKind.Scalar, name.GetDefinition()?.Kind);
        Assert.True(name.TryGetValue(out var before));
        Assert.Equal("Amy", before);
        Assert.True(name.TrySetValue("Sonic"));
        Assert.Equal("Sonic", source.Name);
        Assert.True(model.IsDirty("player"));
        context.Update();
        Assert.Equal("Sonic", document["name"].TextContent);

        document.Dispose();
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => name.TryGetValue(out _));
        Assert.Equal(["name", "score"], definition.MemberNames);
    }

    [Fact]
    public void RejectsNonFiniteNumbersWithoutDirtyingTheRoot()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-number", 100, 50);
        using var model = context.CreateDataModel("model").Bind("number", 3d);
        using var document = context.LoadDocumentFromMemory("<rml><body data-model='model'>{{number}}</body></rml>").Show();
        context.Update();

        var variable = model.Variable("number");
        Assert.False(variable.TrySetValue(double.NaN));
        Assert.False(variable.TrySetValue("1e9999"));
        Assert.True(variable.TryGetValue(out var retained));
        Assert.Equal(3d, Assert.IsType<double>(retained));
        Assert.False(model.IsDirty("number"));
    }

    [Fact]
    public void TypedMemberWritesRejectMalformedNamesAndPreserveScalarTextConversion()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-variable-names", 100, 50);
        var source = new Player { Name = "Original" };
        int writes = 0;
        using var model = context.CreateDataModel("model").BindStructure("player", source, schema => schema
            .Member("name\ufffd", value => value.Name, (value, name) =>
            {
                writes++;
                value.Name = name;
            }));
        context.Update();

        var player = model.Variable("player");
        var legacyAlias = player.Member("name\ud800");
        Assert.True(legacyAlias.TryGetValue(out var original));
        Assert.Equal("Original", original);
        Assert.False(legacyAlias.TrySetValue("Wrong member"));
        Assert.Equal("Original", source.Name);
        Assert.Equal(0, writes);
        Assert.False(model.IsDirty("player"));

        var name = player.Member("name\ufffd");
        Assert.True(name.TrySetValue("Updated\ud800"));
        Assert.Equal("Updated\ufffd", source.Name);
        Assert.True(name.TryGetValue(out var updated));
        Assert.Equal("Updated\ufffd", updated);
        Assert.Equal(1, writes);
        Assert.True(model.IsDirty("player"));
    }

    [Fact]
    public void ResolvesArrayPositionsAgainAfterCollectionChanges()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-array", 100, 50);
        var items = new ObservableCollection<string> { "first", "second" };
        using var model = context.CreateDataModel("model").Bind("items", items);

        var array = model.Variable("items");
        var position = array.At(1);
        Assert.Equal(RmlDataVariableKind.Array, array.GetDefinition()?.Kind);
        Assert.Equal(2, array.GetArraySize());
        Assert.True(array.Member("size").TryGetValue(out var size));
        Assert.Equal(2, size);
        Assert.True(position.TryGetValue(out var original));
        Assert.Equal("second", original);

        items.RemoveAt(0);
        Assert.Equal(1, array.GetArraySize());
        Assert.False(position.TryGetValue(out _));
        items.Add("replacement");
        Assert.True(position.TryGetValue(out var replacement));
        Assert.Equal("replacement", replacement);
        Assert.Null(model.Variable("missing").GetDefinition());
        Assert.Throws<ArgumentOutOfRangeException>(() => array.At(-1));
    }

    [Fact]
    public void NamedReadOnlyAddressResolvesManagedCollectionNotifications()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("named-read-only-array", 100, 50);
        var items = new ObservableCollection<string> { "first", "second" };
        using var model = context.CreateDataModel("model").Bind("items", items);
        var array = context.GetDataModelVariable("model", "items");
        var address = array.At(1);

        Assert.Equal(RmlDataVariableKind.Array, array.GetDefinition()?.Kind);
        Assert.Equal(2, array.GetArraySize());
        Assert.True(address.TryGetValue(out var second));
        Assert.Equal("second", second);
        Assert.Equal(RmlDataVariableKind.Scalar, address.GetDefinition()?.Kind);
        Assert.Null(address.GetArraySize());
        items.RemoveAt(0);
        Assert.Equal(1, array.GetArraySize());
        Assert.Null(address.GetDefinition());
        Assert.False(address.TryGetValue(out _));
        items.Add("replacement");
        Assert.Equal(2, array.GetArraySize());
        Assert.True(address.TryGetValue(out var replacement));
        Assert.Equal("replacement", replacement);
        items.Clear();
        Assert.Equal(0, array.GetArraySize());
    }

    [Fact]
    public void NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("named-read-only-definition", 100, 50);
        using var model = context.CreateDataModel("model")
            .BindStructure("player", new Player(), schema => schema.Member("score", value => value.Score))
            .BindFunc<string>("computed", () => throw new InvalidOperationException("The getter was evaluated."));
        var address = context.GetDataModelVariable("model", "player");
        var snapshot = Assert.IsType<RmlDataVariableDefinition>(address.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Struct, snapshot.Kind);
        Assert.Equal(["score"], snapshot.MemberNames);
        Assert.Equal(RmlDataVariableKind.Scalar, address.Member("score").GetDefinition()?.Kind);
        Assert.Equal(RmlDataVariableKind.Scalar, context.GetDataModelVariable("model", "computed").GetDefinition()?.Kind);

        model.Dispose();
        Assert.Null(address.GetDefinition());
        Assert.Null(address.GetArraySize());

        using var replacement = context.CreateDataModel("model").Bind("player", new ObservableCollection<string> { "Amy" });
        Assert.Equal(RmlDataVariableKind.Array, address.GetDefinition()?.Kind);
        Assert.Equal(1, address.GetArraySize());
        Assert.Equal(["score"], snapshot.MemberNames);
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => address.GetDefinition());
        Assert.Throws<ObjectDisposedException>(() => address.GetArraySize());
    }

    [Fact]
    public void WritableNamedManagedAddressUsesLiveBindingsAndPropagatesSetterFailures()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("named-managed-write", 100, 50);
        var items = new ObservableCollection<string> { "first", "second" };
        var title = "Ready";
        var fail = true;
        var failure = new FormatException("setter failed");
        using var model = context.CreateDataModel("model")
            .Bind("items", items)
            .BindIntConstant("fixed_value", 42)
            .BindFunc("title", () => title, value =>
            {
                if (fail) throw failure;
                title = value;
            });
        context.Update();

        var address = context.GetWritableDataModelVariable("model", "title");
        Assert.Same(failure, Assert.Throws<FormatException>(() => address.TrySetValue("Failed")));
        Assert.False(model.IsDirty("title"));
        Assert.Equal("Ready", title);
        fail = false;
        Assert.True(address.TrySetValue("Updated"));
        Assert.True(model.IsDirty("title"));
        Assert.Equal("Updated", title);

        var array = context.GetWritableDataModelVariable("model", "items");
        Assert.False(array.Member("size").TrySetValue(10));
        Assert.False(context.GetWritableDataModelVariable("model", "fixed_value").TrySetValue(0));
        Assert.False(model.IsDirty("fixed_value"));
        var item = array.At(1);
        Assert.True(item.TrySetValue("new second"));
        Assert.Equal("new second", items[1]);
        items.RemoveAt(0);
        Assert.False(item.TrySetValue("missing"));
        Assert.Equal("new second", items[0]);
    }

    private sealed class Player
    {
        public string Name { get; set; } = "";
        public int Score { get; init; }
    }
}
