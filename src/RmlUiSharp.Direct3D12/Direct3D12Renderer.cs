using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace RmlUiSharp.Direct3D12;

/// <summary>Records RmlUi triangles on a host-owned Direct3D 12 command list.</summary>
/// <remarks>The host must submit each recorded frame on the same queue and signal its promised fence value.
/// All methods, including texture callbacks, must be called on the rendering thread.</remarks>
[SupportedOSPlatform("windows")]
public sealed partial class Direct3D12Renderer : IRmlRenderer, IRmlRendererRetirementState, IDisposable
{
    private const string Shader = """
        cbuffer Constants : register(b0) { column_major float4x4 transform; float2 translation; float2 viewport; };
        Texture2D image : register(t0);
        SamplerState imageSampler : register(s0);
        struct Input { float2 position : POSITION; float4 color : COLOR; float2 uv : TEXCOORD; };
        struct Output { float4 position : SV_Position; float4 color : COLOR; float2 uv : TEXCOORD; };
        Output VS(Input input) {
            Output o;
            float4 p = mul(transform, float4(input.position + translation, 0, 1));
            o.position = float4(2 * p.x / viewport.x - p.w, p.w - 2 * p.y / viewport.y, 0, p.w);
            o.color = input.color; o.uv = input.uv; return o;
        }
        float4 PS(Output input) : SV_Target { return input.color * image.Sample(imageSampler, input.uv); }
        """;

    // Matches RmlUi's DX11 gradient functions and premultiplied stop interpolation.
    private const string GradientShader = """
        cbuffer Gradient : register(b1) {
            int kind; int count; float2 origin;
            float2 direction; float2 padding;
            float4 colors[16]; float4 positions[4];
        };
        struct Input { float4 position : SV_Position; float4 color : COLOR; float2 uv : TEXCOORD; };
        float stopPosition(int i) { return positions[i / 4][i % 4]; }
        float4 PSGradient(Input input) : SV_Target {
            float2 delta = input.uv - origin;
            float t = 0;
            if (kind == 0 || kind == 3) {
                float lengthSquared = dot(direction, direction);
                if (lengthSquared > 0) t = dot(direction, delta) / lengthSquared;
            } else if (kind == 1 || kind == 4) {
                t = length(direction * delta);
            } else {
                float2 rotated = float2(delta.x * direction.x + delta.y * direction.y,
                                        -delta.x * direction.y + delta.y * direction.x);
                t = 0.5 + atan2(-rotated.x, rotated.y) / 6.28318530718;
            }
            if (kind >= 3) {
                float first = stopPosition(0);
                float period = stopPosition(count - 1) - first;
                t = period > 0 ? first + (t - first) - period * floor((t - first) / period) : first;
            }
            float4 color = colors[0];
            for (int i = 1; i < count; ++i)
                color = lerp(color, colors[i], smoothstep(stopPosition(i - 1), stopPosition(i), t));
            return input.color * color;
        }
        """;

    // RmlUi 6.3 DirectX 12 backend, "Creation" by Danilo Guanabara, based on https://www.shadertoy.com/view/XsXXDn.
    private const string CreationShader = """
        cbuffer Creation : register(b1) { float2 dimensions; float time; };
        struct Input { float4 position : SV_Position; float4 color : COLOR; float2 uv : TEXCOORD; };
        float4 PSCreation(Input input) : SV_Target {
            float3 color;
            float distanceFromCenter;
            for (int i = 0; i < 3; i++) {
                float2 p = input.uv;
                float2 uv = p;
                p -= .5;
                p.x *= dimensions.x / dimensions.y;
                float z = time + ((float)i) * .07;
                distanceFromCenter = length(p);
                uv += p / distanceFromCenter * (sin(z) + 1.) * abs(sin(distanceFromCenter * 9. - z - z));
                float2 wrapped = uv - floor(uv);
                color[i] = .01 / length(wrapped - .5);
            }
            return float4(color / distanceFromCenter, input.color.a);
        }
        """;

    private sealed record CompiledShader(float[] Constants, bool IsCreation);

    private sealed class Texture(ID3D12Resource resource, ID3D12DescriptorHeap heap, int width, int height, byte[] pixels) : IDisposable
    {
        public readonly ID3D12Resource Resource = resource;
        public readonly ID3D12DescriptorHeap Heap = heap;
        public readonly int Width = width;
        public readonly int Height = height;
        public byte[]? Pixels = pixels;
        public ulong LastUse;
        public void Dispose() { Heap.Dispose(); Resource.Dispose(); }
    }

    private readonly ID3D12Device device;
    private readonly Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader;
    private readonly ID3D12RootSignature root;
    private readonly ID3D12PipelineState pipeline;
    private readonly ID3D12PipelineState gradientPipeline;
    private ID3D12PipelineState? creationPipeline;
    private ID3D12PipelineState? stencilPipeline;
    private ID3D12PipelineState? stencilGradientPipeline;
    private ID3D12PipelineState? stencilCreationPipeline;
    private ID3D12PipelineState? stencilSetPipeline;
    private ID3D12PipelineState? stencilIntersectPipeline;
    private readonly Format stencilFormat;
    private readonly Dictionary<nuint, CompiledShader> shaders = [];
    private readonly Dictionary<nuint, Texture> textures = [];
    private readonly List<(ulong Fence, IDisposable Resource)> retired = [];
    private readonly Texture white;
    private ID3D12GraphicsCommandList? commands;
    bool IRmlRendererRetirementState.IsReadyToRetire => commands is null;
    private Matrix4x4 transform = Matrix4x4.Identity;
    private RmlClip? scissor;
    private ulong currentFence, lastFence, completedFence;
    private uint width, height;
    private CpuDescriptorHandle stencilView;
    private bool clipEnabled, maskInitialized;
    private uint stencilReference = 1;
    private nuint nextHandle = 1;
    private nuint nextShader = 1;
    private bool disposed;

    /// <summary>Creates a pipeline for the host's render-target format and sample count.</summary>
    /// <param name="device">Existing host device; ownership remains with the host.</param>
    /// <param name="renderTargetFormat">Format of the bound color render target.</param>
    /// <param name="sampleCount">Sample count of the bound color render target.</param>
    /// <param name="textureLoader">Optional synchronous decoder returning premultiplied RGBA8 pixels, or null when unavailable.</param>
    public Direct3D12Renderer(ID3D12Device device, Format renderTargetFormat, uint sampleCount = 1,
        Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader = null)
        : this(device, renderTargetFormat, sampleCount, textureLoader, Format.Unknown, false) { }

    /// <summary>Creates a renderer with opt-in clipping using a host-provided stencil view.</summary>
    /// <param name="device">Existing host device, retained by the host.</param>
    /// <param name="renderTargetFormat">Format of the bound color render target.</param>
    /// <param name="stencilFormat">D24_UNorm_S8_UInt or D32_Float_S8X24_UInt format of the bound stencil view.</param>
    /// <param name="sampleCount">Sample count shared by both render targets.</param>
    /// <param name="textureLoader">Optional synchronous decoder returning premultiplied RGBA8 pixels.</param>
    /// <returns>A renderer that requires a matching stencil view each frame.</returns>
    public static Direct3D12Renderer CreateWithStencil(ID3D12Device device, Format renderTargetFormat, Format stencilFormat, uint sampleCount = 1,
        Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader = null)
        => new(device, renderTargetFormat, sampleCount, textureLoader, ValidateStencilFormat(stencilFormat), false);

    private static Format ValidateStencilFormat(Format stencilFormat) =>
        stencilFormat is Format.D24_UNorm_S8_UInt or Format.D32_Float_S8X24_UInt
            ? stencilFormat : throw new ArgumentOutOfRangeException(nameof(stencilFormat));

    private Direct3D12Renderer(ID3D12Device device, Format renderTargetFormat, uint sampleCount,
        Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader, Format stencilFormat, bool layers)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        if (stencilFormat is not (Format.Unknown or Format.D24_UNorm_S8_UInt or Format.D32_Float_S8X24_UInt))
            throw new ArgumentOutOfRangeException(nameof(stencilFormat));
        this.device = device;
        this.textureLoader = textureLoader;
        this.stencilFormat = stencilFormat;
        layerEnabled = layers;
        var sampler = new StaticSamplerDescription(ShaderVisibility.Pixel, 0, 0)
        {
            Filter = Vortice.Direct3D12.Filter.MinMagMipLinear, AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Clamp, AddressW = TextureAddressMode.Clamp,
            ComparisonFunction = ComparisonFunction.Never, MaxLOD = float.MaxValue
        };
        var signature = new RootSignatureDescription1
        {
            Flags = RootSignatureFlags.AllowInputAssemblerInputLayout,
            Parameters = [
                new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.Vertex),
                new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0)), ShaderVisibility.Pixel),
                new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(1, 0), ShaderVisibility.Pixel)
            ],
            StaticSamplers = [sampler]
        };
        root = device.CreateRootSignature(signature);
        try
        {
            var description = new GraphicsPipelineStateDescription
            {
                RootSignature = root,
                VertexShader = Compiler.Compile(Shader, "VS", "rmlui.hlsl", "vs_5_0", ShaderFlags.None, EffectFlags.None),
                PixelShader = Compiler.Compile(Shader, "PS", "rmlui.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None),
                InputLayout = new InputLayoutDescription([
                    new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
                    new InputElementDescription("COLOR", 0, Format.R8G8B8A8_UNorm, 8, 0),
                    new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 12, 0)]),
                BlendState = new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha),
                RasterizerState = new RasterizerDescription(CullMode.None, FillMode.Solid),
                DepthStencilState = DepthStencilDescription.None,
                DepthStencilFormat = stencilFormat,
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [layers ? Format.R8G8B8A8_UNorm : renderTargetFormat],
                SampleMask = uint.MaxValue,
                SampleDescription = new SampleDescription(layers ? 1u : sampleCount, 0)
            };
            pipeline = device.CreateGraphicsPipelineState(description);
            try
            {
                description.PixelShader = Compiler.Compile(GradientShader, "PSGradient", "rmlui-gradient.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None);
                gradientPipeline = device.CreateGraphicsPipelineState(description);
                try
                {
                    description.PixelShader = Compiler.Compile(CreationShader, "PSCreation", "rmlui-creation.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None);
                    creationPipeline = device.CreateGraphicsPipelineState(description);
                    if (stencilFormat != Format.Unknown) CreateStencilPipelines(description);
                    white = CreateTexture([255, 255, 255, 255], 1, 1);
                    try { if (layers) InitializeLayerPipelines(renderTargetFormat, sampleCount); }
                    catch { white.Dispose(); throw; }
                }
                catch { DisposeStencilPipelines(); creationPipeline?.Dispose(); gradientPipeline.Dispose(); throw; }
            }
            catch { pipeline.Dispose(); throw; }
        }
        catch { root.Dispose(); throw; }
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
        RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders |
        (stencilFormat == Format.Unknown ? RmlRendererCapabilities.None : RmlRendererCapabilities.ClipMask) |
        (layerEnabled ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters : RmlRendererCapabilities.None);

    private static DepthStencilDescription StencilState(ComparisonFunction comparison, StencilOperation operation, byte writeMask)
    {
        var face = new DepthStencilOperationDescription(StencilOperation.Keep, StencilOperation.Keep, operation, comparison);
        return new DepthStencilDescription
        {
            DepthEnable = false, DepthWriteMask = DepthWriteMask.Zero, DepthFunc = ComparisonFunction.Always,
            StencilEnable = true, StencilReadMask = 255, StencilWriteMask = writeMask, FrontFace = face, BackFace = face
        };
    }

    private void CreateStencilPipelines(GraphicsPipelineStateDescription description)
    {
        description.DepthStencilState = StencilState(ComparisonFunction.Equal, StencilOperation.Keep, 0);
        stencilCreationPipeline = device.CreateGraphicsPipelineState(description);
        description.PixelShader = Compiler.Compile(GradientShader, "PSGradient", "rmlui-gradient.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None);
        stencilGradientPipeline = device.CreateGraphicsPipelineState(description);
        description.PixelShader = Compiler.Compile(Shader, "PS", "rmlui.hlsl", "ps_5_0", ShaderFlags.None, EffectFlags.None);
        stencilPipeline = device.CreateGraphicsPipelineState(description);
        var maskBlend = BlendDescription.Opaque;
        maskBlend.RenderTarget[0].RenderTargetWriteMask = ColorWriteEnable.None;
        description.BlendState = maskBlend;
        description.DepthStencilState = StencilState(ComparisonFunction.Always, StencilOperation.Replace, 255);
        stencilSetPipeline = device.CreateGraphicsPipelineState(description);
        description.DepthStencilState = StencilState(ComparisonFunction.Equal, StencilOperation.IncrementSaturate, 255);
        stencilIntersectPipeline = device.CreateGraphicsPipelineState(description);
    }

    private void DisposeStencilPipelines()
    {
        stencilIntersectPipeline?.Dispose();
        stencilSetPipeline?.Dispose();
        stencilPipeline?.Dispose();
        stencilGradientPipeline?.Dispose();
        stencilCreationPipeline?.Dispose();
    }

    /// <summary>Starts recording a frame using a host-owned, open direct command list.</summary>
    /// <param name="commandList">Open graphics command list with a render target already bound.</param>
    /// <param name="targetWidth">Target width in pixels.</param>
    /// <param name="targetHeight">Target height in pixels.</param>
    /// <param name="signalValue">Strictly increasing fence value the host will signal after this list executes.</param>
    /// <param name="completedValue">Latest completed value of that same fence.</param>
    public void BeginFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue) =>
        BeginImmediateFrame(commandList, targetWidth, targetHeight, signalValue, completedValue, null);

    /// <summary>Starts a frame using the host's bound writable stencil view.</summary>
    /// <param name="commandList">Open graphics command list with a color target and matching stencil view bound.</param>
    /// <param name="targetWidth">Target width in pixels.</param>
    /// <param name="targetHeight">Target height in pixels.</param>
    /// <param name="signalValue">Strictly increasing fence value to signal after execution.</param>
    /// <param name="completedValue">Latest completed value of that same fence.</param>
    /// <param name="stencilView">Writable host DSV bound with the render target.</param>
    public void BeginFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue,
        CpuDescriptorHandle stencilView) => BeginImmediateFrame(commandList, targetWidth, targetHeight, signalValue, completedValue, stencilView);

    private void BeginImmediateFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue, CpuDescriptorHandle? stencilView)
    {
        if (layerEnabled) throw new InvalidOperationException("Use BeginLayerFrame for a layer-enabled renderer.");
        BeginFrameCore(commandList, targetWidth, targetHeight, signalValue, completedValue, stencilView);
    }

    private void BeginFrameCore(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue,
        CpuDescriptorHandle? stencilView)
    {
        ValidateFrame(commandList, targetWidth, targetHeight, signalValue, completedValue, stencilView);
        Collect(completedValue);
        commands = commandList; width = targetWidth; height = targetHeight;
        currentFence = lastFence = signalValue;
        this.stencilView = stencilView ?? default;
        clipEnabled = maskInitialized = false;
        stencilReference = 1;
    }

    private void ValidateFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue,
        CpuDescriptorHandle? stencilView)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(commandList);
        ArgumentOutOfRangeException.ThrowIfZero(targetWidth);
        ArgumentOutOfRangeException.ThrowIfZero(targetHeight);
        if (targetWidth > int.MaxValue || targetHeight > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(targetWidth));
        if (commands is not null) throw new InvalidOperationException("End the current frame first.");
        if (signalValue <= lastFence || signalValue <= completedValue) throw new ArgumentOutOfRangeException(nameof(signalValue));
        if (completedValue < completedFence) throw new ArgumentOutOfRangeException(nameof(completedValue));
        if (stencilFormat != Format.Unknown && (stencilView is null || stencilView.Value.Ptr == 0))
            throw new ArgumentException("A writable stencil view is required for this renderer.", nameof(stencilView));
        if (stencilFormat == Format.Unknown && stencilView is not null)
            throw new ArgumentException("Configure a stencil format before supplying a stencil view.", nameof(stencilView));
    }

    /// <summary>Ends recording. The host must submit the list and signal the promised fence value.</summary>
    public void EndFrame()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (commands is null) throw new InvalidOperationException("No frame is being recorded.");
        if (layerEnabled) FinishLayerFrame();
        commands = null;
    }

    /// <summary>Releases resources whose GPU work has completed on the host's fence.</summary>
    /// <param name="completedValue">Completed value of the fence used by all frames.</param>
    public void Collect(ulong completedValue)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (completedValue < completedFence) throw new ArgumentOutOfRangeException(nameof(completedValue));
        completedFence = completedValue;
        for (int i = retired.Count - 1; i >= 0; i--)
            if (retired[i].Fence <= completedValue) { retired[i].Resource.Dispose(); retired.RemoveAt(i); }
    }

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        => DrawGeometry(vertices, indices, translation, texture, null);

    private void DrawGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, CompiledShader? shader,
        ID3D12PipelineState? maskPipeline = null, uint maskWrite = 0)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var list = commands ?? throw new InvalidOperationException("BeginFrame must precede Draw.");
        if (clipEnabled && !maskInitialized && maskPipeline is null) throw new InvalidOperationException("Set a clip mask before drawing.");
        if (indices.IsEmpty) return;
        // Mask geometry is already validated before its stencil clear is recorded.
        if (maskPipeline is null) ValidateIndices(vertices.Length, indices);
        var image = ResolveTexture(texture);
        UploadTexture(list, image);
        image.LastUse = currentFence;
        var vertexBuffer = Upload(MemoryMarshal.AsBytes(vertices));
        var indexBuffer = Upload(MemoryMarshal.AsBytes(indices));
        Span<float> constants = stackalloc float[20];
        MemoryMarshal.Write(MemoryMarshal.AsBytes(constants), in transform);
        constants[16] = translation.X; constants[17] = translation.Y; constants[18] = width; constants[19] = height;
        var constantBuffer = Upload(MemoryMarshal.AsBytes(constants), 256);
        list.SetPipelineState(SelectPipeline(maskPipeline, shader));
        if (clipEnabled || maskPipeline is not null) list.OMSetStencilRef(maskPipeline is null ? stencilReference : maskWrite);
        list.SetGraphicsRootSignature(root);
        list.SetDescriptorHeaps(image.Heap);
        list.SetGraphicsRootConstantBufferView(0, constantBuffer.GPUVirtualAddress);
        list.SetGraphicsRootDescriptorTable(1, image.Heap.GetGPUDescriptorHandleForHeapStart());
        if (shader is not null)
        {
            var shaderBuffer = Upload(MemoryMarshal.AsBytes(shader.Constants.AsSpan()), 512);
            list.SetGraphicsRootConstantBufferView(2, shaderBuffer.GPUVirtualAddress);
        }
        list.RSSetViewport(0, 0, width, height, 0, 1);
        long left = Math.Clamp((long)(scissor?.X ?? 0), 0, width), top = Math.Clamp((long)(scissor?.Y ?? 0), 0, height);
        long right = scissor is { } clip ? Math.Clamp((long)clip.X + Math.Max(0, clip.Width), 0, width) : width;
        long bottom = scissor is { } clip2 ? Math.Clamp((long)clip2.Y + Math.Max(0, clip2.Height), 0, height) : height;
        if (right <= left || bottom <= top) return;
        list.RSSetScissorRect(new Vortice.RawRect((int)left, (int)top, (int)right, (int)bottom));
        list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        list.IASetVertexBuffers(0, new VertexBufferView(vertexBuffer.GPUVirtualAddress, checked((uint)(vertices.Length * Unsafe.SizeOf<RmlVertex>())), (uint)Unsafe.SizeOf<RmlVertex>()));
        list.IASetIndexBuffer(indexBuffer.GPUVirtualAddress, checked((uint)(indices.Length * sizeof(int))), Format.R32_UInt);
        list.DrawIndexedInstanced((uint)indices.Length, 1, 0, 0, 0);
    }

    /// <summary>Loads a texture using the host decoder or the built-in uncompressed TGA loader.</summary>
    /// <param name="source">Source identifier supplied by RmlUi.</param>
    /// <returns>A texture handle and dimensions, or default if the source cannot be loaded.</returns>
    public RmlTexture LoadTexture(string source)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(source);
        if ((textureLoader is null ? Tga.Load(source) : textureLoader(source)) is not { } image) return default;
        ArgumentNullException.ThrowIfNull(image.Pixels);
        return new RmlTexture(GenerateTexture(image.Pixels, image.Width, image.Height), image.Width, image.Height);
    }

    /// <inheritdoc />
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (width <= 0 || height <= 0 || pixels.Length % 4 != 0 || (long)width * height != pixels.Length / 4) throw new ArgumentException("Expected exactly width × height RGBA8 pixels.", nameof(pixels));
        if (nextHandle == 0) throw new InvalidOperationException("Texture handles exhausted.");
        var result = CreateTexture(pixels.ToArray(), width, height);
        var handle = nextHandle++;
        textures.Add(handle, result);
        return handle;
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (textures.Remove(texture, out var image))
        {
            if (image.LastUse <= completedFence) image.Dispose();
            else retired.Add((image.LastUse, image));
        }
    }

    /// <inheritdoc />
    public void SetScissor(RmlClip? region) { ObjectDisposedException.ThrowIf(disposed, this); scissor = region; }
    /// <inheritdoc />
    public void SetTransform(Matrix4x4 transform) { ObjectDisposedException.ThrowIf(disposed, this); this.transform = transform; }

    /// <summary>Enables or disables stencil clipping for subsequent geometry draws.</summary>
    /// <remarks>Without an opt-in stencil format, clip-mask calls are ignored and the capability is not advertised.</remarks>
    public void EnableClipMask(bool enable)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (stencilFormat == Format.Unknown) return;
        if (commands is null) throw new InvalidOperationException("BeginFrame must precede clip-mask operations.");
        clipEnabled = enable;
    }

    /// <summary>Sets, inverts or intersects the active stencil clip mask with the supplied geometry.</summary>
    public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (stencilFormat == Format.Unknown) return;
        var list = commands ?? throw new InvalidOperationException("BeginFrame must precede clip-mask operations.");
        if (!clipEnabled) throw new InvalidOperationException("Enable the clip mask first.");
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        ValidateIndices(vertices.Length, indices);
        uint nextReference;
        uint writeValue;
        ID3D12PipelineState selected;
        if (operation == RmlClipMaskOperation.Intersect)
        {
            if (!maskInitialized) throw new InvalidOperationException("Set a clip mask before intersecting it.");
            if (stencilReference == byte.MaxValue) throw new InvalidOperationException("The stencil clip intersection limit was reached.");
            nextReference = stencilReference + 1;
            writeValue = stencilReference;
            selected = stencilIntersectPipeline!;
        }
        else
        {
            bool inverse = operation == RmlClipMaskOperation.SetInverse;
            list.ClearDepthStencilView(stencilView, ClearFlags.Stencil, 1, inverse ? (byte)1 : (byte)0);
            nextReference = 1;
            writeValue = inverse ? 0u : 1u;
            selected = stencilSetPipeline!;
        }
        DrawGeometry(vertices, indices, translation, 0, null, selected, writeValue);
        stencilReference = nextReference;
        maskInitialized = true;
    }

    private static void ValidateIndices(int vertexCount, ReadOnlySpan<int> indices)
    {
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        foreach (int index in indices)
            if ((uint)index >= (uint)vertexCount) throw new ArgumentOutOfRangeException(nameof(indices));
    }

    private Texture ResolveTexture(nuint texture)
    {
        if (textures.TryGetValue(texture, out var image)) return image;
        if (texture != 0) throw new ArgumentException("Unknown texture handle.", nameof(texture));
        return white;
    }

    private ID3D12PipelineState SelectPipeline(ID3D12PipelineState? maskPipeline, CompiledShader? shader)
    {
        if (maskPipeline is not null) return maskPipeline;
        return (clipEnabled, shader?.IsCreation) switch
        {
            (true, true) => stencilCreationPipeline!,
            (true, false) => stencilGradientPipeline!,
            (true, null) => stencilPipeline!,
            (false, true) => creationPipeline!,
            (false, false) => gradientPipeline,
            _ => pipeline,
        };
    }

    /// <summary>Compiles a linear, radial or conic gradient, or the named creation shader, into a renderer-owned handle.</summary>
    /// <remarks>Stop colors must be premultiplied. At most the first 16 stops are used, matching the upstream renderer.</remarks>
    public nuint CompileShader(string name, RmlShaderParameters parameters)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        if (name == "shader" && parameters.Value == "creation")
        {
            if (!float.IsFinite(parameters.Dimensions.X) || !float.IsFinite(parameters.Dimensions.Y) ||
                parameters.Dimensions.X <= 0 || parameters.Dimensions.Y <= 0)
                throw new ArgumentException("Creation shader dimensions must be finite and positive.", nameof(parameters));
            return AddShader(new CompiledShader([parameters.Dimensions.X, parameters.Dimensions.Y, 0, 0], true));
        }
        int kind = name switch { "linear-gradient" => 0, "radial-gradient" => 1, "conic-gradient" => 2, _ => -1 };
        if (kind < 0) return 0;
        ArgumentNullException.ThrowIfNull(parameters.ColorStops);
        int count = Math.Min(parameters.ColorStops.Count, 16);
        if (count == 0) throw new ArgumentException("A gradient requires at least one color stop.", nameof(parameters));
        Vector2 origin = kind == 0 ? parameters.P0 : parameters.Center;
        Vector2 vector = kind switch
        {
            0 => parameters.P1 - parameters.P0,
            1 => new Vector2(1f / parameters.Radius.X, 1f / parameters.Radius.Y),
            _ => new Vector2(MathF.Cos(parameters.Angle), MathF.Sin(parameters.Angle))
        };
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y) || !float.IsFinite(vector.X) || !float.IsFinite(vector.Y))
            throw new ArgumentException("Gradient coordinates must be finite and radial radii must be nonzero.", nameof(parameters));
        var constants = new float[88];
        var words = MemoryMarshal.Cast<float, int>(constants.AsSpan());
        words[0] = kind + (parameters.Repeating ? 3 : 0);
        words[1] = count;
        constants[2] = origin.X; constants[3] = origin.Y;
        constants[4] = vector.X; constants[5] = vector.Y;
        for (int i = 0; i < count; i++)
        {
            var stop = parameters.ColorStops[i];
            if (!float.IsFinite(stop.Position)) throw new ArgumentException("Gradient stop positions must be finite.", nameof(parameters));
            int color = 8 + i * 4;
            constants[color] = stop.Color.Red / 255f;
            constants[color + 1] = stop.Color.Green / 255f;
            constants[color + 2] = stop.Color.Blue / 255f;
            constants[color + 3] = stop.Color.Alpha / 255f;
            constants[72 + i] = stop.Position;
        }
        return AddShader(new CompiledShader(constants, false));
    }

    private nuint AddShader(CompiledShader shader)
    {
        if (nextShader == 0) throw new InvalidOperationException("Shader handles exhausted.");
        var handle = nextShader++;
        shaders.Add(handle, shader);
        return handle;
    }

    /// <summary>Draws geometry with a previously compiled gradient or creation shader.</summary>
    /// <remarks>The texture argument is ignored, matching the upstream renderer. Creation uses the supplied elapsed time in seconds.</remarks>
    public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!shaders.TryGetValue(shader, out var compiled)) throw new ArgumentException("Unknown shader handle.", nameof(shader));
        if (compiled.IsCreation)
        {
            if (!double.IsFinite(elapsedTime) || !float.IsFinite((float)elapsedTime)) throw new ArgumentOutOfRangeException(nameof(elapsedTime));
            compiled.Constants[2] = (float)elapsedTime;
        }
        DrawGeometry(vertices, indices, translation, 0, compiled);
    }

    /// <summary>Releases a compiled shader handle. Recorded draws retain their own fence-protected constants.</summary>
    public void ReleaseShader(nuint shader)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        shaders.Remove(shader);
    }

    private Texture CreateTexture(byte[] pixels, int w, int h)
    {
        var resource = device.CreateCommittedResource(HeapType.Default, ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)w, (uint)h, 1, 1), ResourceStates.CopyDest);
        try
        {
            var description = new DescriptorHeapDescription { Type = DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, DescriptorCount = 1, Flags = DescriptorHeapFlags.ShaderVisible };
            var heap = device.CreateDescriptorHeap(description);
            try { device.CreateShaderResourceView(resource, null, heap.GetCPUDescriptorHandleForHeapStart()); return new Texture(resource, heap, w, h, pixels); }
            catch { heap.Dispose(); throw; }
        }
        catch { resource.Dispose(); throw; }
    }

    private unsafe ID3D12Resource Upload(ReadOnlySpan<byte> data, int minimumSize = 0)
    {
        var resource = device.CreateCommittedResource(HeapType.Upload, ResourceDescription.Buffer((ulong)Math.Max(data.Length, minimumSize)), ResourceStates.GenericRead);
        try
        {
            var pointer = resource.Map<byte>(0);
            try { data.CopyTo(new Span<byte>(pointer, data.Length)); }
            finally { resource.Unmap(0); }
            retired.Add((currentFence, resource));
            return resource;
        }
        catch { resource.Dispose(); throw; }
    }

    private unsafe void UploadTexture(ID3D12GraphicsCommandList list, Texture image)
    {
        if (image.Pixels is not { } pixels) return;
        int rowBytes = checked(image.Width * 4), pitch = checked((rowBytes + 255) & ~255);
        byte[] padded = new byte[checked(pitch * image.Height)];
        for (int y = 0; y < image.Height; y++) pixels.AsSpan(y * rowBytes, rowBytes).CopyTo(padded.AsSpan(y * pitch, rowBytes));
        var upload = Upload(padded);
        var footprint = new PlacedSubresourceFootPrint { Footprint = new SubresourceFootPrint(Format.R8G8B8A8_UNorm, (uint)image.Width, (uint)image.Height, 1, (uint)pitch) };
        list.CopyTextureRegion(new TextureCopyLocation(image.Resource, 0), 0, 0, 0, new TextureCopyLocation(upload, footprint), null);
        list.ResourceBarrierTransition(image.Resource, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
        image.Pixels = null;
    }

    /// <summary>Disposes renderer-owned objects after all promised fence values have completed.</summary>
    public void Dispose()
    {
        if (disposed) return;
        if (commands is not null || completedFence < lastFence) throw new InvalidOperationException("End the frame and collect its completed fence before disposing.");
        foreach (var texture in textures.Values) texture.Dispose();
        textures.Clear();
        foreach (var entry in retired) entry.Resource.Dispose();
        retired.Clear();
        shaders.Clear(); filters.Clear(); DisposeLayerPipelines(); white.Dispose(); DisposeStencilPipelines(); creationPipeline?.Dispose(); gradientPipeline.Dispose(); pipeline.Dispose(); root.Dispose(); disposed = true;
    }
}
