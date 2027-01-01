using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace RmlUiSharp.Generators.Tests;

public sealed class LuaBindingGeneratorTests
{
    private static readonly MetadataReference[] References =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Numerics.Vectors").Location),
        MetadataReference.CreateFromFile(typeof(RmlColor).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(RmlLuaObjectAttribute).Assembly.Location)
    ];

    private static GeneratorRunResult Generate(string body)
    {
        var syntax = CSharpSyntaxTree.ParseText("#nullable enable\nusing RmlUiSharp;\n" + body);
        var compilation = CSharpCompilation.Create("Game", [syntax], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new LuaBindingGenerator());
        var cancellation = TestContext.Current.CancellationToken;
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellation);
        var result = Assert.Single(driver.GetRunResult().Results);
        Assert.Null(result.Exception);
        Assert.Empty(output.GetDiagnostics(cancellation).Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning));
        return result;
    }

    [Fact]
    public void OptInGeneratesInheritedSchemaAgainstTheConstructedBaseType()
    {
        var result = Generate("""
            namespace Example;
            class Model<T>
            {
                [RmlLuaProperty(Writable = true)] public T? Label { get; set; }
                public int Hidden => 1;
            }
            [RmlLuaObject(IncludeInheritedMembers = true)]
            sealed partial class Menu : Model<string>
            {
                public new int Label => 3;
            }
            """);

        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("schema.Property(\"label\", static target => ((global::Example.Model<string>)target).@Label", source);
        Assert.Contains("((global::Example.Model<string>)target).@Label =", source);
        Assert.DoesNotContain("Hidden", source);
    }

    [Fact]
    public void SchemaUsesTheNearestAnnotatedVirtualOverrideOnce()
    {
        var result = Generate("""
            class Base
            {
                [RmlLuaMethod("original")] public virtual int Evaluate() => 1;
            }
            class Intermediate : Base
            {
                [RmlLuaMethod("effective")] public override int Evaluate() => 2;
            }
            [RmlLuaObject(IncludeInheritedMembers = true)]
            sealed partial class Derived : Intermediate
            {
                public override int Evaluate() => 3;
            }
            """);

        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("schema.Method(\"effective\"", source);
        Assert.Contains("((global::Intermediate)target).@Evaluate()", source);
        Assert.DoesNotContain("\"original\"", source);
        Assert.Equal(1, source.Split("schema.Method(").Length - 1);
    }

    [Fact]
    public void GeneratesTypedSchemaOnlyForOptedInMembersAcrossPartialDeclarations()
    {
        var result = Generate("""
            namespace Example;
            partial class Outer<T>
            {
                [RmlLuaObject] private sealed partial class Menu
                {
                    [RmlLuaProperty] public string UIName { get; set; } = "";
                    [RmlLuaProperty(Writable = true)] public (int X, int Y)? Center { get; set; }
                    public string Hidden => "";
                }
                partial class Menu
                {
                    [RmlLuaMethod("set")] public void @class(bool? flag, int i, long id, double? d, string? value) { }
                    [RmlLuaMethod] public RmlColor Tint(System.Numerics.Vector2 v, RmlColorF color) => default;
                    [RmlLuaMethod] public RmlLuaResults TryRead(string key) => RmlLuaResults.Empty;
                    public void Secret() { }
                }
            }
            """);
        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("schema.Property(\"ui_name\", static target => target.@UIName);", source);
        Assert.Contains("schema.Method(\"set\"", source);
        Assert.Contains("schema.MethodWithResults(\"try_read\"", source);
        Assert.Contains("AllowVectorAndColorArguments()", source);
        Assert.DoesNotContain("Hidden", source);
        Assert.DoesNotContain("Secret", source);
    }

    [Theory]
    [InlineData("[RmlLuaObject] class A { [RmlLuaProperty] public int Count => 1; }", "RML007")]
    [InlineData("[RmlLuaObject] partial class A { public string Name => \"\"; }", "RML007")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaProperty] private int Count => 1; }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaProperty(Writable = true)] public int Count { get; init; } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaProperty] public object State => this; }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public static void Reset() { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public void Reset(int n = 1) { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public void Reset<T>() { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public void Reset(ref int n) { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public decimal Reset() => 0; }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaProperty] public RmlLuaResults Values => default; }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod] public void Reset(RmlLuaResults values) { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaMethod(\" \")] public void Reset() { } }", "RML008")]
    [InlineData("[RmlLuaObject] partial class A { [RmlLuaProperty] public int MaxHP => 0; [RmlLuaMethod(\"max_hp\")] public void Heal() { } }", "RML009")]
    [InlineData("class Base { [RmlLuaProperty] public int Count => 1; } [RmlLuaObject] partial class A : Base { }", "RML007")]
    [InlineData("class Base { [RmlLuaProperty] public int Count => 1; } [RmlLuaObject(IncludeInheritedMembers = true)] partial class A : Base { [RmlLuaMethod(\"count\")] public void Reset() { } }", "RML009")]
    public void ReportsUnsupportedSchemaAtSource(string source, string id)
    {
        var result = Generate(source);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.True(diagnostic.Location.IsInSource);
        Assert.Empty(result.GeneratedSources);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(33)]
    public void HonorsNativeMethodArgumentLimit(int count)
    {
        var parameters = string.Join(", ", Enumerable.Range(0, count).Select(i => "int p" + i));
        var result = Generate("[RmlLuaObject] partial class A { [RmlLuaMethod] public void Update(" + parameters + ") { } }");
        if (count == 32)
        {
            Assert.Empty(result.Diagnostics);
            Assert.Single(result.GeneratedSources);
        }
        else
        {
            Assert.Equal("RML008", Assert.Single(result.Diagnostics).Id);
            Assert.Empty(result.GeneratedSources);
        }
    }
}
