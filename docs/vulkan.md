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

The host must initialize the Vortice Vulkan loader and provide valid handles. The example omits host Vulkan setup and submission because those depend on the application. Do not dispose or reuse a frame, its renderer, or the host device while submitted work still references them. Wait for GPU completion before disposing the UI session, frames and renderer, then destroy the render pass and device. If recorded commands are abandoned, discard the affected frame slot as described by its API. Recording changes Vulkan graphics state, so rebind the host pipeline, descriptors, viewport and scissor before subsequent host draws.

`GenerateTexture` accepts tightly packed premultiplied RGBA8 bytes. The default loader accepts uncompressed 24-bit and 32-bit TGA files through the configured file interface. To support other image formats or custom font atlases, supply a `loadTexture` function returning `VulkanImageData` with that format. The renderer copies the supplied bytes. Release texture handles when RmlUi requests it and retain each frame until its submission completes. The renderer supports textures, scissor, transforms and linear, radial and conic gradients, including repeating variants. Gradient stop colors are premultiplied, and the first 16 stops are used, matching the upstream GL3 backend. Shader data captured by `Prepare` belongs to that frame, so releasing a shader handle does not invalidate already captured work. Unknown custom shader effects return no handle. Clip masks, layers and filters are not exposed by this backend.

The Vulkan integration tests use a host-created offscreen render target and read back pixels. They skip when a loader, driver or physical device is unavailable. A working loader alone does not establish support for all host devices and render pass configurations.
