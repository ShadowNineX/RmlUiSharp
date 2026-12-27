# Vulkan renderer

`RmlUiSharp.Vulkan` records UI work into Vulkan objects owned and submitted by the host. Create a Vulkan instance, physical device, logical device, graphics queue and compatible render pass before creating the renderer. The pass must have one color attachment and use the same sample count supplied to the renderer. The host manages image transitions, render pass setup, command buffers, submission and synchronization.

Create one `VulkanFrame` for each frame that may be in flight. Wait for that slot's fence before reuse. Capture draws outside the render pass, begin the host pass, then record the captured draws inside it.

```csharp
using RmlUiSharp;
using RmlUiSharp.Vulkan;

// Host-created instance, physicalDevice, device and renderPass stay alive below.
using var renderer = new VulkanRenderer(instance, physicalDevice, device, renderPass);
using var frame = renderer.CreateFrame();
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("main", width, height);
using var document = context.LoadDocumentFromMemory("""
    <rml><body><div style="width: 80px; height: 80px; background-color: red"></div></body></rml>
    """).Show();

// Each frame, after waiting for this slot's previous fence
context.Update();
// Begin the host's primary graphics command buffer before Prepare.
frame.Prepare(commandBuffer, width, height, () => context.Render());
// Begin the compatible host render pass on commandBuffer.
frame.RecordDraws();
// End the pass and command buffer, submit them, and signal the slot's fence.
```

The host must initialize the Vortice Vulkan loader and provide valid handles. The example omits host Vulkan setup and submission because those depend on the application. Do not dispose or reuse a frame, its renderer, or the host device while submitted work still references them. Wait for GPU completion before disposing the UI session, frames and renderer, then destroy the render pass and device. If recorded commands are abandoned, discard the affected frame slot as described by its API. Recording changes Vulkan graphics state, so rebind the host pipeline, descriptors, viewport, scissor and stencil reference before subsequent host draws.

Clip masks are opt-in. If the UI subpass has a writable depth/stencil attachment with an 8-bit stencil component and the same sample count as the color target, pass `enableStencilClipMask: true` when constructing `VulkanRenderer`. The host must provide a framebuffer containing that attachment, use a writable depth/stencil attachment layout, and begin the render pass with a render area covering the dimensions passed to `Prepare`. The renderer uses the stencil component as scratch space, clearing and modifying it within the active scissor region; it does not preserve previous stencil contents. It does not write depth. Set up any stencil state needed by the host again after UI draws. With the option off, mask callbacks are ignored and `Capabilities` does not report `ClipMask`; no stencil attachment is required.

Mask set, inverse and intersection operations are recorded in draw order. A mask must be set in each captured frame before drawing with it enabled. Overlapping triangles in a single intersection count once per sample. The 8-bit representation supports up to 254 intersections following a set. Exceeding that limit throws.

`GenerateTexture` accepts tightly packed premultiplied RGBA8 bytes. The default loader accepts uncompressed 24-bit and 32-bit TGA files through the configured file interface. To support other image formats or custom font atlases, supply a `loadTexture` function returning `VulkanImageData` with that format. The renderer copies the supplied bytes. Release texture handles when RmlUi requests it and retain each frame until its submission completes. The renderer supports textures, scissor, transforms, the `creation` shader and linear, radial and conic gradients, including repeating variants. Creation uses the RmlUi system clock and requires finite, positive dimensions. Gradient stop colors are premultiplied, and the first 16 stops are used, matching the upstream GL3 backend. Shader data captured by `Prepare` belongs to that frame, so releasing a shader handle does not invalidate already captured work. Unknown custom shader effects return no handle.

## Layers and filters

No extra configuration is needed for `Layers` or `Filters`. Use RCSS as usual, for example `filter: blur(2px) opacity(0.7);`. RmlUi can also issue nested layer operations, save a scissored region as a texture for box shadows, and capture a layer as a mask. Filters run in declaration order. Supported names are `opacity`, `brightness`, `contrast`, `invert`, `grayscale`, `sepia`, `hue-rotate`, `saturate`, `blur`, and `drop-shadow`. Blur uses two passes with up to 25 samples per axis. Wider kernels spread out the samples, so large radii can differ from GL3.

Frames without layers draw directly into the host pass. When a frame needs layers, `Prepare` records the UI into transparent single-sample RGBA8 targets on the same command buffer. If clipping is enabled, those layers share a private stencil attachment. `RecordDraws` blends the completed UI into the host color target at its configured sample count. As in the [upstream GL3 renderer](https://github.com/mikke89/RmlUi/blob/6.3/Backends/RmlUi_Renderer_GL3.cpp), layer zero is the UI background. A backdrop filter sees earlier UI draws. Replacing a region with transparent pixels reveals the host scene underneath.

Submit frames that produce saved textures or masks before frames that use them on the same graphics queue. Each frame slot retains references until its next `Prepare` or disposal, even if RmlUi releases a handle immediately after drawing. When a capture throws, discard its command buffer. New saved handles from that capture are invalid. If you abandon a **successful** capture, discard the slot and any saved resources produced by those unsubmitted commands before rendering again. The renderer never submits work or waits for the device.

The Vulkan integration tests use a host-created offscreen render target and read back pixels. They skip when a loader, driver or physical device is unavailable. A working loader alone does not establish support for all host devices and render pass configurations.
