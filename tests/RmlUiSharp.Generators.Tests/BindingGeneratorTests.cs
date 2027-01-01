using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace RmlUiSharp.Generators.Tests;

public sealed class BindingGeneratorTests
{
    private static readonly MetadataReference[] References =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(System.ComponentModel.INotifyPropertyChanged).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(System.Text.Json.JsonNamingPolicy).Assembly.Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(typeof(RmlBindAttribute).Assembly.Location)
    ];

    private static GeneratorRunResult Generate(string body, bool verifyCompilation = false)
    {
        // Roslyn 4.14 exposes the field keyword in preview.
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var syntax = CSharpSyntaxTree.ParseText("using RmlUiSharp;\n" + body, parseOptions);
        var compilation = CSharpCompilation.Create("Game", [syntax], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new BindablePropertyGenerator().AsSourceGenerator()], parseOptions: parseOptions);
        var cancellation = TestContext.Current.CancellationToken;
        if (verifyCompilation)
        {
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellation);
            Assert.Empty(output.GetDiagnostics(cancellation).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        }
        else
        {
            driver = driver.RunGenerators(compilation, cancellation);
        }
        var result = Assert.Single(driver.GetRunResult().Results);
        Assert.Null(result.Exception);
        return result;
    }

    [Theory]
    [InlineData("partial class A { [RmlBind] public static partial int X { get; set; } }", "RML001")]
    [InlineData("partial class A { [RmlBind] public partial int X { get; } }", "RML001")]
    [InlineData("partial class A { [RmlBind] public partial int X { private get; set; } }", "RML001")]
    [InlineData("class Container { partial class A { [RmlBind] public partial int X { get; set; } } }", "RML001")]
    [InlineData("partial class A { [RmlBind] public partial decimal X { get; set; } }", "RML002")]
    [InlineData("class Parent {} partial class A : Parent { [RmlBind] public partial int X { get; set; } }", "RML003")]
    [InlineData("partial class A : System.ComponentModel.INotifyPropertyChanged { public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; [RmlBind] public partial int X { get; set; } }", "RML004")]
    [InlineData("partial class A { [RmlBind] public partial decimal[] X { get; set; } }", "RML002")]
    public void ReportsUnsupportedDeclarationsAtTheirProperty(string source, string id)
    {
        var result = Generate(source);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("X", diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan));
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void LeavesExplicitImplementationsAndUnmarkedPropertiesAlone()
    {
        var result = Generate("""
            partial class Menu
            {
                [RmlBind] public int Manual { get; set; }
                [RmlBind] public partial int Custom { get; set; }
                public partial int Custom { get => 1; set { } }
                public partial int Other { get; set; }
            }
            """);
        Assert.Empty(result.GeneratedSources);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DistinguishesSameNamedPropertiesAndPreservesModifiers()
    {
        var result = Generate("""
            namespace Example;
            partial class A { [RmlBind] public partial string? Name { get; private set; } }
            partial class B : RmlObservableObject { [RmlBind] public partial string Name { get; init; } }
            """);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.GeneratedSources.Length);
        Assert.Contains(result.GeneratedSources, item => item.SourceText.ToString().Contains("private set => this.SetProperty(ref field, value);"));
        Assert.Contains(result.GeneratedSources, item => item.SourceText.ToString().Contains("init => this.SetProperty(ref field, value);"));
    }

    [Theory]
    [InlineData("System.Collections.ObjectModel.ObservableCollection<Player>")]
    [InlineData("System.Collections.ObjectModel.ObservableCollection<Player>?")]
    [InlineData("System.Collections.Generic.IReadOnlyList<Player>")]
    [InlineData("System.Collections.Generic.IReadOnlyList<Player>?")]
    [InlineData("Player[]")]
    [InlineData("Player[]?")]
    public void RowCollectionsEmitMetadataForTheElementType(string collection)
    {
        var result = Generate($$"""
            namespace Game;
            class BasePlayer { [RmlBind("display_name")] public string Name { get; set; } }
            class Player : BasePlayer { }
            partial class Menu { [RmlBind("players")] public partial {{collection}} Players { get; set; } }
            """);
        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("[global::RmlUiSharp.RmlRowType<global::Game.Player>]", source);
        Assert.Contains("DynamicallyAccessedMemberTypes.PublicProperties, typeof(global::Game.Player)", source);
        Assert.Contains("partial", source);
        Assert.Contains("this.SetProperty(ref field, value)", source);
    }

    [Fact]
    public void ExplicitAliasedRowMetadataIsNotDuplicated()
    {
        var result = Generate("""
            using PlayerRow = RmlUiSharp.RmlRowTypeAttribute<Player>;
            class Player { [RmlBind] public int Score { get; set; } }
            partial class Menu { [RmlBind, PlayerRow] public partial Player[] Players { get; set; } }
            """);
        Assert.Empty(result.Diagnostics);
        Assert.DoesNotContain("RmlRowType", Assert.Single(result.GeneratedSources).SourceText.ToString());
    }

    [Fact]
    public void HandwrittenExplicitRowMetadataRootsPrivateNestedType()
    {
        var result = Generate("""
            namespace Game;
            class Menu
            {
                private class Player { [RmlBind] public int Score { get; set; } }
                [RmlBind, RmlRowType<Player>] private Player[] Players => [];
                [RmlBind, RmlRowType<Player>] private Player[] Reserves => [];
            }
            """);
        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("ModuleInitializer", source);
        Assert.Contains("\"Game.Menu+Player\", \"Game\"", source);
        Assert.Equal(1, source.Split("DynamicDependency").Length - 1);
    }

    [Theory]
    [InlineData("class Player { public int Score { get; set; } }", "Player[]", "")]
    [InlineData("class Player { [RmlBind] public decimal Score { get; set; } }", "Player[]", "")]
    [InlineData("class Player { [RmlBind] public decimal[] Scores { get; set; } }", "Player[]", "")]
    [InlineData("class Player { [RmlBind] public int Score { get; set; } }", "Player[][]", "")]
    [InlineData("class Player { [RmlBind] public int Score { get; set; } } class Other {}", "Player[]", "[RmlRowType<Other>]")]
    [InlineData("class Player { [RmlBind] public int Score { get; set; } }", "Player[]", "[RmlRowType<int>]")]
    [InlineData("", "int[]", "[RmlRowType<string>]")]
    public void InvalidRowsAndMetadataReportUnsupportedType(string rows, string type, string metadata)
    {
        var result = Generate($$"""
            {{rows}}
            partial class Menu { [RmlBind] {{metadata}} public partial {{type}} Players { get; set; } }
            """);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("RML002", diagnostic.Id);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void OpenGenericRowsCannotBeUsedAsAttributeTypeArguments()
    {
        var result = Generate("""
            class Row<T> { [RmlBind] public string Value { get; set; } }
            partial class Menu<T> { [RmlBind] public partial Row<T>[] Players { get; set; } }
            """);
        Assert.Equal("RML002", Assert.Single(result.Diagnostics).Id);
        Assert.Empty(result.GeneratedSources);
    }
    [Fact]
    public void NestedObjectsAndListsGenerateTypedSchemasAndPartialSetters()
    {
        var result = Generate("""
            namespace Game;
            class Player { [RmlBind("points")] public int Score { get; set; } [RmlBind] public string? Label { get; } }
            class Party { [RmlBind] public Player[] Players { get; } [RmlBind] public int[] Scores { get; } }
            partial class Menu { [RmlBind] public partial Party Current { get; set; } }
            """);
        Assert.Empty(result.Diagnostics);
        var sources = result.GeneratedSources.Select(s => s.SourceText.ToString()).ToArray();
        Assert.Contains(sources, text => text.Contains("RegisterStructure<global::Game.Menu, global::Game.Party>"));
        Assert.Contains(sources, text => text.Contains("Collection<global::Game.Player>"));
        Assert.Contains(sources, text => text.Contains("Member<int>(\"points\", static item => item.@Score, static (item, value) => item.@Score = value)"));
        Assert.Contains(sources, text => text.Contains("Member<string?>"));
        Assert.Contains(sources, text => text.Contains("this.SetProperty(ref field, value)"));
        Assert.DoesNotContain(sources, text => text.Contains("DynamicDependency"));
    }

    [Theory]
    [InlineData("public IReadOnlyList<Row> Rows { get; } = [];")]
    [InlineData("public partial IReadOnlyList<Row> Rows { get; set; } = [];")]
    public void ValueCollectionsGenerateTypedCopyBackForInitProperties(string property)
    {
        var result = Generate($$"""
            using System.Collections.Generic;
            namespace Game;
            readonly record struct Row([property: RmlBind("points")] int Score, string Label)
            {
                [RmlBind] public string Caption => Label;
            }
            partial class Menu { [RmlBind] {{property}} }
            """, verifyCompilation: true);

        Assert.Empty(result.Diagnostics);
        var binding = Assert.Single(result.GeneratedSources.Select(source => source.SourceText.ToString()),
            text => text.Contains("RegisterValueCollection<global::Game.Menu, global::Game.Row>"));
        Assert.Contains("Member<int>(\"points\", static item => item.@Score, static (item, value) => item with { @Score = value })", binding);
        Assert.Contains("static item => item.@Caption);", binding);
        Assert.DoesNotContain("DynamicDependency", binding);
    }

    [Theory]
    [InlineData("class Node { [RmlBind] public Node Next { get; set; } }")]
    [InlineData("class Node { [RmlBind] public decimal Amount { get; set; } }")]
    public void InvalidHandwrittenGraphsProduceActionableDiagnostic(string nested)
    {
        var result = Generate(nested + " class Model { [RmlBind] public Node Root { get; set; } }");
        Assert.All(result.Diagnostics, d => Assert.Equal("RML005", d.Id));
        Assert.NotEmpty(result.Diagnostics);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void PrivateNestedModelsRegisterTypesInsideTheirPartialContainer()
    {
        var result = Generate("""
            namespace Game;
            partial class Screen
            {
                private sealed partial class Menu
                {
                    [RmlBind] public partial Party Current { get; set; } = new();
                    [RmlBind] public Party[] Parties { get; } = [];
                }
                private sealed class Party
                {
                    [RmlBind] public Person Captain { get; } = new();
                }
                private sealed class Person { [RmlBind] public int Score { get; set; } }
            }
            """);
        Assert.Empty(result.Diagnostics);
        var sources = result.GeneratedSources.Select(source => source.SourceText.ToString()).ToArray();
        Assert.Contains(sources, text => text.Contains("namespace Game;") && text.Contains("partial class Screen") &&
            text.Contains("RegisterStructure<global::Game.Screen.Menu, global::Game.Screen.Party>"));
        Assert.Contains(sources, text => text.Contains("namespace Game;") && text.Contains("partial class Screen") &&
            text.Contains("RegisterCollection<global::Game.Screen.Menu, global::Game.Screen.Party>"));
        Assert.DoesNotContain(sources, text => text.Contains("DynamicDependency"));
    }

    [Theory]
    [InlineData("record")]
    [InlineData("record class")]
    [InlineData("record struct")]
    [InlineData("struct")]
    public void PrivateNestedRegistrationPreservesContainerKind(string container)
    {
        var result = Generate($$"""
            namespace Game;
            partial {{container}} Screen
            {
                private sealed class Menu { [RmlBind] public Party Current { get; set; } = new(); }
                private sealed class Party { [RmlBind("score")] public int Score { get; set; } }
            }
            """, verifyCompilation: true);

        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains($"partial {container} Screen", source);
        Assert.Contains("[global::System.Runtime.CompilerServices.ModuleInitializer]", source);
        Assert.Contains("RegisterStructure<global::Game.Screen.Menu, global::Game.Screen.Party>", source);
        Assert.DoesNotContain("DynamicDependency", source);
    }

    [Theory]
    [InlineData("struct")]
    [InlineData("record struct")]
    public void ValueTypeOwnersDoNotEmitClassConstrainedRegistrations(string owner)
    {
        var result = Generate($$"""
            partial struct Screen
            {
                private {{owner}} PrivateModel { [RmlBind] public Party Current => new(); }
                private sealed class Party { [RmlBind("score")] public int Score { get; set; } }
            }
            {{owner}} Model { [RmlBind] public PublicParty Current => new(); }
            class PublicParty { [RmlBind("score")] public int Score { get; set; } }
            """, verifyCompilation: true);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void PrivateInterfaceOwnersCanRegisterInsidePartialStructs()
    {
        var result = Generate("""
            partial struct Screen
            {
                private interface Menu { [RmlBind] Party Current { get; } }
                private sealed class Party { [RmlBind("score")] public int Score { get; set; } }
            }
            """, verifyCompilation: true);

        Assert.Empty(result.Diagnostics);
        var source = Assert.Single(result.GeneratedSources).SourceText.ToString();
        Assert.Contains("RegisterStructure<global::Screen.Menu, global::Screen.Party>", source);
    }

    [Fact]
    public void PrivateNestedGraphInGenericContainerStillRequiresExplicitSchema()
    {
        var result = Generate("""
            partial class Screen<T>
            {
                private sealed partial class Menu { [RmlBind] public partial Party Current { get; set; } = new(); }
                private sealed class Party { [RmlBind] public int Score { get; set; } }
            }
            """);
        Assert.Equal("RML002", Assert.Single(result.Diagnostics).Id);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void ClosedGenericOptInsSubstituteScalarTypesAndRegisterEachFormOnce()
    {
        var result = Generate("""
            [assembly: RmlGenerateSchema<Game.Menu<int>>]
            [assembly: RmlGenerateSchema<Game.Menu<string>>]
            [assembly: RmlGenerateSchema<Game.Menu<int>>]
            namespace Game;
            partial class Menu<T> { [RmlBind] public partial Row<T> Current { get; set; } = new(); }
            class Row<T> { [RmlBind] public T Value { get; set; } = default!; }
            """);
        Assert.Empty(result.Diagnostics);
        var sources = result.GeneratedSources.Select(source => source.SourceText.ToString()).ToArray();
        Assert.Equal(3, sources.Length);
        Assert.Contains(sources, text => text.Contains("RegisterStructure<global::Game.Menu<int>, global::Game.Row<int>>") && text.Contains("Member<int>"));
        Assert.Contains(sources, text => text.Contains("RegisterStructure<global::Game.Menu<string>, global::Game.Row<string>>") && text.Contains("Member<string>"));
        Assert.DoesNotContain(sources, text => text.Contains("DynamicDependency"));
    }

    [Theory]
    [InlineData("[assembly: RmlGenerateSchema<Menu<decimal>>] class Menu<T> { [RmlBind] public Row<T> Current { get; } } class Row<T> { [RmlBind] public T Value { get; } }")]
    [InlineData("[assembly: RmlGenerateSchema<System.Collections.Generic.List<int>>]")]
    [InlineData("[assembly: RmlGenerateSchema<int[]>]")]
    public void ClosedSchemaOptInReportsUnsupportedGraphsAndForeignModels(string source)
    {
        var result = Generate(source);
        Assert.Equal("RML006", Assert.Single(result.Diagnostics).Id);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void PartialObjectGraphWithCycleIsRejected()
    {
        var result = Generate("class Node { [RmlBind] public Node Next { get; set; } } partial class Model { [RmlBind] public partial Node Root { get; set; } }");
        Assert.Contains(result.Diagnostics, d => d.Id == "RML002");
        Assert.Empty(result.GeneratedSources);
    }
}
