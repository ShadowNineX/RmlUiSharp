using Vortice.Vulkan;
using LayerImage = RmlUiSharp.Vulkan.VulkanFrame.LayerImage;

namespace RmlUiSharp.Vulkan;

public sealed partial class VulkanRenderer : IRmlRendererRetirementState
{
    internal readonly record struct LayerFilter(FilterOp Op, RmlFilterParameters Parameters, LayerImage? Mask = null);

    internal VkFormat LayerStencilFormat { get; }
    internal VkRenderPass LayerClearPass { get; private set; }
    internal VkRenderPass LayerLoadPass { get; private set; }
    internal PipelineGroup LayerPipelines { get; private set; } = new();
    internal Dictionary<nuint, LayerImage> SavedTextures { get; } = [];
    internal Dictionary<nuint, LayerFilter> Filters { get; } = [];
    private nuint _nextFilter;

    internal void EnsureLayerPipelines()
    {
        if (!LayerClearPass.IsNull) return;
        try
        {
            LayerClearPass = CreateLayerPass(clear: true);
            LayerLoadPass = CreateLayerPass(clear: false);
            LayerPipelines.Initialize(this, LayerClearPass, 0, VkSampleCountFlags.Count1, true);
        }
        catch
        {
            DestroyLayerPipelines();
            LayerPipelines = new();
            throw;
        }
    }

    private void DestroyLayerPipelines()
    {
        LayerPipelines.Destroy(Api);
        Api.vkDestroyRenderPass(LayerClearPass);
        Api.vkDestroyRenderPass(LayerLoadPass);
        LayerClearPass = LayerLoadPass = default;
    }

    private void DisposeLayerResources()
    {
        DestroyLayerPipelines();
        foreach (var image in SavedTextures.Values) image.Dispose();
        foreach (var filter in Filters.Values) filter.Mask?.Dispose();
        SavedTextures.Clear();
        Filters.Clear();
    }

    bool IRmlRendererRetirementState.IsReadyToRetire => Active is null;

    private VulkanFrame GetActiveFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Active ?? throw new InvalidOperationException("Layer operations require an active VulkanFrame.Prepare callback.");
    }

    /// <inheritdoc />
    public nuint PushLayer() => GetActiveFrame().Push();

    /// <inheritdoc />
    public void PopLayer() => GetActiveFrame().Pop();

    /// <inheritdoc />
    public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters) =>
        GetActiveFrame().Composite(source, destination, blendMode, filters, _clip, _clipMaskEnabled);

    /// <inheritdoc />
    public nuint SaveLayerAsTexture()
    {
        var frame = GetActiveFrame();
        if (_clip is null) return 0;
        var id = checked(++_next);
        if (frame.Save(id, _clip) is not { } image) return 0;
        SavedTextures.Add(id, image);
        return id;
    }

    /// <inheritdoc />
    public nuint SaveLayerAsMaskImage()
    {
        var frame = GetActiveFrame();
        var id = checked(++_nextFilter);
        if (frame.Save(id, null) is not { } mask) return 0;
        Filters.Add(id, new(FilterOp.Mask, default, mask));
        return id;
    }

    /// <inheritdoc />
    public nuint CompileFilter(string name, RmlFilterParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var op = LayerEffects.Parse(name, parameters);
        if (op == FilterOp.Copy) return 0;
        var id = checked(++_nextFilter);
        Filters.Add(id, new(op, parameters));
        return id;
    }

    /// <inheritdoc />
    public void ReleaseFilter(nuint filter)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Filters.Remove(filter, out var item)) item.Mask?.Dispose();
    }
}
