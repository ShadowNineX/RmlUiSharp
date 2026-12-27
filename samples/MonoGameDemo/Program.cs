using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using RmlUiSharp;
using RmlUiSharp.MonoGame;

using var game = new Demo();
game.Run();

sealed class Demo : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private MonoGameRenderer _renderer = null!;
    private RmlUi _ui = null!;
    private RmlContext _context = null!;
    private RmlDocument _document = null!;
    private MonoGameInput _input = null!;
    private char? _highSurrogate;

    public Demo()
    {
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 800, PreferredBackBufferHeight = 600 };
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
    }

    protected override void Initialize()
    {
        _renderer = new MonoGameRenderer(GraphicsDevice);
        _ui = RmlUi.CreateBuilder().WithRenderer(_renderer).Build();
        _ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"));
        _context = _ui.CreateContext("demo", GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        _document = _context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: LatoLatin; color: white; margin: 30px; }
            button { padding: 12px; background-color: #427ac4; color: white; }
            </style></head><body>
            <h1>RmlUiSharp + MonoGame</h1><p id="status">Click the button.</p>
            <button id="button">Click me</button>
            </body></rml>
            """).Show();
        int clicks = 0;
        _document["button"].On("click", _ => _document["status"].SetText($"Clicks {++clicks}"));
        _input = new MonoGameInput(_context);
        Window.TextInput += OnTextInput;
        base.Initialize();
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (char.IsHighSurrogate(e.Character)) { _highSurrogate = e.Character; return; }
        if (char.IsLowSurrogate(e.Character) && _highSurrogate is { } high)
            _input.TextInput(new string([high, e.Character]));
        else if (!char.IsControl(e.Character) && !char.IsSurrogate(e.Character))
            _input.TextInput(e.Character.ToString());
        _highSurrogate = null;
    }

    protected override void Update(GameTime gameTime)
    {
        if (IsActive)
        {
            var viewport = GraphicsDevice.Viewport;
            if (viewport.Width > 0 && viewport.Height > 0) _context.Resize(viewport.Width, viewport.Height);
            _input.Update(Mouse.GetState(), Keyboard.GetState());
            _context.Update();
        }
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(25, 30, 43));
        _context.Render();
        base.Draw(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Window.TextInput -= OnTextInput;
            _document?.Dispose();
            _context?.Dispose();
            _ui?.Dispose();
            _renderer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
