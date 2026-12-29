using System.ComponentModel;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataModelRegistryTests
{
    [RmlModel("bound")]
    private sealed class Source : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        [RmlBind] public string Value { get; set; } = "initial";
        public bool Observed => PropertyChanged is not null;
        public void Notify() => PropertyChanged?.Invoke(this, new(nameof(Value)));
    }

    private sealed class InvalidBinding
    {
        [RmlBind("invalid name")] public string Value => "bad";
    }

    [Fact]
    public void RegistryTracksAllModelsAndReturnsIndependentSnapshots()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("registry", 320, 240);
        using var other = ui.CreateContext("other", 320, 240);
        var source = new Source();
        var scalar = context.CreateDataModel("scalar").Bind("value", 1);
        var bound = context.CreateDataModel(source);
        using var otherModel = other.CreateDataModel("scalar");
        Assert.Same(scalar, context.GetDataModel("scalar"));
        Assert.Same(bound, context.GetDataModel("bound"));
        Assert.Same(otherModel, other.GetDataModel("scalar"));
        Assert.Null(context.GetDataModel("missing"));
        var snapshot = context.GetDataModels();
        Assert.Equal(2, snapshot.Count);
        Assert.Throws<RmlException>(() => context.CreateDataModel("scalar"));
        Assert.Same(scalar, context.GetDataModel("scalar"));
        Assert.True(source.Observed);
        source.Notify();
        Assert.True(context.RemoveDataModel("bound"));
        Assert.True(bound.IsDisposed);
        Assert.False(source.Observed);
        Assert.False(context.RemoveDataModel("bound"));
        Assert.Same(bound, snapshot["bound"]);
        Assert.Single(context.GetDataModels());
        context.Update();
        scalar.Dispose();
        Assert.Empty(context.GetDataModels());
        using var replacement = context.CreateDataModel("scalar");
        Assert.Same(replacement, context.GetDataModel("scalar"));
        context.Dispose();
        Assert.True(replacement.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => context.GetDataModels());
        Assert.Throws<ObjectDisposedException>(() => context.GetDataModel("scalar"));
        Assert.Throws<ObjectDisposedException>(() => context.RemoveDataModel("scalar"));
    }

    [Fact]
    public void NativeNameSnapshotsAreSortedAndIndependentOfModelLifetime()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-model-names", 320, 240);
        Assert.Empty(context.GetDataModelNames());

        using var second = context.CreateDataModel("zulu");
        using var first = context.CreateDataModel("Alpha");
        var names = context.GetDataModelNames();
        Assert.Equal(new[] { "Alpha", "zulu" }, names);

        second.Dispose();
        Assert.Equal("Alpha", Assert.Single(context.GetDataModelNames()));
        context.Dispose();
        Assert.True(first.IsDisposed);
        Assert.Equal(new[] { "Alpha", "zulu" }, names);
        Assert.Throws<ObjectDisposedException>(() => context.GetDataModelNames());
    }

    [Fact]
    public void MalformedUtf16CannotAliasAValidNativeName()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-model-names", 320, 240);
        Assert.Throws<EncoderFallbackException>(() => context.CreateDataModel("\uD800"));
        Assert.Empty(context.GetDataModelNames());
        using var valid = context.CreateDataModel("\uFFFD");
        Assert.Same(valid, context.GetDataModel("\uFFFD"));
        Assert.Equal("\uFFFD", Assert.Single(context.GetDataModelNames()));
    }

    [Fact]
    public void RemovingViewModelDoesNotPreventViewFromClosingItsDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("view-registry", 320, 240);
        var source = new Source();
        var view = context.LoadViewFromMemory("<rml><body data-model='bound'><p>{{value}}</p></body></rml>", source).Show();
        context.Update();
        Assert.NotNull(context.GetDataModel("bound"));
        Assert.True(context.RemoveDataModel("bound"));
        Assert.False(source.Observed);
        Assert.False(view.Document.IsDisposed);
        view.Dispose();
        Assert.True(view.Document.IsDisposed);
        view.Dispose();
        using var replacement = context.CreateDataModel(source);
        Assert.Same(replacement, context.GetDataModel("bound"));
    }

    [Fact]
    public void FailedRegistrationAndViewLoadingRollBackTheRegistry()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rollback", 320, 240);
        Assert.Throws<RmlException>(() => context.CreateDataModel("broken", new InvalidBinding()));
        Assert.Null(context.GetDataModel("broken"));
        var source = new Source();
        Assert.Throws<RmlException>(() => context.LoadView("missing-file.rml", source));
        Assert.Null(context.GetDataModel("bound"));
        Assert.False(source.Observed);
        Assert.Empty(context.GetDataModels());
        using var model = context.CreateDataModel(source);
        Assert.Same(model, context.GetDataModel("bound"));
    }
}
