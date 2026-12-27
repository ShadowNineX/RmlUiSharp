# Direct3D 12 renderer

`RmlUiSharp.Direct3D12` records UI draws into an existing Windows Direct3D 12 graphics command list. It does not create a window, queue, swapchain, command allocator, host target, or fence. Reference the package and construct `Direct3D12Renderer` with the host's `ID3D12Device`, render-target format, and sample count. The renderer uses Vortice.Direct3D12 and Vortice.D3DCompiler 3.9.0; shader compilation requires the Windows D3D compiler runtime.

The host can supply an optional synchronous `textureLoader` callback. Return a tuple containing tightly packed, premultiplied RGBA8 bytes and dimensions, or `null` for an unavailable source. The default loader accepts uncompressed 24-bit and 32-bit TGA files through the configured file interface. Generated textures, including RmlUi glyph atlases, work without a loader.

For each frame using the ordinary constructor or `CreateWithStencil`

1. Transition the color target to `RenderTarget` and bind its RTV to an open direct graphics command list. The target format and sample count must match the renderer's construction arguments.
2. Call `BeginFrame(commandList, width, height, signalValue, fence.CompletedValue)`, then invoke the RmlUi render operation and call `EndFrame()`.
3. Close and submit the list to the same queue used for all renderer frames. Signal the same fence with the strictly increasing `signalValue` after the list executes. Every begun frame must be submitted and signaled, including a frame with no draws; do not discard a recorded list.
4. Call `Collect(fence.CompletedValue)` as work finishes. Before disposing the renderer, end the frame, wait until the last promised value has completed, and call `Collect` with that value. Keep the device alive until after renderer disposal.

The renderer changes pipeline state, root signature, descriptor heap, vertex/index buffers, viewport, scissor and topology on the command list. Rebind the host's state before subsequent host draws. Calls must be serialized on the UI/render thread. Texture releases and per-draw upload buffers are retired against the host's fence; the host must report real completed values and keep submissions ordered on one queue. The target's state transitions, lifetime and synchronization remain the host's responsibility.

Clip masks are available when the host supplies a stencil attachment. Create the renderer with `Direct3D12Renderer.CreateWithStencil(device, renderTargetFormat, stencilFormat, sampleCount, textureLoader)` and pass the writable depth-stencil view to `BeginFrame(commandList, width, height, signalValue, completedValue, stencilView)`. The supported stencil formats are `D24_UNorm_S8_UInt` and `D32_Float_S8X24_UInt`. Bind the view alongside the color RTV before rendering and transition its resource to `DepthWrite`. Its format, dimensions and sample count must match the renderer and color target. Keep the resource and descriptor alive until the frame's fence completes.

The renderer reserves the entire stencil plane for its masks and clears that plane when replacing a mask. Depth values are not cleared. Do not rely on stencil contents surviving the UI pass. A mask supports up to 254 intersections after its initial set. Overlapping triangles in a single intersection count once per sample. The host must rebind any affected command-list state after UI rendering. The ordinary constructor does not enable or advertise clip masks.

The renderer supports textured and untextured triangles, premultiplied alpha blending, rectangular scissor, column-major RmlUi transforms, and linear, radial and conic gradients including repeating variants. Gradient colors are premultiplied and the first 16 stops are used, matching the upstream Direct3D renderer. The named `shader("creation")` decorator also works, using the RmlUi system interface's elapsed time. The creation shader is adapted from the RmlUi 6.3 DirectX 12 backend, which credits Danilo Guanabara and [the original Shadertoy shader](https://www.shadertoy.com/view/XsXXDn). Shader draw constants are retired against the host fence, so a compiled shader may be released after recording its draw. Texture data is sampled as RGBA8 UNorm with linear clamp filtering. Upload buffers and one shader-visible descriptor heap per texture favor straightforward lifetime handling over batching performance. MSAA quality is zero; use a matching target.

## Layers and filters

To enable the `Layers` and `Filters` capabilities, give the renderer a color target view for the final composite. Construct this renderer once and call `BeginLayerFrame` each frame in place of `BeginFrame`. The usual fence, queue and disposal rules still apply.

```csharp
using var renderer = Direct3D12Renderer.CreateWithLayers(device, renderTargetFormat);
// Attach renderer to the UI session when building the context.

// For each open command list, with the host color target in RenderTarget state
renderer.BeginLayerFrame(commandList, width, height, signalValue, fence.CompletedValue, renderTargetView);
context.Render();
renderer.EndFrame();
// Submit, signal the promised fence, and collect completed values before disposal.
```

The renderer records into a transparent single-sample RGBA8 base, then blends it over the host RTV in `EndFrame`. Pass the host target's actual sample count to `CreateWithLayers` if it is multisampled. To use clip masks as well, specify a supported stencil format and supply a writable **single-sample** DSV as the last argument to `BeginLayerFrame`. It must cover the UI and be in `DepthWrite`. Rebind host state after drawing.

A backdrop filter sees earlier UI draws within the layer stack. The host scene remains outside that stack. RmlUi can use saved layer textures for box shadows and mask images for clipping. Supported filter names are `opacity`, `brightness`, `contrast`, `invert`, `grayscale`, `sepia`, `hue-rotate`, `saturate`, `blur`, and `drop-shadow`. Like the [Vulkan backend](vulkan.md), the separable Gaussian uses at most 25 taps per axis. Large radii are approximations.
