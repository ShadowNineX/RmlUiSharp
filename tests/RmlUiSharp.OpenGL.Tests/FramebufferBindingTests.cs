namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class FramebufferBindingTests
{
    [Fact]
    public unsafe void OpenGL3RestoresSeparateReadAndDrawFramebuffersAfterCompositing()
    {
        const uint framebuffer = 0x8D40, renderbuffer = 0x8D41, rgba8 = 0x8058, colorAttachment0 = 0x8CE0;
        const uint drawFramebuffer = 0x8CA9, readFramebuffer = 0x8CA8;
        const uint drawBinding = 0x8CA6, readBinding = 0x8CAA, framebufferComplete = 0x8CD5, color = 0x1800;

        using var graphics = TestGlContext.Create(modern: true);
        var renderer = new OpenGL3Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gl3-framebuffer", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:64px;height:64px;background-color:#ff0000"/></rml>
            """).Show();
        context.Update();

        var genFramebuffers = (delegate* unmanaged<int, uint*, void>)GetProc("glGenFramebuffers");
        var deleteFramebuffers = (delegate* unmanaged<int, uint*, void>)GetProc("glDeleteFramebuffers");
        var genRenderbuffers = (delegate* unmanaged<int, uint*, void>)GetProc("glGenRenderbuffers");
        var deleteRenderbuffers = (delegate* unmanaged<int, uint*, void>)GetProc("glDeleteRenderbuffers");
        var bindFramebuffer = (delegate* unmanaged<uint, uint, void>)GetProc("glBindFramebuffer");
        var bindRenderbuffer = (delegate* unmanaged<uint, uint, void>)GetProc("glBindRenderbuffer");
        var renderbufferStorage = (delegate* unmanaged<uint, uint, int, int, void>)GetProc("glRenderbufferStorage");
        var framebufferRenderbuffer = (delegate* unmanaged<uint, uint, uint, uint, void>)GetProc("glFramebufferRenderbuffer");
        var checkFramebuffer = (delegate* unmanaged<uint, uint>)GetProc("glCheckFramebufferStatus");
        var clearBuffer = (delegate* unmanaged<uint, int, float*, void>)GetProc("glClearBufferfv");

        uint* framebuffers = stackalloc uint[2];
        uint* renderbuffers = stackalloc uint[2];
        genFramebuffers(2, framebuffers);
        genRenderbuffers(2, renderbuffers);
        try
        {
            float* background = stackalloc float[4] { 0, 0, 0, 1 };
            for (int i = 0; i < 2; i++)
            {
                bindFramebuffer(framebuffer, framebuffers[i]);
                bindRenderbuffer(renderbuffer, renderbuffers[i]);
                renderbufferStorage(renderbuffer, rgba8, 64, 64);
                framebufferRenderbuffer(framebuffer, colorAttachment0, renderbuffer, renderbuffers[i]);
                Assert.Equal(framebufferComplete, checkFramebuffer(framebuffer));
                background[1] = 1 - i;
                background[2] = i;
                clearBuffer(color, 0, background);
            }
            bindFramebuffer(drawFramebuffer, framebuffers[0]);
            bindFramebuffer(readFramebuffer, framebuffers[1]);

            renderer.BeginFrame(64, 64);
            try { context.Render(); }
            finally { renderer.EndFrame(); }

            Assert.Equal((int)framebuffers[0], graphics.GetInteger(drawBinding));
            Assert.Equal((int)framebuffers[1], graphics.GetInteger(readBinding));
            Assert.Equal(((byte)0, (byte)0, (byte)255, (byte)255), graphics.ReadPixel());
            bindFramebuffer(readFramebuffer, framebuffers[0]);
            Assert.Equal(((byte)0, (byte)255, (byte)0, (byte)255), graphics.ReadPixel());
            bindFramebuffer(readFramebuffer, 0);
            var pixel = graphics.ReadPixel();
            Assert.Equal(((byte)255, (byte)0, (byte)0), (pixel.Red, pixel.Green, pixel.Blue));
        }
        finally
        {
            bindFramebuffer(framebuffer, 0);
            bindRenderbuffer(renderbuffer, 0);
            deleteFramebuffers(2, framebuffers);
            deleteRenderbuffers(2, renderbuffers);
        }

        nint GetProc(string name)
        {
            nint address = graphics.GetProcAddress(name);
            Assert.True(address > 3 || address < -1, $"OpenGL did not provide {name}.");
            return address;
        }
    }
}
