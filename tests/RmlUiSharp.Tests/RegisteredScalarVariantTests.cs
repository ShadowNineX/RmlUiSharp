using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredScalarVariantTests
{
    [Fact]
    public void PreservesExactIntegerVariantsAndChecksSignedAndUnsignedBounds()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("integer-variants", 100, 50);
        using var model = context.CreateDataModel("model");
        CheckScalar(model, "signed", 0L, new[]
        {
            ((object)"9223372036854775807", long.MaxValue),
            ((object)long.MinValue, long.MinValue),
            ((object)(sbyte)-128, -128L)
        }, 9223372036854775808UL, Math.ScaleB(1d, 63), "9223372036854775808", "17 trailing", 1.5d);
        CheckScalar(model, "unsigned", 0UL, new[]
        {
            ((object)"18446744073709551615", ulong.MaxValue),
            ((object)9007199254740993L, 9007199254740993UL)
        }, -1L, "-1", Math.ScaleB(1d, 64), "18446744073709551616");
        CheckScalar(model, "small_unsigned", 0U, new[]
        {
            ((object)"4294967295", uint.MaxValue),
            ((object)12L, 12U)
        }, -1L, 4294967296UL, "4294967296");
        Assert.Equal(typeof(ulong), context.GetRegisteredScalarDefinition<Scalar<ulong>>()?.Representation);
    }

    [Fact]
    public void ConvertsFiniteFloatingInputsAndRejectsOverflowAndTrailingText()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("floating-variants", 100, 50);
        using var model = context.CreateDataModel("model");
        CheckScalar(model, "single", 0f, new[] { ((object)"1.25e1", 12.5f), (0.25d, 0.25f) },
            "1,25", " 12", "12 ", "12junk", "1e90", double.NaN, double.MaxValue);
        CheckScalar(model, "precise", 0d, new[] { ((object)"-1.25e100", -1.25e100), (1.25f, 1.25d) },
            "1e309", "NaN", "6junk", double.PositiveInfinity);

        model.BindScalar("invalid_encoder", () => new Scalar<double>(double.NaN));
        Assert.False(model.Variable("invalid_encoder").TryGetValue(out _));
    }

    [Fact]
    public void RejectedEncoderValuesStayEmptyInNativeExpressions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-encoding", 100, 50);
        var current = double.NaN;
        using var model = context.CreateDataModel("model")
            .RegisterScalar<Scalar<double>, double>(static value => value.Value)
            .BindScalar("quantity", () => new Scalar<double>(current))
            .RegisterTransform("describe", values => values[0] is null ? "empty" : "value");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="status">{{quantity | describe}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("empty", document["status"].TextContent);
        current = 6d;
        model.DirtyVariable("quantity");
        context.Update();
        Assert.Equal("value", document["status"].TextContent);
    }

    [Fact]
    public void BooleanAndTextAssignmentsRejectNonfiniteNumericInputs()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nonfinite-coercions", 100, 50);
        using var model = context.CreateDataModel("model");
        CheckScalar(model, "flag", false, new[] { ((object)true, true) }, double.NaN, float.PositiveInfinity);
        CheckScalar(model, "text", "before", new[] { ((object)"after", "after") }, double.NegativeInfinity, float.NaN);
    }

    [Fact]
    public void VectorsAndColorsRoundTripTheirExactVariants()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("vector-variants", 100, 50);
        using var model = context.CreateDataModel("model");
        CheckScalar(model, "vector2", Vector2.Zero, new[] { ((object)new Vector2(1, 2), new Vector2(1, 2)) },
            new Vector3(1, 2, 0), new Vector2(float.NaN, 0), "1,2");
        CheckScalar(model, "vector3", Vector3.Zero, new[] { ((object)new Vector3(1, 2, 3), new Vector3(1, 2, 3)) },
            new Vector3(1, 2, float.PositiveInfinity), new Vector2(1, 2));
        CheckScalar(model, "vector4", Vector4.Zero, new[] { ((object)new Vector4(1, 2, 3, 4), new Vector4(1, 2, 3, 4)) },
            new Vector4(1, 2, 3, float.NaN));
        var color = new RmlColor(1, 2, 3, 4);
        CheckScalar(model, "color", default(RmlColor), new[] { ((object)color, color) },
            new RmlColorF(1, 2, 3, 4), "#112233");
        var hdr = new RmlColorF(1, 2, 3, 4);
        CheckScalar(model, "colorf", default(RmlColorF), new[] { ((object)hdr, hdr) },
            color, new RmlColorF(1, 2, float.NaN, 4));
    }

    private readonly record struct Scalar<T>(T Value);

    private static void CheckScalar<T>(RmlDataModel model, string name, T initial,
        (object Value, T Expected)[] accepted, params object[] rejected)
    {
        var current = new Scalar<T>(initial);
        model.RegisterScalar<Scalar<T>, T>(static value => value.Value, static (T value, out Scalar<T> result) =>
        {
            result = new(value);
            return true;
        }).BindScalar(name, () => current, value => current = value);
        var variable = model.Variable(name);
        Assert.True(variable.TryGetValue(out var first));
        Assert.Equal(initial, Assert.IsType<T>(first));
        foreach (var (value, expected) in accepted)
        {
            Assert.True(variable.TrySetValue(value));
            Assert.Equal(expected, current.Value);
            Assert.True(variable.TryGetValue(out var actual));
            Assert.Equal(expected, Assert.IsType<T>(actual));
        }
        var before = current;
        foreach (var value in rejected)
        {
            Assert.False(variable.TrySetValue(value));
            Assert.Equal(before, current);
        }
    }
}
