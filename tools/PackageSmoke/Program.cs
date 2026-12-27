using System.Collections.ObjectModel;
using System.Numerics;
using RmlUiSharp;

var renderer = new SmokeRenderer();
var builder = RmlUi.CreateBuilder().WithRenderer(renderer);
#if SMOKE_EXTENSIONS
builder.WithSvg().WithLottie().WithLua();
#endif
using var ui = builder.Build();
using var context = ui.CreateContext("package-smoke", 128, 128);
using (var view = context.LoadViewFromMemory("""
    <rml><body data-model="menu"><button id="ready"/><p id="status">{{status}}</p><p id="score">{{players[0].score}}</p></body></rml>
    """, new Menu()).Show())
{
    context.Update();
    if (view.Document["status"].TextContent != "Waiting") throw new InvalidOperationException("The generated property lost its initializer.");
    view.ViewModel.Players[0].Score = 42;
    view.Document["ready"].Click();
    context.Update();
    if (view.Document["score"].TextContent != "42") throw new InvalidOperationException("The generated row binding did not refresh.");
    if (view.Document["status"].TextContent != "Ready") throw new InvalidOperationException("The generated setter did not refresh the view.");
}
#if SMOKE_EXTENSIONS
File.WriteAllText("smoke-animation.json", """
    {"v":"5.7.4","fr":24,"ip":0,"op":24,"w":16,"h":16,"layers":[
     {"ty":1,"ind":1,"ip":0,"op":24,"st":0,"sw":16,"sh":16,"sc":"#ff0000",
      "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[0,0,0]},
      "a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
    """);
const string extensions = """
    <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><rect width="16" height="16" fill="#ff0000" /></svg><button id="button" onclick="document.title = 'after'"></button>
    <lottie src="smoke-animation.json" style="display:block;width:16px;height:16px"></lottie>
    """;
#else
const string extensions = "";
#endif
using var document = context.LoadDocumentFromMemory(
    "<rml><head><title>before</title></head><body><div style='display:block;width:32px;height:32px;background-color:#ff0000'></div>" + extensions + "</body></rml>",
    Path.Combine(Directory.GetCurrentDirectory(), "smoke.rml").Replace('\\', '/')).Show();
context.Update().Render();
if (renderer.Draws == 0) throw new InvalidOperationException("The package produced no draw calls.");
#if SMOKE_EXTENSIONS
document["button"].Click();
if (document.Title != "after") throw new InvalidOperationException("Lua event did not execute.");
if (renderer.GeneratedTextures < 2) throw new InvalidOperationException("SVG and Lottie did not both produce textures.");
#endif
Console.WriteLine($"Package smoke passed: RmlUi {ui.Version}, {renderer.Draws} draw calls.");

[RmlModel("menu")]
sealed partial class Menu
{
    [RmlBind] public partial string Status { get; private set; } = "Waiting";
    [RmlBind] public partial ObservableCollection<Player> Players { get; set; } = [new()];
    [RmlOn("click", "#ready")] public void Ready() => Status = "Ready";
}

sealed partial class Player
{
    [RmlBind] public partial int Score { get; set; }
}

sealed class SmokeRenderer : IRmlRenderer
{
    public int Draws { get; private set; }
    public int GeneratedTextures { get; private set; }
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (width <= 0 || height <= 0 || pixels.Length != width * height * 4) throw new InvalidOperationException("Invalid generated texture.");
        return (nuint)(++GeneratedTextures);
    }
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
    {
        if (!vertices.IsEmpty && !indices.IsEmpty) Draws++;
    }
}
