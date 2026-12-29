namespace RmlUiSharp.Tests;

public sealed class ConvolutionFilterTests
{
    [Fact]
    public void SumUsesTheOwnedAsymmetricKernelAndTransparentEdges()
    {
        float[] weights = [0.5f, 1f, 0f];
        var filter = new RmlConvolutionFilter((1, 0), weights);
        weights[1] = 0;
        byte[] source = [10, 40, 100];
        byte[] destination = [255, 255, 255];

        filter.Run(source, (3, 1), RmlGlyphBitmapFormat.A8, destination, (3, 1), 3, RmlGlyphBitmapFormat.A8);

        Assert.Equal<byte>([10, 45, 120], destination);
        Assert.Equal<byte>([10, 40, 100], source);
    }

    [Fact]
    public void DilationUsesTheSourceOffsetAndWritesOnlyStridedDestinationAlpha()
    {
        var filter = new RmlConvolutionFilter(1, [0f, 0f, 0f, 0f, 0.5f, 1f, 0f, 0f, 0f], RmlConvolutionOperation.Dilation);
        byte[] source = [1, 2, 3, 20, 4, 5, 6, 200, 7, 8, 9, 40, 10, 11, 12, 90];
        var destination = new byte[20]; // Four padding bytes follow the first row only.
        Array.Fill(destination, (byte)0xab);
        var expected = destination.ToArray();
        (expected[3], expected[7], expected[15], expected[19]) = (20, 200, 40, 90);

        filter.Run(source, (2, 2), RmlGlyphBitmapFormat.Rgba8, destination, (2, 2), 12,
            RmlGlyphBitmapFormat.Rgba8, sourceOffset: (1, 0));

        Assert.Equal(expected, destination);
    }

    [Fact]
    public void LargeWeightsSaturateOnlyNonTransparentSamples()
    {
        var filter = new RmlConvolutionFilter(0, [float.MaxValue]);
        var destination = new byte[3];

        filter.Run([0, 1, 128], (3, 1), RmlGlyphBitmapFormat.A8, destination, (3, 1), 3, RmlGlyphBitmapFormat.A8);

        Assert.Equal<byte>([0, 255, 255], destination);
    }

    [Fact]
    public void RgbaToAlphaUsesTheSignedNegativeSourceOffset()
    {
        var filter = new RmlConvolutionFilter(0, [1f]);
        byte[] source = [1, 2, 3, 10, 4, 5, 6, 20, 7, 8, 9, 30];
        var destination = new byte[3];

        filter.Run(source, (3, 1), RmlGlyphBitmapFormat.Rgba8, destination, (3, 1), 3,
            RmlGlyphBitmapFormat.A8, sourceOffset: (-1, 0));

        Assert.Equal<byte>([20, 30, 0], destination);
    }

    [Fact]
    public void InvalidBuffersKernelsAndOffsetsFailBeforeWriting()
    {
        const RmlGlyphBitmapFormat format = RmlGlyphBitmapFormat.A8;
        var filter = new RmlConvolutionFilter(0, [1f]);
        byte[] source = [10, 20];
        byte[] destination = [77, 77];

        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlConvolutionFilter(int.MaxValue, [1f]));
        Assert.Throws<ArgumentException>(() => new RmlConvolutionFilter(0, [-1f]));
        Assert.Throws<ArgumentException>(() => new RmlConvolutionFilter(0, [float.NaN]));
        Assert.Throws<ArgumentException>(() => new RmlConvolutionFilter((1, 0), [1f]));
        Assert.Throws<ArgumentException>(() => filter.Run(source, (2, 1), format, source, (2, 1), 2, format));
        Assert.Throws<RmlException>(() => filter.Run(source, (3, 1), format, destination, (2, 1), 2, format));
        Assert.Throws<RmlException>(() => filter.Run(source, (2, 1), format, destination, (3, 1), 3, format));
        Assert.Throws<RmlException>(() => filter.Run(source, (2, 1), format, destination, (2, 1), 1, format));
        Assert.Throws<RmlException>(() => filter.Run(source, (2, 1), format, destination, (2, 1), 2, format, (int.MinValue, 0)));
        Assert.Equal<byte>([77, 77], destination);
        Assert.Equal<byte>([10, 20], source);
    }
}
