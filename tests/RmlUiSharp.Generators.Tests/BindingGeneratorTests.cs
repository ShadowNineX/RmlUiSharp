using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace RmlUiSharp.Generators.Tests;

public sealed class BindingGeneratorTests
{
    private static readonly MetadataReference[] References =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(System.ComponentModel.INotifyPropertyChanged).Assembly.Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(typeof(RmlBindAttribute).Assembly.Location)
    ];

    private static GeneratorRunResult Generate(string body)
    {
        var syntax = CSharpSyntaxTree.ParseText("using RmlUiSharp;\n" + body);
        var compilation = CSharpCompilation.Create("Game", [syntax], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new BindablePropertyGenerator());
        driver = driver.RunGenerators(compilation, TestContext.Current.CancellationToken);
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
}
