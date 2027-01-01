using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomElementTests
{
    private sealed class TestRenderer : IRmlRenderer
    {
        public List<(RmlVertex[] Vertices, int[] Indices, Vector2 Translation, nuint Texture)> Draws { get; } = [];
        public RmlTexture LoadTexture(string source) => source == "?custom-texture" ? new(71, 1, 1) : default;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
            => Draws.Add((vertices.ToArray(), indices.ToArray(), translation, texture));
    }

    private sealed class Behavior : IRmlCustomElement
    {
        public int Updates { get; private set; }
        public int Layouts { get; private set; }
        public int Resizes { get; private set; }
        public int Renders { get; private set; }
        public int DensityChanges { get; private set; }
        public int StyleChanges { get; private set; }
        public int Releases { get; private set; }
        public RmlIntrinsicDimensions? Intrinsic { get; set; }
        public Action? ReleaseAction { get; set; }
        public List<IReadOnlyDictionary<string, object?>> Attributes { get; } = [];
        public List<RmlEvent> Actions { get; } = [];
        public List<RmlPropertyId[]> PropertyChanges { get; } = [];
        public List<(string Name, bool Enabled)> PseudoClassChanges { get; } = [];
        public List<RmlElementChildChange> AddedChildren { get; } = [];
        public List<RmlElementChildChange> RemovedChildren { get; } = [];
        public void OnUpdate() => Updates++;
        public void OnLayout() => Layouts++;
        public void OnResize() => Resizes++;
        public void OnRender() => Renders++;
        public void OnDpRatioChange() => DensityChanges++;
        public void OnStyleSheetChange() => StyleChanges++;
        public void OnAttributesChanged(IReadOnlyDictionary<string, object?> attributes) => Attributes.Add(attributes);
        public void OnPropertiesChanged(ReadOnlySpan<RmlPropertyId> properties) => PropertyChanges.Add(properties.ToArray());
        public void OnPseudoClassChanged(string name, bool enabled) => PseudoClassChanges.Add((name, enabled));
        public void OnChildAdded(RmlElementChildChange child) => AddedChildren.Add(child);
        public void OnChildRemoved(RmlElementChildChange child) => RemovedChildren.Add(child);
        public RmlIntrinsicDimensions? GetIntrinsicDimensions() => Intrinsic;
        public void OnDefaultAction(RmlEvent value) => Actions.Add(value);
        public void OnRelease()
        {
            Releases++;
            ReleaseAction?.Invoke();
        }
    }

    private sealed class BaselineElement : IRmlCustomElement
    {
        public Func<float?>? Read { get; set; }
        public float? GetBaseline() => Read?.Invoke();
    }

    private sealed class LayoutProbe : IRmlCustomElement
    {
        public Vector2 Size { get; set; } = new(20, 16);
        public float Baseline { get; set; } = 4;
        public int Layouts { get; private set; }
        public RmlIntrinsicDimensions? GetIntrinsicDimensions() => new RmlIntrinsicDimensions(Size);
        public float? GetBaseline() => Baseline;
        public void OnLayout() => Layouts++;
    }

    private sealed class HitTestElement : IRmlCustomElement
    {
        public Func<RmlElementHitTest, bool?>? Test { get; set; }
        public bool? IsPointWithinElement(RmlElementHitTest hit) => Test?.Invoke(hit);
    }

    private sealed class MarkupElement : IRmlCustomElementMarkup
    {
        public Func<string?>? Read { get; set; }
        public Func<string, bool>? Write { get; set; }
        public string? Title { get; private set; }
        public int Releases { get; private set; }
        public string? GetInnerRml() => Read?.Invoke();
        public bool TrySetInnerRml(string markup) => Write?.Invoke(markup) ?? false;
        public void OnAttributesChanged(IReadOnlyDictionary<string, object?> attributes)
        {
            if (attributes.TryGetValue("title", out var value)) Title = (string?)value;
        }
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void CustomMarkupHandlesItsOwnContentAndCanDelegateToTheNativeDom()
    {
        using var ui = RmlUi.Create();
        var instances = new List<MarkupElement>();
        ui.RegisterElementInstancer("custom-markup", _ =>
        {
            var behavior = new MarkupElement();
            instances.Add(behavior);
            return behavior;
        });
        using var context = ui.CreateContext("custom-markup", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent">
              <custom-markup id="element"><span id="original"/></custom-markup>
              <custom-markup id="leaf"/>
            </div></body></rml>
            """);
        var element = document["element"];
        var leaf = document["leaf"];
        var parent = document["parent"];
        string? stored = null;
        instances[0].Read = () => stored;
        instances[1].Read = () => "<leaf-private/>";

        element.SetInnerRml("<span id='native'/>");
        Assert.Equal("native", element.FirstChild?.ElementId);
        Assert.Contains("native", element.InnerRml, StringComparison.Ordinal);
        Assert.Equal("<leaf-private/>", leaf.InnerRml);
        Assert.DoesNotContain("leaf-private", parent.InnerRml, StringComparison.Ordinal);

        instances[0].Write = markup => { stored = markup; return true; };
        const string custom = "<em>飛行</em>";
        Assert.Same(element, element.SetInnerRml(custom));
        Assert.Equal(custom, element.InnerRml);
        Assert.Equal("native", element.FirstChild?.ElementId);
        Assert.Contains(custom, parent.InnerRml, StringComparison.Ordinal);
        element.SetInnerRml("");
        Assert.Equal("", element.InnerRml);
        Assert.Equal("native", element.FirstChild?.ElementId);

        instances[0].Write = _ => throw new InvalidOperationException("SetText should only edit the DOM.");
        element.SetText("<plain>");
        Assert.Equal("", stored);
        stored = null;
        Assert.Equal("&lt;plain&gt;", element.InnerRml);
        document.Dispose();
        context.Update();
        Assert.All(instances, instance => Assert.Equal(1, instance.Releases));
        Assert.Throws<ObjectDisposedException>(() => element.SetInnerRml(custom));
    }

    [Fact]
    public void FailedCustomMarkupCallbacksPreserveChildrenAndAllowAValidRetry()
    {
        using var ui = RmlUi.Create();
        var behavior = new MarkupElement();
        ui.RegisterElementInstancer("custom-markup", _ => behavior);
        using var context = ui.CreateContext("failed-custom-markup", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><custom-markup id="element"><span id="existing"/></custom-markup></body></rml>
            """);
        var element = document["element"];
        var error = new InvalidOperationException("Markup rejected.");
        behavior.Write = _ => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => element.SetInnerRml("<div/>")));
        behavior.Write = markup => { _ = element.InnerRml; return false; };
        Assert.Throws<InvalidOperationException>(() => element.SetInnerRml("<div/>"));
        Assert.Equal("existing", element.FirstChild?.ElementId);

        behavior.Read = () => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => _ = element.InnerRml));
        behavior.Read = () => "\ud800";
        Assert.Throws<EncoderFallbackException>(() => _ = element.InnerRml);
        behavior.Read = null;
        behavior.Write = null;
        Assert.Contains("existing", element.InnerRml, StringComparison.Ordinal);
        element.SetInnerRml("<div id='recovered'/>");
        Assert.Equal("recovered", element.FirstChild?.ElementId);
    }

    private sealed class MarkupDataView : IRmlStructuralDataView
    {
        public string? Render(object? value) => (string?)value;
    }

    [Theory]
    [InlineData("rml")]
    [InlineData("content")]
    public void DataViewRetriesAnUnchangedMarkupValueAfterARejectedWrite(string view)
    {
        using var ui = RmlUi.Create();
        var behavior = new MarkupElement();
        ui.RegisterElementInstancer("custom-markup", _ => behavior);
        ui.RegisterStructuralDataViewInstancer("content", _ => new MarkupDataView());
        using var context = ui.CreateContext("retry-markup", 100, 100);
        using var model = context.CreateDataModel("model").Bind("caption", "<span id='original'/>");
        using var document = context.LoadDocumentFromMemory(
            $"<rml><body data-model='model'><custom-markup id='element' data-{view}='caption'/></body></rml>").Show();
        context.Update();
        var element = document["element"];
        Assert.Equal("original", element.FirstChild?.ElementId);
        var error = new InvalidOperationException("Markup rejected.");
        var attempts = 0;
        behavior.Write = _ => ++attempts == 1 ? throw error : false;
        model.Set("caption", "<span id='updated'/>");
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.Equal("original", element.FirstChild?.ElementId);

        model.DirtyVariable("caption");
        context.Update();
        Assert.Equal("updated", element.FirstChild?.ElementId);
        Assert.Equal(2, attempts);
        model.DirtyVariable("caption");
        context.Update();
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void DataForRetriesTheFailedRowAndPreservesEarlierRows()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("Row markup rejected.");
        var failedRow = new MarkupElement { Write = _ => throw error };
        var rowsCreated = 0;
        ui.RegisterElementInstancer("custom-row", args =>
            args.Attributes.ContainsKey("data-for") || ++rowsCreated != 2 ? new MarkupElement() : failedRow);
        using var context = ui.CreateContext("retry-row-markup", 100, 100);
        using var model = context.CreateDataModel("model").Bind("rows", new List<string> { "One", "Two", "Three" });
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><div id='parent'/></body></rml>").Show();
        var parent = document["parent"];
        parent.AppendChild(parent.InstanceStructuralDataElement("custom-row", "for", "row : rows",
            "<b class='entry'>{{row}}</b>"));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.Equal(1, failedRow.Releases);
        Assert.Single(parent.QueryAll(".entry")).SetAttribute("title", "preserved");

        model.DirtyVariable("rows");
        context.Update();
        var entries = parent.QueryAll(".entry");
        Assert.Equal(new[] { "One", "Two", "Three" }, entries.Select(item => item.TextContent));
        Assert.Equal("preserved", entries[0].GetAttribute("title"));
    }

    [Fact]
    public void FailedCustomDescendantSerializationDoesNotParseAReplacementIntoAnAncestorClone()
    {
        using var ui = RmlUi.Create();
        var instances = new List<MarkupElement>();
        ui.RegisterElementInstancer("custom-markup", _ =>
        {
            var behavior = new MarkupElement();
            instances.Add(behavior);
            return behavior;
        });
        using var context = ui.CreateContext("clone-markup", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent">
              <custom-markup><b class="original"/></custom-markup>
            </div></body></rml>
            """);
        var original = Assert.Single(instances);
        var error = new InvalidOperationException("Descendant serialization failed.");
        original.Read = () => throw error;
        var parent = document["parent"];
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => parent.Clone()));
        Assert.Single(instances);
        Assert.Single(parent.QueryAll(".original"));

        original.Read = null;
        var clone = parent.Clone();
        Assert.Equal(2, instances.Count);
        Assert.Single(clone.QueryAll(".original"));
        clone.ReleaseDetached();
        Assert.Equal(1, instances[1].Releases);
    }

    [Fact]
    public void SelectKeepsItsPreviousDisplayAndRetriesAfterAnOptionMarkupGetterFails()
    {
        using var ui = RmlUi.Create();
        var display = new List<MarkupElement>();
        var error = new InvalidOperationException("Option serialization failed.");
        var reject = false;
        var secondReads = 0;
        ui.RegisterElementInstancer("custom-markup", args =>
        {
            var behavior = new MarkupElement();
            if (args.ParentTag == "selectvalue") display.Add(behavior);
            if (args.ParentTag == "option" && Equals(args.Attributes.GetValueOrDefault("id"), "second-label"))
                behavior.Read = () =>
                {
                    secondReads++;
                    if (reject) throw error;
                    return "<b>Second</b>";
                };
            return behavior;
        });
        using var context = ui.CreateContext("select-markup-retry", 160, 100);
        using var model = context.CreateDataModel("model").Bind("first", "first caption").Bind("second", "second caption");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><select id="options">
              <option value="first" selected data-alias-label="first">
                <custom-markup data-attr-title="label"><b>First</b></custom-markup>
              </option>
              <option value="second" data-alias-label="second">
                <custom-markup id="second-label" data-attr-title="label"><b>Second</b></custom-markup>
              </option>
            </select></body></rml>
            """).Show();
        context.Update();
        var firstDisplay = Assert.Single(display);
        Assert.Equal("first caption", firstDisplay.Title);
        var select = document["options"];
        int readsBeforeSelection = secondReads;
        reject = true;
        select.SetSelectedOption(1);

        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.Equal(1, select.SelectedOptionIndex);
        Assert.Same(firstDisplay, Assert.Single(display));
        Assert.Equal(0, firstDisplay.Releases);
        Assert.Equal("first caption", firstDisplay.Title);
        Assert.Equal(readsBeforeSelection + 1, secondReads);

        reject = false;
        context.Update();
        Assert.Equal(2, display.Count);
        Assert.Equal(1, firstDisplay.Releases);
        Assert.Equal("second caption", display[1].Title);
        Assert.Equal(readsBeforeSelection + 2, secondReads);

        model.Set("second", "updated caption");
        context.Update();
        Assert.Equal(2, display.Count);
        Assert.Equal("updated caption", display[1].Title);
    }

    [Fact]
    public void CustomHitTestReceivesProjectedBorderCoordinatesAndUsesNativePointerRules()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new TestRenderer()).Build();
        RmlElementHitTest observed = default;
        var behavior = new HitTestElement
        {
            Test = hit =>
            {
                observed = hit;
                return hit.Position.X >= 0 && hit.Position.X < hit.BorderSize.X / 2 &&
                    hit.Position.Y >= 0 && hit.Position.Y < hit.BorderSize.Y;
            }
        };
        ui.RegisterElementInstancer("custom-shape", _ => behavior);
        using var context = ui.CreateContext("custom-hit", 150, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                #base { position: absolute; left: 0; top: 0; width: 100px; height: 80px; }
                #shape {
                    position: absolute; left: 20px; top: 10px; width: 40px; height: 20px;
                    z-index: 1; transform: translateX(10px);
                }
            </style></head><body><div id="base"/><custom-shape id="shape"/></body></rml>
            """).Show();
        context.Update().Render();

        Assert.Equal("shape", context.HitTest(new(35, 15)).Element?.ElementId);
        Assert.Equal(new Vector2(40, 20), observed.BorderSize);
        Assert.Equal(5, observed.Position.X, 3);
        Assert.Equal(5, observed.Position.Y, 3);
        Assert.Equal("base", context.HitTest(new(55, 15)).Element?.ElementId);
        Assert.Equal(25, observed.Position.X, 3);
        Assert.Equal(5, observed.Position.Y, 3);

        var shape = document["shape"];
        Assert.True(shape.IsPointWithin(25, 15));
        Assert.False(shape.IsPointWithin(45, 15));
        shape.SetStyle("pointer-events", "none");
        context.Update();
        Assert.Equal("base", context.HitTest(new(35, 15)).Element?.ElementId);
    }

    [Fact]
    public void CustomHitTestCanDeferToNativeBoundsAndRecoversAfterCallbackErrors()
    {
        using var ui = RmlUi.Create();
        var behavior = new HitTestElement();
        ui.RegisterElementInstancer("custom-shape", _ => behavior);
        using var context = ui.CreateContext("custom-hit-errors", 150, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
                <custom-shape id="shape" style="display:block;width:40px;height:20px;"/>
            </body></rml>
            """).Show();
        context.Update();

        var shape = document["shape"];
        Assert.True(shape.IsPointWithin(5, 5));
        Assert.False(shape.IsPointWithin(55, 5));
        var error = new InvalidOperationException("shape hit test failed");
        behavior.Test = _ => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => shape.IsPointWithin(5, 5)));
        behavior.Test = _ => shape.IsPointWithin(5, 5);
        Assert.Throws<InvalidOperationException>(() => shape.IsPointWithin(5, 5));
        behavior.Test = _ => true;
        Assert.True(shape.IsPointWithin(55, 5));
        behavior.Test = null;
        Assert.False(shape.IsPointWithin(55, 5));
    }

    [Fact]
    public void FailingHitTestCannotQueueHoverOrClickForTheRejectedShape()
    {
        using var ui = RmlUi.Create();
        var behavior = new HitTestElement { Test = _ => false };
        ui.RegisterElementInstancer("custom-shape", _ => behavior);
        using var context = ui.CreateContext("custom-hit-failed-move", 150, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
                <custom-shape id="shape" style="position:absolute;left:20px;top:10px;width:40px;height:20px;"/>
            </body></rml>
            """).Show();
        context.Update();

        var shape = document["shape"];
        int hoverCount = 0, clickCount = 0;
        using var mouseOver = shape.Subscribe("mouseover", _ => hoverCount++);
        using var click = shape.Subscribe("click", _ => clickCount++);
        context.MouseMove(5, 5);
        var error = new InvalidOperationException("shape hit test failed during mouse move");
        behavior.Test = _ => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.MouseMove(35, 15)));

        behavior.Test = _ => false;
        context.MouseDown();
        context.MouseUp();
        Assert.NotEqual("shape", context.HoverElement?.ElementId);
        Assert.Equal(0, hoverCount);
        Assert.Equal(0, clickCount);
    }

    [Theory]
    [InlineData(6f)]
    [InlineData(-3f)]
    public void CustomBaselineAlignsInlineSiblingsFromTheBottomMarginEdge(float baseline)
    {
        using var ui = RmlUi.Create();
        var behavior = new BaselineElement { Read = () => baseline };
        ui.RegisterElementInstancer("custom-icon", _ => behavior);
        using var context = ui.CreateContext("custom-baseline", 160, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                .item { display: inline-block; vertical-align: baseline; width: 16px; height: 16px; }
                #icon { margin-bottom: 2px; }
            </style></head><body><span class="item" id="ref"/><custom-icon class="item" id="icon"/></body></rml>
            """).Show();
        context.Update();

        var reference = document["ref"].Layout;
        var icon = document["icon"].Layout;
        Assert.Equal(0f, reference.Baseline);
        Assert.Equal(baseline, icon.Baseline);
        Assert.Equal(reference.Offset.Y + baseline - 2f, icon.Offset.Y);
    }

    [Fact]
    public void InvalidatingCustomLayoutReflowsOnlyTheOwningDocument()
    {
        const string markup = """
            <rml><head><style>
                body { margin: 0; }
                custom-metric, #sibling { display: inline-block; vertical-align: baseline; }
                #sibling { width: 10px; height: 16px; }
            </style></head><body><custom-metric id="metric"/><span id="sibling"/></body></rml>
            """;
        var first = new LayoutProbe();
        var second = new LayoutProbe();
        using var ui = RmlUi.Create();
        int instances = 0;
        ui.RegisterElementInstancer("custom-metric", _ => instances++ == 0 ? first : second);
        using var context = ui.CreateContext("custom-layout", 200, 150);
        using var document = context.LoadDocumentFromMemory(markup).Show();
        using var otherDocument = context.LoadDocumentFromMemory(markup).Show();
        context.Update();

        Assert.Equal(2, instances);
        var metric = document["metric"];
        var sibling = document["sibling"];
        var siblingBefore = sibling.Layout.Offset;
        Assert.Equal(20f, metric.Layout.Offset.Width);
        Assert.Equal(4f, metric.Layout.Offset.Y - siblingBefore.Y);

        first.Size = new(36, 16);
        first.Baseline = 10;
        context.Update();
        Assert.True(metric.TryGetIntrinsicDimensions(out var dimensions, out _));
        Assert.Equal(first.Size, dimensions);
        Assert.Equal(20f, metric.Layout.Offset.Width);
        Assert.Equal(siblingBefore, sibling.Layout.Offset);
        int firstLayouts = first.Layouts;
        int secondLayouts = second.Layouts;

        Assert.Same(metric, metric.InvalidateCustomLayout());
        context.Update();

        var siblingAfter = sibling.Layout.Offset;
        Assert.Equal(36f, metric.Layout.Offset.Width);
        Assert.Equal(siblingBefore.X + 16f, siblingAfter.X);
        Assert.Equal(10f, metric.Layout.Offset.Y - siblingAfter.Y);
        Assert.True(first.Layouts > firstLayouts);
        Assert.Equal(secondLayouts, second.Layouts);
    }

    [Fact]
    public void CustomLayoutInvalidationChecksTheElementAndCallbackScope()
    {
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("custom-metric", _ => new LayoutProbe());
        using var context = ui.CreateContext("custom-layout-guards", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><custom-metric id="metric"/><div id="ordinary"/></body></rml>
            """).Show();
        var ordinary = document["ordinary"];
        Assert.Throws<RmlException>(() => ordinary.InvalidateCustomLayout());

        var metric = document["metric"];
        int intercepted = 0;
        using var listener = metric.Intercept("click", _ =>
        {
            Assert.Throws<InvalidOperationException>(() => metric.InvalidateCustomLayout());
            intercepted++;
            return RmlEventPropagation.Continue;
        });
        metric.Click();
        Assert.Equal(1, intercepted);

        document.Close();
        Assert.Throws<ObjectDisposedException>(() => metric.InvalidateCustomLayout());
    }

    [Fact]
    public void CustomBaselineFallsBackToNativeLayoutAndRecoversAfterCallbackErrors()
    {
        using var ui = RmlUi.Create();
        var behavior = new BaselineElement();
        ui.RegisterElementInstancer("custom-badge", _ => behavior);
        using var context = ui.CreateContext("custom-baseline-errors", 160, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><custom-badge id="badge" style="display:inline-block; width:40px; height:40px;">
                <span style="display:inline-block; width:8px; height:8px;"/>
            </custom-badge></body></rml>
            """).Show();
        context.Update();
        var badge = document["badge"];
        // The last line of an inline-block gives this element a nonzero native baseline.
        var native = badge.Layout.Baseline;
        Assert.True(native > 0f);

        var error = new InvalidOperationException("baseline failed");
        behavior.Read = () => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => badge.Layout));
        behavior.Read = () => float.NaN;
        Assert.Throws<ArgumentOutOfRangeException>(() => badge.Layout);
        behavior.Read = () => float.PositiveInfinity;
        Assert.Throws<ArgumentOutOfRangeException>(() => badge.Layout);

        behavior.Read = () => 0f;
        Assert.Equal(0f, badge.Layout.Baseline);
        behavior.Read = null;
        Assert.Equal(native, badge.Layout.Baseline);
    }

    [Fact]
    public void CustomElementObservesNativePropertyAndPseudoClassChanges()
    {
        using var ui = RmlUi.Create();
        var behavior = new Behavior();
        ui.RegisterElementInstancer("custom-state", _ => behavior);
        using var context = ui.CreateContext("custom-state", 120, 120);
        using var document = context.LoadDocumentFromMemory("<rml><body><custom-state id='state'/></body></rml>").Show();
        var element = document["state"];
        context.Update();
        behavior.PropertyChanges.Clear();

        element.SetStyle("width", "17px");
        context.Update();
        Assert.Contains(RmlPropertyId.Width, behavior.PropertyChanges.SelectMany(ids => ids));
        element.SetPseudoClass("armed").SetPseudoClass("armed").SetPseudoClass("armed", false);
        Assert.Equal([("armed", true), ("armed", false)], behavior.PseudoClassChanges);
    }

    [Fact]
    public void CustomElementObservesSelfChildAndGrandchildTreeChanges()
    {
        using var ui = RmlUi.Create();
        var behavior = new Behavior();
        ui.RegisterElementInstancer("custom-tree", _ => behavior);
        using var context = ui.CreateContext("custom-tree", 120, 120);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        var custom = document.CreateElement("custom-tree").SetAttribute("id", "custom");
        var child = document.CreateElement("div").SetAttribute("id", "child");
        var grandchild = document.CreateElement("div").SetAttribute("id", "grandchild");
        var deeper = document.CreateElement("div");
        root.AppendChild(custom);
        custom.AppendChild(child);
        child.AppendChild(grandchild);
        grandchild.AppendChild(deeper);

        RmlElementChildChange selfChange = new("custom-tree", "custom", 0);
        RmlElementChildChange childChange = new("div", "child", 1);
        RmlElementChildChange grandchildChange = new("div", "grandchild", 2);
        Assert.Equal([selfChange, childChange, grandchildChange], behavior.AddedChildren);
        grandchild.RemoveChild(deeper).ReleaseDetached();
        child.RemoveChild(grandchild).ReleaseDetached();
        custom.RemoveChild(child).ReleaseDetached();
        root.RemoveChild(custom).ReleaseDetached();
        Assert.Equal([grandchildChange, childChange, selfChange], behavior.RemovedChildren);
        Assert.Equal(1, behavior.Releases);
    }

    [Fact]
    public void RegistrationIsSessionScopedAndNeverReplacesNativeInstancers()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.True(ui.HasElementInstancer("*"));
            Assert.True(ui.HasElementInstancer("input"));
            Assert.False(ui.HasElementInstancer("custom-gauge"));
            ui.RegisterElementInstancer("custom-gauge", _ => new Behavior());
            Assert.True(ui.HasElementInstancer("custom-gauge"));
            Assert.Throws<RmlException>(() => ui.RegisterElementInstancer("custom-gauge", _ => new Behavior()));
            Assert.Throws<RmlException>(() => ui.RegisterElementInstancer("input", _ => new Behavior()));
            Assert.Throws<RmlException>(() => ui.ReplaceElementInstancer("input", _ => new Behavior()));
            Assert.Throws<RmlException>(() => ui.ReplaceElementInstancer("missing-tag", _ => new Behavior()));
            Assert.Throws<ArgumentException>(() => ui.RegisterElementInstancer("*", _ => new Behavior()));
            Assert.Throws<ArgumentException>(() => ui.ReplaceElementInstancer("*", _ => new Behavior()));
            Assert.Throws<ArgumentException>(() => ui.RegisterElementInstancer("BadTag", _ => new Behavior()));
            Assert.Throws<ArgumentNullException>(() => ui.RegisterElementInstancer("bad", null!));
        }

        using var next = RmlUi.Create();
        Assert.False(next.HasElementInstancer("custom-gauge"));
        next.RegisterElementInstancer("custom-gauge", _ => new Behavior());
        Assert.True(next.HasElementInstancer("custom-gauge"));
    }

    [Fact]
    public void ReplacementKeepsExistingElementsAndDirectClonesOnTheirOriginalFactory()
    {
        List<Behavior> originalInstances = [];
        List<Behavior> replacementInstances = [];
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("custom-gauge", _ => AddBehavior(originalInstances));
        using var context = ui.CreateContext("replace-element-instancer", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><custom-gauge id='original'/></body></rml>").Show();
        var original = Assert.Single(originalInstances);
        var element = document["original"];

        Assert.Same(ui, ui.ReplaceElementInstancer("custom-gauge", _ => AddBehavior(replacementInstances)));
        using var destination = context.LoadDocumentFromMemory(
            "<rml><body><custom-gauge id='replacement'/></body></rml>").Show();
        var replacement = Assert.Single(replacementInstances);
        Assert.Equal(0, original.Releases);
        context.Update();
        Assert.True(original.Updates > 0);
        Assert.True(replacement.Updates > 0);

        var clone = element.Clone();
        Assert.Equal(2, originalInstances.Count);
        clone.ReleaseDetached();
        Assert.Equal(1, originalInstances[1].Releases);
        Assert.Single(replacementInstances);
        var error = Assert.Throws<RmlException>(() => destination.ImportElement(element));
        Assert.Contains("original instancer is no longer active", error.Message);
        Assert.Single(replacementInstances);

        var imported = document.ImportElement(destination["replacement"]);
        Assert.Equal(2, replacementInstances.Count);
        Assert.True(imported.IsDetached);
        ui.Dispose();
        Assert.All(originalInstances, behavior => Assert.Equal(1, behavior.Releases));
        Assert.All(replacementInstances, behavior => Assert.Equal(1, behavior.Releases));

        static Behavior AddBehavior(List<Behavior> instances)
        {
            var behavior = new Behavior();
            instances.Add(behavior);
            return behavior;
        }
    }

    [Fact]
    public void CustomMarkupReceivesPerInstanceCallbacksAndIntrinsicDimensions()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new TestRenderer()).Build();
        ui.RegisterEventType("measure", true, true, RmlDefaultActionPhase.TargetAndBubble);
        var created = new List<(RmlElementInstantiation Instance, Behavior Behavior)>();
        ui.RegisterElementInstancer("custom-gauge", args =>
        {
            var behavior = new Behavior { Intrinsic = new(new Vector2(32, 16), 2) };
            created.Add((args, behavior));
            return behavior;
        });

        using var context = ui.CreateContext("custom-element", 240, 160);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='parent'><custom-gauge id='first' label='Caf\u00e9'/><custom-gauge id='second'/></div></body></rml>").Show();
        Assert.Equal(2, created.Count);
        var (instance, first) = created.Single(entry => Equals(entry.Instance.Attributes["id"], "first"));
        var second = created.Single(entry => Equals(entry.Instance.Attributes["id"], "second")).Behavior;
        Assert.NotSame(first, second);
        Assert.Equal("custom-gauge", instance.Tag);
        Assert.Equal("div", instance.ParentTag);
        Assert.Equal("parent", instance.ParentId);
        Assert.Equal("Caf\u00e9", instance.Attributes["label"]);
        var element = document["first"];
        context.Update().Render();
        Assert.True(element.TryGetIntrinsicDimensions(out var dimensions, out var ratio));
        Assert.Equal(new Vector2(32, 16), dimensions);
        Assert.Equal(2f, ratio);
        Assert.True(first.Updates > 0);
        Assert.True(first.Layouts > 0);
        Assert.True(first.Resizes > 0);
        Assert.True(first.Renders > 0);
        int density = first.DensityChanges, style = first.StyleChanges;
        context.SetScale(2).Update();
        Assert.True(first.DensityChanges > density);
        using var sheet = ui.LoadStyleSheetFromMemory("custom-gauge { width: 30px; }"u8, "custom.rcss");
        document.SetStyleSheetContainer(sheet);
        context.Update();
        Assert.True(first.StyleChanges > style);

        element.SetAttribute("level", 42);
        Assert.Equal(42, first.Attributes.Last()["level"]);
        element.RemoveAttribute("level");
        Assert.Null(first.Attributes.Last()["level"]);
        Assert.Equal("Caf\u00e9", instance.Attributes["label"]);
        Assert.True(element.DispatchEvent("measure", new Dictionary<string, object?> { ["value"] = "request", ["amount"] = 7 }));
        var action = Assert.Single(first.Actions, e => e.Type == "measure");
        Assert.Equal("first", action.TargetId);
        Assert.Equal("request", action.Value);
        Assert.Equal(7, action.Parameters["amount"]);

        document.Close();
        context.Update();
        Assert.Equal(1, first.Releases);
        Assert.Equal(1, second.Releases);
    }

    [Fact]
    public void DetachedFactoryRetainsTypedAttributesAndReleasesExactlyOnce()
    {
        using var ui = RmlUi.Create();
        var instances = new List<(RmlElementInstantiation, Behavior)>();
        ui.RegisterElementInstancer("custom-gauge", args =>
        {
            var handler = new Behavior();
            instances.Add((args, handler));
            return handler;
        });
        using var context = ui.CreateContext("custom-element-detached", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        var custom = root.InstanceElement("custom-gauge", "custom-pilot", new Dictionary<string, object?>
        {
            ["id"] = "pilot", ["index"] = 7, ["color"] = new Vector4(1, 2, 3, 4)
        });
        Assert.True(custom.IsDetached);
        var (instance, handler) = Assert.Single(instances);
        Assert.Equal("custom-pilot", instance.Tag);
        Assert.Equal("root", instance.ParentId);
        Assert.Equal(7, instance.Attributes["index"]);
        Assert.Equal(new Vector4(1, 2, 3, 4), instance.Attributes["color"]);
        Assert.False(custom.TryGetIntrinsicDimensions(out _, out _));
        custom.ReleaseDetached();
        Assert.Equal(1, handler.Releases);
        document.Close();
        context.Update();
        Assert.Equal(1, handler.Releases);
    }

    [Fact]
    public void FactoryRejectsMalformedInitialAttributeKeysBeforeInvokingTheInstancer()
    {
        using var ui = RmlUi.Create();
        var instances = new List<RmlElementInstantiation>();
        ui.RegisterElementInstancer("custom-attributes", instance =>
        {
            instances.Add(instance);
            return new Behavior();
        });
        using var context = ui.CreateContext("factory-attribute-encoding", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        const string genuine = "key-\ufffd";
        const string malformed = "key-\ud800";

        Assert.Throws<EncoderFallbackException>(() => root.InstanceElement("custom-attributes", "custom-pilot",
            new Dictionary<string, object?> { [genuine] = 17, [malformed] = 23 }));
        Assert.Empty(instances);
        Assert.Equal(0, root.ChildCount);

        var child = root.InstanceElement("custom-attributes", "custom-pilot", new Dictionary<string, object?>
        {
            [genuine] = 17,
            ["text"] = "\ud800"
        });
        Assert.True(child.IsDetached);
        Assert.Equal("custom-pilot", child.TagName);
        var attributes = Assert.Single(instances).Attributes;
        Assert.Equal(17, attributes[genuine]);
        Assert.Equal("\ufffd", attributes["text"]);
        Assert.Equal(17, child.GetAttribute(genuine, -1));
        child.ReleaseDetached();
    }

    private sealed class DrawingBehavior : IRmlCustomElement
    {
        public Vector2 RenderSize { get; private set; }
        public string? Texture { get; set; }
        public int[] Indices { get; set; } = [0, 1, 2];
        public RmlVertex[] Vertices { get; set; } =
        [
            new(new(0, 0), new(255, 0, 0), new(0, 0)),
            new(new(10, 0), new(255, 0, 0), new(1, 0)),
            new(new(0, 10), new(255, 0, 0), new(0, 1))
        ];

        public void OnRender(RmlElementRenderContext context)
        {
            RenderSize = context.Size;
            context.Draw(Vertices, Indices, Texture);
        }
    }

    private sealed class RetainedDrawingBehavior : IRmlCustomElement
    {
        public RmlElementGeometry? Geometry { get; set; }
        public int Releases { get; private set; }

        public void OnRender(RmlElementRenderContext context)
        {
            if (Geometry is { } geometry) context.Draw(geometry);
        }

        public void OnRelease() => Releases++;
    }

    [Fact]
    public void RetainedGeometryCopiesTheMeshAndUsesTheCurrentOffsetAndTexture()
    {
        var renderer = new TestRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var input = new DrawingBehavior();
        var expectedVertices = input.Vertices.ToArray();
        var mesh = new RmlElementGeometry(input.Vertices, input.Indices, "?custom-texture");
        input.Vertices[0] = default;
        input.Indices[0] = 2;
        var behavior = new RetainedDrawingBehavior { Geometry = mesh };
        ui.RegisterElementInstancer("retained-mesh", _ => behavior);
        using var context = ui.CreateContext("retained-mesh", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><retained-mesh id="mesh" style="position:absolute;left:8px;top:6px;display:block;width:12px;height:14px;"/></body></rml>
            """).Show();

        context.Update().Render();
        var draw = Assert.Single(renderer.Draws);
        Assert.Equal(expectedVertices, draw.Vertices);
        Assert.Equal([0, 1, 2], draw.Indices);
        Assert.Equal(new Vector2(8, 6), draw.Translation);
        Assert.Equal((nuint)71, draw.Texture);

        document["mesh"].SetStyle("left", "11px");
        ui.ReleaseCompiledGeometry(renderer).ReleaseTextures(renderer);
        renderer.Draws.Clear();
        context.Update().Render();
        draw = Assert.Single(renderer.Draws);
        Assert.Equal(expectedVertices, draw.Vertices);
        Assert.Equal(new Vector2(11, 6), draw.Translation);
        Assert.Equal((nuint)71, draw.Texture);

        behavior.Geometry = new RmlElementGeometry(input.Vertices, input.Indices);
        renderer.Draws.Clear();
        context.Render();
        draw = Assert.Single(renderer.Draws);
        Assert.Equal(input.Vertices, draw.Vertices);
        Assert.Equal(input.Indices, draw.Indices);
        Assert.Equal((nuint)0, draw.Texture);

        behavior.Geometry = null;
        renderer.Draws.Clear();
        context.Render();
        Assert.Empty(renderer.Draws);
    }

    [Fact]
    public void RetainedGeometryRecoversAfterDetachedSubtreeAndRenderManagerCleanup()
    {
        var renderer = new TestRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var input = new DrawingBehavior();
        var behavior = new RetainedDrawingBehavior { Geometry = new(input.Vertices, input.Indices) };
        ui.RegisterElementInstancer("retained-mesh", _ => behavior);
        using var context = ui.CreateContext("retained-detach", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><div id="root"><div id="panel"><retained-mesh style="display:block;width:12px;height:14px;"/></div></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Single(renderer.Draws);

        ui.ReplaceElementInstancer("retained-mesh", _ => new Behavior());
        var root = document["root"];
        var detached = root.RemoveChild(document["panel"]);
        Assert.Equal(0, behavior.Releases);
        ui.ReleaseRenderManagers();
        renderer.Draws.Clear();
        context.Update().Render();
        Assert.Empty(renderer.Draws);

        var panel = root.AppendChild(detached);
        context.Update().Render();
        Assert.Equal(input.Vertices, Assert.Single(renderer.Draws).Vertices);

        root.RemoveChild(panel).ReleaseDetached();
        Assert.Equal(1, behavior.Releases);
        document.Close();
        context.Update();
        Assert.Equal(1, behavior.Releases);
    }

    [Fact]
    public void RetainedGeometryRejectsInvalidInputAndRecoversAfterTextureFailure()
    {
        var input = new DrawingBehavior();
        Assert.Throws<ArgumentException>(() => new RmlElementGeometry(input.Vertices, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlElementGeometry(input.Vertices, [0, 1, 3]));
        Assert.Throws<ArgumentException>(() => new RmlElementGeometry([new(new(float.NaN, 0), default)], [0, 0, 0]));

        var renderer = new TestRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var behavior = new RetainedDrawingBehavior { Geometry = new(input.Vertices, input.Indices, "?missing") };
        ui.RegisterElementInstancer("retained-mesh", _ => behavior);
        using var context = ui.CreateContext("retained-recovery", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><retained-mesh style="display:block;width:12px;height:14px;"/></body></rml>
            """).Show();
        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Empty(renderer.Draws);

        behavior.Geometry = new RmlElementGeometry(input.Vertices, input.Indices);
        context.Render();
        Assert.Equal(input.Vertices, Assert.Single(renderer.Draws).Vertices);
    }

    [Fact]
    public void CustomGeometryUsesNativeElementOffsetAndTextureAndRejectsBadMeshes()
    {
        var renderer = new TestRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var drawing = new DrawingBehavior();
        ui.RegisterElementInstancer("custom-draw", _ => drawing);
        using var context = ui.CreateContext("custom-geometry", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><custom-draw id="draw" style="position:absolute;left:8px;top:6px;display:block;width:12px;height:14px;"/></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(new Vector2(12, 14), drawing.RenderSize);
        var draw = Assert.Single(renderer.Draws);
        Assert.Equal(drawing.Vertices, draw.Vertices);
        Assert.Equal(drawing.Indices, draw.Indices);
        Assert.Equal(new Vector2(8, 6), draw.Translation);
        Assert.Equal((nuint)0, draw.Texture);

        drawing.Texture = "?custom-texture";
        renderer.Draws.Clear();
        context.Render();
        Assert.Equal((nuint)71, Assert.Single(renderer.Draws).Texture);

        drawing.Indices = [0, 1, 3];
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Render());
        drawing.Indices = [0, 1, 2];
        drawing.Texture = "?missing";
        Assert.Throws<RmlException>(() => context.Render());
        drawing.Texture = null;
        drawing.Vertices[0] = new(new(float.NaN, 0), new(255, 0, 0));
        Assert.Throws<ArgumentException>(() => context.Render());
        drawing.Vertices[0] = new(new(0, 0), new(255, 0, 0));
        renderer.Draws.Clear();
        context.Render();
        Assert.Single(renderer.Draws);
    }

    [Fact]
    public void ShutdownReleasesAttachedAndDetachedElementsAndSurfacesReleaseErrors()
    {
        using var ui = RmlUi.Create();
        var instances = new List<Behavior>();
        var exception = new InvalidOperationException("release failure");
        ui.RegisterElementInstancer("custom-gauge", _ =>
        {
            var instance = new Behavior();
            instances.Add(instance);
            return instance;
        });
        using var context = ui.CreateContext("release-custom-elements", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><custom-gauge id='first'/></body></rml>");
        var detached = document.CreateElement("custom-gauge");
        Assert.Equal(2, instances.Count);
        instances[1].ReleaseAction = () => throw exception;
        Assert.Same(exception, Assert.Throws<InvalidOperationException>(detached.ReleaseDetached));
        Assert.Equal(1, instances[1].Releases);
        document.CreateElement("custom-gauge");
        Assert.Equal(3, instances.Count);
        ui.Dispose();
        Assert.All(instances, instance => Assert.Equal(1, instance.Releases));
    }

    [Fact]
    public void FactoryRejectionAndCallbackFailureRecoverWithoutReentry()
    {
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("reject", _ => null);
        var expected = new InvalidOperationException("factory failure");
        ui.RegisterElementInstancer("throw", _ => throw expected);
        var handler = new Behavior { Intrinsic = new(new Vector2(float.NaN, 1)) };
        ui.RegisterElementInstancer("invalid-size", _ => handler);
        ui.RegisterElementInstancer("reenter", _ =>
        {
            ui.HasElementInstancer("input");
            return new Behavior();
        });
        using var context = ui.CreateContext("custom-element-errors", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        Assert.Throws<RmlException>(() => root.InstanceElement("reject", "reject"));
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => root.InstanceElement("throw", "throw")));
        Assert.Throws<InvalidOperationException>(() => root.InstanceElement("reenter", "reenter"));
        var element = root.InstanceElement("invalid-size", "invalid-size");
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TryGetIntrinsicDimensions(out _, out _));
        handler.Intrinsic = new(new Vector2(40, 20), 2);
        Assert.True(element.TryGetIntrinsicDimensions(out var size, out var ratio));
        Assert.Equal(new Vector2(40, 20), size);
        Assert.Equal(2f, ratio);
        element.ReleaseDetached();
        Assert.Equal(1, handler.Releases);
    }
}
