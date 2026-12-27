using System.Numerics;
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
public sealed class Direct3D12Renderer : IRmlRenderer, IDisposable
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
    private readonly Dictionary<nuint, Texture> textures = [];
    private readonly List<(ulong Fence, IDisposable Resource)> retired = [];
    private readonly Texture white;
    private ID3D12GraphicsCommandList? commands;
    private Matrix4x4 transform = Matrix4x4.Identity;
    private RmlClip? scissor;
    private ulong currentFence, lastFence, completedFence;
    private uint width, height;
    private nuint nextHandle = 1;
    private bool disposed;

    /// <summary>Creates a pipeline for the host's render-target format and sample count.</summary>
    /// <param name="device">Existing host device; ownership remains with the host.</param>
    /// <param name="renderTargetFormat">Format of the bound color render target.</param>
    /// <param name="sampleCount">Sample count of the bound color render target.</param>
    /// <param name="textureLoader">Optional synchronous decoder returning premultiplied RGBA8 pixels, or null when unavailable.</param>
    public Direct3D12Renderer(ID3D12Device device, Format renderTargetFormat, uint sampleCount = 1,
        Func<string, (byte[] Pixels, int Width, int Height)?>? textureLoader = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        this.device = device;
        this.textureLoader = textureLoader;
        var sampler = new StaticSamplerDescription(ShaderVisibility.Pixel, 0, 0)
        {
            Filter = Filter.MinMagMipLinear, AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Clamp, AddressW = TextureAddressMode.Clamp,
            ComparisonFunction = ComparisonFunction.Never, MaxLOD = float.MaxValue
        };
        var signature = new RootSignatureDescription1
        {
            Flags = RootSignatureFlags.AllowInputAssemblerInputLayout,
            Parameters = [
                new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.Vertex),
                new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0)), ShaderVisibility.Pixel)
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
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [renderTargetFormat],
                SampleMask = uint.MaxValue,
                SampleDescription = new SampleDescription(sampleCount, 0)
            };
            pipeline = device.CreateGraphicsPipelineState(description);
            try { white = CreateTexture([255, 255, 255, 255], 1, 1); }
            catch { pipeline.Dispose(); throw; }
        }
        catch { root.Dispose(); throw; }
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;

    /// <summary>Starts recording a frame using a host-owned, open direct command list.</summary>
    /// <param name="commandList">Open graphics command list with a render target already bound.</param>
    /// <param name="targetWidth">Target width in pixels.</param>
    /// <param name="targetHeight">Target height in pixels.</param>
    /// <param name="signalValue">Strictly increasing fence value the host will signal after this list executes.</param>
    /// <param name="completedValue">Latest completed value of that same fence.</param>
    public void BeginFrame(ID3D12GraphicsCommandList commandList, uint targetWidth, uint targetHeight, ulong signalValue, ulong completedValue)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(commandList);
        ArgumentOutOfRangeException.ThrowIfZero(targetWidth);
        ArgumentOutOfRangeException.ThrowIfZero(targetHeight);
        if (targetWidth > int.MaxValue || targetHeight > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(targetWidth));
        if (commands is not null) throw new InvalidOperationException("End the current frame first.");
        if (signalValue <= lastFence || signalValue <= completedValue) throw new ArgumentOutOfRangeException(nameof(signalValue));
        Collect(completedValue);
        commands = commandList; width = targetWidth; height = targetHeight;
        currentFence = lastFence = signalValue;
    }

    /// <summary>Ends recording. The host must submit the list and signal the promised fence value.</summary>
    public void EndFrame()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (commands is null) throw new InvalidOperationException("No frame is being recorded.");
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
    public unsafe void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var list = commands ?? throw new InvalidOperationException("BeginFrame must precede Draw.");
        if (indices.IsEmpty || vertices.IsEmpty) return;
        foreach (int index in indices) if ((uint)index >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        if (!textures.TryGetValue(texture, out var image))
        {
            if (texture != 0) throw new ArgumentException("Unknown texture handle.", nameof(texture));
            image = white;
        }
        UploadTexture(list, image);
        image.LastUse = currentFence;
        var vertexBuffer = Upload(MemoryMarshal.AsBytes(vertices));
        var indexBuffer = Upload(MemoryMarshal.AsBytes(indices));
        Span<float> constants = stackalloc float[20];
        MemoryMarshal.Write(MemoryMarshal.AsBytes(constants), in transform);
        constants[16] = translation.X; constants[17] = translation.Y; constants[18] = width; constants[19] = height;
        var constantBuffer = Upload(MemoryMarshal.AsBytes(constants), 256);
        list.SetPipelineState(pipeline);
        list.SetGraphicsRootSignature(root);
        list.SetDescriptorHeaps(image.Heap);
        list.SetGraphicsRootConstantBufferView(0, constantBuffer.GPUVirtualAddress);
        list.SetGraphicsRootDescriptorTable(1, image.Heap.GetGPUDescriptorHandleForHeapStart());
        list.RSSetViewport(0, 0, width, height, 0, 1);
        long left = Math.Clamp((long)(scissor?.X ?? 0), 0, width), top = Math.Clamp((long)(scissor?.Y ?? 0), 0, height);
        long right = scissor is { } clip ? Math.Clamp((long)clip.X + Math.Max(0, clip.Width), 0, width) : width;
        long bottom = scissor is { } clip2 ? Math.Clamp((long)clip2.Y + Math.Max(0, clip2.Height), 0, height) : height;
        if (right <= left || bottom <= top) return;
        list.RSSetScissorRect(new Vortice.RawRect((int)left, (int)top, (int)right, (int)bottom));
        list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        list.IASetVertexBuffers(0, new VertexBufferView(vertexBuffer.GPUVirtualAddress, checked((uint)(vertices.Length * sizeof(RmlVertex))), (uint)sizeof(RmlVertex)));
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
    public void SetTransform(Matrix4x4 value) { ObjectDisposedException.ThrowIf(disposed, this); transform = value; }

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
        white.Dispose(); pipeline.Dispose(); root.Dispose(); disposed = true;
    }
}
