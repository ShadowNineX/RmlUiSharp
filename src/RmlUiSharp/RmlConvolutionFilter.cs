using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Specifies how to combine weighted alpha samples in a convolution kernel.</summary>
public enum RmlConvolutionOperation
{
    /// <summary>Add the weighted samples.</summary>
    Sum,
    /// <summary>Use the largest weighted sample.</summary>
    Dilation
}

/// <summary>An owned convolution kernel that uses RmlUi's native alpha filter.</summary>
/// <remarks>No UI session is needed. The coefficients are immutable and can be reused with separate image buffers.</remarks>
public sealed class RmlConvolutionFilter
{
    private readonly float[] _kernel;

    /// <summary>Gets the kernel radius on each axis.</summary>
    public (int X, int Y) Radius { get; }

    /// <summary>Gets the operation used to combine alpha samples.</summary>
    public RmlConvolutionOperation Operation { get; }

    /// <summary>Copies the row-major coefficients for a square kernel.</summary>
    /// <param name="radius">The number of coefficients on either side of the center.</param>
    /// <param name="coefficients">Finite, nonnegative coefficients.</param>
    /// <param name="operation">How to combine the weighted samples.</param>
    public RmlConvolutionFilter(int radius, ReadOnlySpan<float> coefficients, RmlConvolutionOperation operation = RmlConvolutionOperation.Sum)
        : this((radius, radius), coefficients, operation) { }

    /// <summary>Copies the row-major coefficients for a rectangular kernel.</summary>
    /// <param name="radius">The horizontal and vertical radii. Each kernel dimension is twice its radius plus one.</param>
    /// <param name="coefficients">Finite, nonnegative coefficients.</param>
    /// <param name="operation">How to combine the weighted samples.</param>
    public RmlConvolutionFilter((int X, int Y) radius, ReadOnlySpan<float> coefficients,
        RmlConvolutionOperation operation = RmlConvolutionOperation.Sum)
    {
        long width = 2L * radius.X + 1;
        long height = 2L * radius.Y + 1;
        if (radius.X < 0 || radius.Y < 0 || width > int.MaxValue || height > int.MaxValue || width * height > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (coefficients.Length != width * height)
            throw new ArgumentException("Supply one coefficient for each kernel position.", nameof(coefficients));
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));

        _kernel = coefficients.ToArray();
        foreach (var coefficient in _kernel)
            if (!float.IsFinite(coefficient) || coefficient < 0f)
                throw new ArgumentException("Convolution coefficients must be finite and nonnegative.", nameof(coefficients));

        Radius = radius;
        Operation = operation;
    }

    /// <summary>Filters the source alpha into the destination, preserving destination RGB and row padding.</summary>
    /// <param name="source">Tightly packed A8 or RGBA8 pixels. Source RGB is ignored.</param>
    /// <param name="sourceSize">Source width and height in pixels.</param>
    /// <param name="sourceFormat">Source pixel format.</param>
    /// <param name="destination">Destination pixels with the specified row stride.</param>
    /// <param name="destinationSize">Destination width and height in pixels.</param>
    /// <param name="destinationStride">Byte distance between the starts of consecutive destination rows.</param>
    /// <param name="destinationFormat">Destination pixel format.</param>
    /// <param name="sourceOffset">Source origin in destination pixel coordinates.</param>
    /// <remarks>Samples outside the source count as transparent. Source and destination buffers must be disjoint.</remarks>
    /// <exception cref="ArgumentException">The buffers overlap.</exception>
    /// <exception cref="RmlException">A buffer, format, stride, or coordinate is outside the native filter's range.</exception>
    public void Run(scoped ReadOnlySpan<byte> source, (int Width, int Height) sourceSize, RmlGlyphBitmapFormat sourceFormat,
        scoped Span<byte> destination, (int Width, int Height) destinationSize, int destinationStride,
        RmlGlyphBitmapFormat destinationFormat, (int X, int Y) sourceOffset = default)
    {
        if (source.Overlaps(destination))
            throw new ArgumentException("The source and destination image buffers must not overlap.", nameof(destination));
        if (Native.RunConvolutionFilter(_kernel, (nuint)_kernel.Length, Radius.X, Radius.Y, (int)Operation,
                source, (nuint)source.Length, sourceSize.Width, sourceSize.Height, (int)sourceFormat,
                destination, (nuint)destination.Length, destinationSize.Width, destinationSize.Height,
                destinationStride, (int)destinationFormat, sourceOffset.X, sourceOffset.Y) < 0)
            throw new RmlException(Native.ReadOutput());
    }
}
