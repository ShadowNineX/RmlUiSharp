using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace RmlUiSharp.Direct3D12;

public sealed partial class Direct3D12Renderer
{
    private sealed class Layer(ID3D12Resource resource, ID3D12DescriptorHeap heap) : IDisposable
    {
        public readonly ID3D12Resource Resource = resource;
        public readonly ID3D12DescriptorHeap Heap = heap;
        public ResourceStates State = ResourceStates.RenderTarget;
        public CpuDescriptorHandle Rtv => Heap.GetCPUDescriptorHandleForHeapStart();
        public void Dispose() { Heap.Dispose(); Resource.Dispose(); }
    }

    private sealed record Filter(FilterOp Operation, RmlFilterParameters Parameters, nuint Mask = 0);
    private readonly bool layerEnabled;
    private readonly List<Layer> layerStack = [];
    private readonly List<Layer> freeLayers = [];
    private readonly Dictionary<nuint, Filter> filters = [];
    private nuint nextFilter = 1;
    private CpuDescriptorHandle hostRtv;
    private ID3D12RootSignature? layerRoot;
    private ID3D12PipelineState? layerReplace, layerBlend, layerStencilReplace, layerStencilBlend, layerHostBlend;

    /// <summary>Creates a renderer with opt-in GPU layers and filters.</summary>
    /// <param name="device">The host device.</param>
    /// <param name="renderTargetFormat">The host render target format.</param>
    /// <param name="stencilFormat">Optional single-sample stencil format.</param>
    /// <param name="sampleCount">Sample count of the host render target.</param>
    /// <param name="textureLoader">Optional premultiplied RGBA texture decoder.</param>
    /// <returns>A layer-enabled renderer.</returns>
    /// <remarks>Intermediate layers use single-sample RGBA8. An optional host stencil view must also be single-sample.</remarks>
    public static Direct3D12Renderer CreateWithLayers(ID3D12Device device, Format renderTargetFormat, Format stencilFormat = Format.Unknown,
        uint sampleCount = 1, Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader = null) =>
        new(device, renderTargetFormat, sampleCount, textureLoader, stencilFormat, true);

    private void InitializeLayerPipelines(Format hostFormat, uint sampleCount)
    {
        var sampler = new StaticSamplerDescription(ShaderVisibility.Pixel, 0, 0)
        {
            Filter = Vortice.Direct3D12.Filter.MinMagMipLinear, AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Clamp, AddressW = TextureAddressMode.Clamp,
            ComparisonFunction = ComparisonFunction.Never, MaxLOD = float.MaxValue
        };
        layerRoot = device.CreateRootSignature(new RootSignatureDescription1
        {
            Flags = RootSignatureFlags.AllowInputAssemblerInputLayout,
            Parameters = [new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.Pixel),
                new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 0)), ShaderVisibility.Pixel)],
            StaticSamplers = [sampler]
        });
        try
        {
            var desc = new GraphicsPipelineStateDescription
            {
                RootSignature = layerRoot,
                VertexShader = Compiler.Compile(LayerShader, "VS", "layer.hlsl", "vs_5_0", ShaderFlags.None, EffectFlags.None),
                PixelShader = Compiler.Compile(LayerShader, "PS", "layer.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None),
                BlendState = BlendDescription.Opaque,
                RasterizerState = new RasterizerDescription(CullMode.None, FillMode.Solid),
                DepthStencilState = DepthStencilDescription.None,
                DepthStencilFormat = stencilFormat,
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [Format.R8G8B8A8_UNorm],
                SampleMask = uint.MaxValue,
                SampleDescription = new SampleDescription(1, 0)
            };
            layerReplace = device.CreateGraphicsPipelineState(desc);
            desc.BlendState = new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha);
            layerBlend = device.CreateGraphicsPipelineState(desc);
            if (stencilFormat != Format.Unknown)
            {
                desc.DepthStencilState = StencilState(ComparisonFunction.Equal, StencilOperation.Keep, 0);
                layerStencilBlend = device.CreateGraphicsPipelineState(desc);
                desc.BlendState = BlendDescription.Opaque;
                layerStencilReplace = device.CreateGraphicsPipelineState(desc);
            }
            desc.DepthStencilState = DepthStencilDescription.None;
            desc.DepthStencilFormat = Format.Unknown;
            desc.BlendState = new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha);
            desc.RenderTargetFormats = [hostFormat];
            desc.SampleDescription = new SampleDescription(sampleCount, 0);
            layerHostBlend = device.CreateGraphicsPipelineState(desc);
        }
        catch { DisposeLayerPipelines(); throw; }
    }

    private void DisposeLayerPipelines()
    {
        layerHostBlend?.Dispose(); layerStencilReplace?.Dispose(); layerStencilBlend?.Dispose();
        layerBlend?.Dispose(); layerReplace?.Dispose(); layerRoot?.Dispose();
    }

    /// <summary>Begins a frame rendered into an isolated layer and composited to the supplied host RTV at end of frame.</summary>
    /// <param name="commandList">Open host graphics command list.</param>
    /// <param name="targetWidth">Target width in pixels.</param>
    /// <param name="targetHeight">Target height in pixels.</param>
    /// <param name="signalValue">Fence value the host will signal after submission.</param>
    /// <param name="completedValue">Latest completed fence value.</param>
    /// <param name="renderTargetView">Host RTV already in render-target state.</param>
    /// <param name="stencilView">Optional writable single-sample DSV matching the configured stencil format.</param>
    public void BeginLayerFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue,
        CpuDescriptorHandle renderTargetView, CpuDescriptorHandle? stencilView = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!layerEnabled) throw new InvalidOperationException("Create the renderer with CreateWithLayers.");
        if (renderTargetView.Ptr == 0) throw new ArgumentException("A host render target view is required.", nameof(renderTargetView));
        ValidateFrame(commandList, targetWidth, targetHeight, signalValue, completedValue, stencilView);
        if (targetWidth > 16384 || targetHeight > 16384) throw new ArgumentOutOfRangeException(nameof(targetWidth), "Layer dimensions exceed the Direct3D 12 texture limit.");
        var rootLayer = CreateLayer(targetWidth, targetHeight);
        var previousFence = lastFence;
        bool retained = false;
        try
        {
            layerStack.EnsureCapacity(1);
            retired.EnsureCapacity(retired.Count + 1);
            BeginFrameCore(commandList, targetWidth, targetHeight, signalValue, completedValue, stencilView);
            hostRtv = renderTargetView;
            retired.Add((currentFence, rootLayer)); retained = true;
            layerStack.Add(rootLayer);
            commands!.ClearRenderTargetView(rootLayer.Rtv, new Color4(0, 0, 0, 0));
            BindLayer(rootLayer);
        }
        catch
        {
            commands = null; lastFence = previousFence; layerStack.Clear(); freeLayers.Clear();
            if (retained) retired.RemoveAt(retired.Count - 1);
            rootLayer.Dispose();
            throw;
        }
    }

    private Layer CreateLayer(uint layerWidth, uint layerHeight)
    {
        var resource = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, layerWidth, layerHeight, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget), ResourceStates.RenderTarget);
        try
        {
            var heap = device.CreateDescriptorHeap(new DescriptorHeapDescription { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
            try
            {
                device.CreateRenderTargetView(resource, null, heap.GetCPUDescriptorHandleForHeapStart());
                return new Layer(resource, heap);
            }
            catch { heap.Dispose(); throw; }
        }
        catch { resource.Dispose(); throw; }
    }

    private Layer NewLayer()
    {
        Layer layer;
        if (freeLayers.Count > 0)
        {
            layer = freeLayers[^1];
            freeLayers.RemoveAt(freeLayers.Count - 1);
            Transition(layer, ResourceStates.RenderTarget);
        }
        else
        {
            layer = CreateLayer(width, height);
            try { retired.Add((currentFence, layer)); }
            catch { layer.Dispose(); throw; }
        }
        commands!.ClearRenderTargetView(layer.Rtv, new Color4(0, 0, 0, 0));
        return layer;
    }

    private void Transition(Layer layer, ResourceStates state)
    {
        if (layer.State == state) return;
        commands!.ResourceBarrierTransition(layer.Resource, layer.State, state);
        layer.State = state;
    }

    private void BindLayer(Layer layer)
    {
        Transition(layer, ResourceStates.RenderTarget);
        if (stencilFormat == Format.Unknown) commands!.OMSetRenderTargets(layer.Rtv);
        else commands!.OMSetRenderTargets(layer.Rtv, stencilView);
    }

    private void RequireLayerFrame()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!layerEnabled || commands is null || layerStack.Count == 0) throw new InvalidOperationException("BeginLayerFrame must precede layer operations.");
    }

    /// <inheritdoc />
    public nuint PushLayer()
    {
        RequireLayerFrame();
        var layer = NewLayer(); layerStack.Add(layer); BindLayer(layer);
        return (nuint)(layerStack.Count - 1);
    }

    /// <inheritdoc />
    public void PopLayer()
    {
        RequireLayerFrame();
        if (layerStack.Count == 1) throw new InvalidOperationException("There is no layer to pop.");
        var popped = layerStack[^1];
        layerStack.RemoveAt(layerStack.Count - 1);
        BindLayer(layerStack[^1]);
        freeLayers.Add(popped);
    }

    private Layer GetLayer(nuint handle)
    {
        if (handle >= (nuint)layerStack.Count) throw new ArgumentOutOfRangeException(nameof(handle));
        return layerStack[(int)handle];
    }

    private Texture Snapshot(Layer source, int x, int y, int w, int h)
    {
        var texture = CreateTexture([], w, h);
        try
        {
            texture.Pixels = null;
            Transition(source, ResourceStates.CopySource);
            commands!.CopyTextureRegion(new TextureCopyLocation(texture.Resource, 0), 0, 0, 0,
                new TextureCopyLocation(source.Resource, 0), new Box(x, y, 0, x + w, y + h, 1));
            commands.ResourceBarrierTransition(texture.Resource, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
            texture.LastUse = currentFence;
            return texture;
        }
        catch { texture.Dispose(); throw; }
    }

    private nuint StoreTexture(Texture texture)
    {
        if (nextHandle == 0) { texture.Dispose(); throw new InvalidOperationException("Texture handles exhausted."); }
        var handle = nextHandle++;
        try { textures.Add(handle, texture); return handle; }
        catch { texture.Dispose(); throw; }
    }

    /// <inheritdoc />
    public nuint SaveLayerAsTexture()
    {
        RequireLayerFrame();
        if (scissor is not { Width: > 0, Height: > 0 } c || c.X < 0 || c.Y < 0 ||
            (long)c.X + c.Width > width || (long)c.Y + c.Height > height) return 0;
        var result = StoreTexture(Snapshot(layerStack[^1], c.X, c.Y, c.Width, c.Height));
        BindLayer(layerStack[^1]); return result;
    }

    /// <inheritdoc />
    public nuint SaveLayerAsMaskImage()
    {
        RequireLayerFrame();
        var texture = StoreTexture(Snapshot(layerStack[^1], 0, 0, (int)width, (int)height));
        try { var result = StoreFilter(new Filter(FilterOp.Mask, default, texture)); BindLayer(layerStack[^1]); return result; }
        catch { ReleaseTexture(texture); throw; }
    }

    private nuint StoreFilter(Filter filter)
    {
        if (nextFilter == 0) throw new InvalidOperationException("Filter handles exhausted.");
        var handle = nextFilter++; filters.Add(handle, filter); return handle;
    }

    /// <inheritdoc />
    public nuint CompileFilter(string name, RmlFilterParameters parameters)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        if (!layerEnabled) return 0;
        var op = LayerEffects.Parse(name, parameters);
        return op == FilterOp.Copy ? 0 : StoreFilter(new Filter(op, parameters));
    }

    /// <inheritdoc />
    public void ReleaseFilter(nuint filter)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (filters.Remove(filter, out var item) && item.Mask != 0) ReleaseTexture(item.Mask);
    }

    /// <inheritdoc />
    public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filterHandles)
    {
        RequireLayerFrame();
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        var src = GetLayer(source);
        var dst = GetLayer(destination);
        foreach (var handle in filterHandles)
        {
            if (!filters.TryGetValue(handle, out var filter)) throw new ArgumentException("Unknown filter handle.", nameof(filterHandles));
            if (filter.Mask != 0 && !textures.ContainsKey(filter.Mask)) throw new ArgumentException("The filter mask was released.", nameof(filterHandles));
        }
        if (clipEnabled && !maskInitialized) throw new InvalidOperationException("Set a clip mask before drawing.");
        var bounds = LayerBounds();
        if (bounds.Z <= bounds.X || bounds.W <= bounds.Y) return;

        var temporary = new HashSet<Layer>();
        Layer Acquire() { var layer = NewLayer(); temporary.Add(layer); return layer; }
        void Release(Layer? layer)
        {
            if (layer is not null && temporary.Remove(layer)) freeLayers.Add(layer);
        }
        try
        {
            ID3D12Resource current;
            Layer? currentTemporary = null;
            if (ReferenceEquals(src, dst))
            {
                currentTemporary = Acquire();
                Transition(src, ResourceStates.CopySource);
                Transition(currentTemporary, ResourceStates.CopyDest);
                commands!.CopyResource(currentTemporary.Resource, src.Resource);
                Transition(currentTemporary, ResourceStates.PixelShaderResource);
                current = currentTemporary.Resource;
            }
            else
            {
                Transition(src, ResourceStates.PixelShaderResource);
                current = src.Resource;
            }
            foreach (var handle in filterHandles)
            {
                var filter = filters[handle];
                if (filter.Operation is FilterOp.BlurX or FilterOp.DropShadow)
                {
                    var horizontal = Acquire();
                    DrawLayerPass(current, current, horizontal, FilterOp.BlurX, filter.Parameters, RmlBlendMode.Replace, false, false);
                    Transition(horizontal, ResourceStates.PixelShaderResource);
                    var vertical = Acquire();
                    DrawLayerPass(horizontal.Resource, horizontal.Resource, vertical, FilterOp.BlurY, filter.Parameters, RmlBlendMode.Replace, false, false);
                    Transition(vertical, ResourceStates.PixelShaderResource);
                    Release(horizontal);
                    if (filter.Operation == FilterOp.BlurX)
                    {
                        Release(currentTemporary);
                        currentTemporary = vertical;
                        current = vertical.Resource;
                    }
                    else
                    {
                        var shadow = Acquire();
                        DrawLayerPass(current, vertical.Resource, shadow, FilterOp.DropShadow, filter.Parameters, RmlBlendMode.Replace, false, false);
                        Transition(shadow, ResourceStates.PixelShaderResource);
                        Release(currentTemporary);
                        Release(vertical);
                        currentTemporary = shadow;
                        current = shadow.Resource;
                    }
                }
                else
                {
                    var output = Acquire();
                    var auxiliary = filter.Mask == 0 ? current : ResolveTexture(filter.Mask).Resource;
                    if (filter.Mask != 0) ResolveTexture(filter.Mask).LastUse = currentFence;
                    DrawLayerPass(current, auxiliary, output, filter.Operation, filter.Parameters, RmlBlendMode.Replace, false, false);
                    Transition(output, ResourceStates.PixelShaderResource);
                    Release(currentTemporary);
                    currentTemporary = output;
                    current = output.Resource;
                }
            }
            DrawLayerPass(current, current, dst, FilterOp.Copy, default, blendMode, true, false);
        }
        finally
        {
            foreach (var layer in temporary) freeLayers.Add(layer);
            BindLayer(layerStack[^1]);
        }
    }

    private void DrawLayerPass(ID3D12Resource source, ID3D12Resource auxiliary, Layer? destination, FilterOp op,
        RmlFilterParameters parameters, RmlBlendMode mode, bool clip, bool host)
    {
        var list = commands!;
        bool stencil = clip && clipEnabled;
        if (stencil && !maskInitialized) throw new InvalidOperationException("Set a clip mask before drawing.");
        var rect = clip ? LayerBounds() : new Vector4(0, 0, width, height);
        if (rect.Z <= rect.X || rect.W <= rect.Y) return;
        if (host) list.OMSetRenderTargets(hostRtv);
        else BindLayer(destination!);
        var heap = device.CreateDescriptorHeap(new DescriptorHeapDescription
        {
            Type = DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
            DescriptorCount = 2, Flags = DescriptorHeapFlags.ShaderVisible
        });
        try
        {
            var first = heap.GetCPUDescriptorHandleForHeapStart();
            var increment = checked((int)device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView));
            device.CreateShaderResourceView(source, null, first);
            device.CreateShaderResourceView(auxiliary, null, first + increment);
            retired.Add((currentFence, heap));
        }
        catch { heap.Dispose(); throw; }
        var (control, color) = LayerEffects.Constants(op, parameters);
        var bounds = clip || op != FilterOp.Copy ? LayerBounds() : new Vector4(0, 0, width, height);
        Vector4[] values = [control, color, bounds];
        var constants = Upload(MemoryMarshal.AsBytes(values.AsSpan()), 256);
        var selected = host ? layerHostBlend! : (stencil, mode) switch
        {
            (true, RmlBlendMode.Blend) => layerStencilBlend!,
            (true, _) => layerStencilReplace!,
            (false, RmlBlendMode.Blend) => layerBlend!,
            _ => layerReplace!
        };
        list.SetPipelineState(selected);
        if (stencil) list.OMSetStencilRef(stencilReference);
        list.SetGraphicsRootSignature(layerRoot!);
        list.SetDescriptorHeaps(heap);
        list.SetGraphicsRootConstantBufferView(0, constants.GPUVirtualAddress);
        list.SetGraphicsRootDescriptorTable(1, heap.GetGPUDescriptorHandleForHeapStart());
        list.RSSetViewport(0, 0, width, height, 0, 1);
        list.RSSetScissorRect(new Vortice.RawRect((int)rect.X, (int)rect.Y, (int)rect.Z, (int)rect.W));
        list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        list.DrawInstanced(3, 1, 0, 0);
    }

    private Vector4 LayerBounds()
    {
        if (scissor is not { } c) return new(0, 0, width, height);
        return new(Math.Clamp((long)c.X, 0, width), Math.Clamp((long)c.Y, 0, height),
            Math.Clamp((long)c.X + Math.Max(0, c.Width), 0, width), Math.Clamp((long)c.Y + Math.Max(0, c.Height), 0, height));
    }

    private void FinishLayerFrame()
    {
        if (layerStack.Count != 1) throw new InvalidOperationException("Pop all layers before ending the frame.");
        var rootLayer = layerStack[0];
        Transition(rootLayer, ResourceStates.PixelShaderResource);
        DrawLayerPass(rootLayer.Resource, rootLayer.Resource, null, FilterOp.Copy, default, RmlBlendMode.Blend, false, true);
        layerStack.Clear();
        freeLayers.Clear();
    }
}
