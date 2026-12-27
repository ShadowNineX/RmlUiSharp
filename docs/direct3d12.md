# Direct3D 12 renderer

`RmlUiSharp.Direct3D12` records UI draws into an existing Windows Direct3D 12 graphics command list. It does not create a window, queue, swapchain, command allocator, render target, or fence. Reference the package and construct `Direct3D12Renderer` with the host's `ID3D12Device`, render-target format, and sample count. The renderer uses Vortice.Direct3D12 and Vortice.D3DCompiler 3.9.0; shader compilation requires the Windows D3D compiler runtime.

The host can supply an optional synchronous `textureLoader` callback. Return a tuple containing tightly packed, premultiplied RGBA8 bytes and dimensions, or `null` for an unavailable source. The default loader accepts uncompressed 24-bit and 32-bit TGA files through the configured file interface. Generated textures, including RmlUi glyph atlases, work without a loader.

For each frame:

1. Transition the color target to `RenderTarget` and bind its RTV to an open direct graphics command list. The target format and sample count must match the renderer's construction arguments.
2. Call `BeginFrame(commandList, width, height, signalValue, fence.CompletedValue)`, then invoke the RmlUi render operation and call `EndFrame()`.
3. Close and submit the list to the same queue used for all renderer frames. Signal the same fence with the strictly increasing `signalValue` after the list executes. Every begun frame must be submitted and signaled, including a frame with no draws; do not discard a recorded list.
4. Call `Collect(fence.CompletedValue)` as work finishes. Before disposing the renderer, end the frame, wait until the last promised value has completed, and call `Collect` with that value. Keep the device alive until after renderer disposal.

The renderer changes pipeline state, root signature, descriptor heap, vertex/index buffers, viewport, scissor and topology on the command list. Rebind the host's state before subsequent host draws. Calls must be serialized on the UI/render thread. Texture releases and per-draw upload buffers are retired against the host's fence; the host must report real completed values and keep submissions ordered on one queue. The target's state transitions, lifetime and synchronization remain the host's responsibility.

The renderer supports textured and untextured triangles, premultiplied alpha blending, rectangular scissor, column-major RmlUi transforms, and linear, radial and conic gradients including repeating variants. Gradient colors are premultiplied and the first 16 stops are used, matching the upstream Direct3D renderer. Gradient draw constants are retired against the host fence, so a compiled shader may be released after recording its draw. The built-in named `creation` shader is not implemented. Clip masks, layers and filters are not implemented. Texture data is sampled as RGBA8 UNorm with linear clamp filtering. Upload buffers and one shader-visible descriptor heap per texture favor straightforward lifetime handling over batching performance. MSAA quality is zero; use a matching target.
