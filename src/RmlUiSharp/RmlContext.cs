using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A DOM and input context owned by an <see cref="RmlUi"/> session.</summary>
public sealed partial class RmlContext : IDisposable
{
    private readonly Dictionary<string, RmlDataModel> _dataModels = new(StringComparer.Ordinal);
    internal RmlUi Ui { get; }
    internal RmlDataModelRegistry DefaultDataRegistry { get; }
    /// <summary>Gets the native context name.</summary>
    public string Name { get; }
    /// <summary>Gets the effective renderer, or null when this context has no drawing backend.</summary>
    public IRmlRenderBackend? Renderer { get; }
    /// <summary>Gets whether this context or its owning session has been disposed.</summary>
    public bool IsDisposed { get => field || Ui.IsDisposed; private set; }

    internal RmlContext(RmlUi ui, string name, IRmlRenderBackend? renderer) =>
        (Ui, Name, Renderer, DefaultDataRegistry) = (ui, name, renderer ?? ui.Renderer, new(ui, 0));

    /// <summary>Creates a named data model owned by this context.</summary>
    /// <remarks>Bind variables before loading documents that reference the model.</remarks>
    /// <exception cref="EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public RmlDataModel CreateDataModel(string name) => CreateDataModel(name, allowMissingVariables: false);

    /// <summary>Creates a named data model owned by this context.</summary>
    /// <param name="name">The name documents use in their data-model attribute.</param>
    /// <param name="allowMissingVariables">Whether views can reference variables that will be bound later.</param>
    /// <remarks>
    /// Create the model before loading documents that reference it. With <paramref name="allowMissingVariables"/>
    /// enabled, unresolved view reads use native defaults without missing-variable warnings.
    /// Bind the variable and call <see cref="RmlDataModel.DirtyVariable"/> before updating the context.
    /// </remarks>
    /// <exception cref="EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public RmlDataModel CreateDataModel(string name, bool allowMissingVariables)
    {
        Guard();
        return CreateDataModelCore(name, DefaultDataRegistry, allowMissingVariables);
    }

    /// <summary>Creates a data model that uses an explicit registry owned by this session.</summary>
    /// <param name="name">The name documents use in their data-model attribute.</param>
    /// <param name="registry">The shared register created with <see cref="RmlUi.CreateDataModelRegistry"/>.</param>
    /// <param name="allowMissingVariables">Whether views can reference variables that will be bound later.</param>
    /// <remarks>The context owns the model and its bound values. The session owns the registry and its definitions.</remarks>
    public RmlDataModel CreateDataModelWithRegistry(string name, RmlDataModelRegistry registry, bool allowMissingVariables = false)
    {
        Guard();
        ValidateDataModelRegistry(registry);
        return CreateDataModelCore(name, registry, allowMissingVariables);
    }

    private void ValidateDataModelRegistry(RmlDataModelRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (!ReferenceEquals(registry.Ui, Ui))
            throw new ArgumentException("The data model registry belongs to another RmlUi session.", nameof(registry));
    }

    private RmlDataModel CreateDataModelCore(string name, RmlDataModelRegistry registry, bool allowMissingVariables)
    {
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        var id = registry.Id != 0
            ? Native.ModelCreateWithRegistry(Name, name, registry.Id, allowMissingVariables)
            : allowMissingVariables ? Native.ModelCreateAllowMissing(Name, name) : Native.ModelCreate(Name, name);
        try
        {
            Ui.Check(id);
            var model = new RmlDataModel(this, name, id, registry);
            _dataModels.Add(name, model);
            return model;
        }
        catch when (id > 0)
        {
            Ui.DiscardModel(id);
            throw;
        }
    }

    /// <summary>Finds a C#-created model by name, or returns null when it is absent.</summary>
    /// <remarks>Models created directly by native extensions are not included.</remarks>
    public RmlDataModel? GetDataModel(string name)
    {
        Guard();
        return _dataModels.GetValueOrDefault(RmlUi.Name(name));
    }

    /// <summary>Returns a snapshot of the C#-created models in this context, keyed by name.</summary>
    /// <remarks>Models created directly by native extensions are not included.</remarks>
    public IReadOnlyDictionary<string, RmlDataModel> GetDataModels()
    {
        Guard();
        return new Dictionary<string, RmlDataModel>(_dataModels, StringComparer.Ordinal);
    }

    /// <summary>Returns a read-only snapshot of data model names in this context, sorted using ordinal comparison.</summary>
    /// <remarks>Includes all models registered in the native context, including models created by extensions such as Lua.</remarks>
    /// <exception cref="DecoderFallbackException">A model name contains invalid UTF-8.</exception>
    public IReadOnlyList<string> GetDataModelNames()
    {
        Guard();
        return Callbacks.DataModelNamesSnapshot(Ui, Name);
    }

    /// <summary>Returns a read-only snapshot of a native model's bound root variable names and kinds, or null if the model is absent.</summary>
    /// <param name="modelName">The exact native model name, which can be empty for models created by an extension.</param>
    /// <remarks>Includes models created by extensions such as Lua. The snapshot does not evaluate variable getters and stays valid after model removal.</remarks>
    /// <exception cref="EncoderFallbackException">The model name contains invalid UTF-16.</exception>
    public IReadOnlyDictionary<string, RmlDataVariableKind>? GetDataModelVariableKinds(string modelName)
    {
        Guard();
        return Callbacks.DataVariableKindsSnapshot(Ui, Name, RmlUi.Utf8Text(modelName));
    }

    /// <summary>Removes a C#-created model by name, returning whether it existed.</summary>
    /// <remarks>This disposes the model and detaches its bindings from documents.</remarks>
    public bool RemoveDataModel(string name)
    {
        Guard();
        if (!_dataModels.TryGetValue(RmlUi.Name(name), out var model)) return false;
        model.Dispose();
        return true;
    }

    /// <summary>Removes the current native data model registered under an exact name in this context.</summary>
    /// <param name="name">The case-sensitive native name. Names supplied by native extensions can be empty.</param>
    /// <returns>True when the model was removed, or false if there was no matching model.</returns>
    /// <remarks>Includes C#-created models and models created by native extensions. Removal invalidates the
    /// model's bindings and detaches its views and controllers. If a managed teardown callback throws, the exception
    /// propagates after native removal.</remarks>
    /// <exception cref="EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public bool RemoveNativeDataModel(string name)
    {
        Guard();
        return Ui.Check(Native.RemoveNamedDataModel(Name, RmlUi.Utf8Text(name))) != 0;
    }

    private (int Width, int Height, float Scale, double Delay) Info()
    {
        Guard();
        Ui.Check(Native.ContextInfo(Name, out var width, out var height, out var scale, out var delay));
        return (width, height, scale, delay);
    }

    /// <summary>Gets the viewport dimensions in pixels.</summary>
    public (int Width, int Height) Dimensions { get { var info = Info(); return (info.Width, info.Height); } }
    /// <summary>Gets the density-independent pixel ratio.</summary>
    public float Scale => Info().Scale;
    /// <summary>Gets the upstream hint in seconds until the next requested update. Positive infinity means no update is scheduled.</summary>
    public double NextUpdateDelay => Info().Delay;
    /// <summary>Requests an update no later than the given delay in seconds.</summary>
    public RmlContext RequestNextUpdate(double delay)
    {
        Guard();
        if (!double.IsFinite(delay) || delay < 0) throw new ArgumentOutOfRangeException(nameof(delay));
        Ui.Check(Native.RequestUpdate(Name, delay));
        return this;
    }
    /// <summary>Gets whether the mouse is interacting with the context.</summary>
    public bool IsMouseInteracting { get { Guard(); return Ui.Check(Native.MouseInteracting(Name)) != 0; } }

    /// <summary>Creates an empty document using a native document instancer or a <see cref="RmlUi.RegisterDocumentRootTag(string)">registered root tag</see>.</summary>
    public RmlDocument CreateDocument(string instancer = "body")
    {
        Guard();
        return FinishLoading(Native.CreateDocument(Name, RmlUi.Name(instancer)));
    }

    /// <summary>Activates or deactivates a named RCSS media theme.</summary>
    public RmlContext SetTheme(string theme, bool active = true)
    {
        Guard(); Ui.Check(Native.Theme(Name, RmlUi.Utf8Name(theme), active)); return this;
    }

    /// <summary>Checks whether a named RCSS media theme is active.</summary>
    public bool IsThemeActive(string theme)
    {
        Guard(); return Ui.Check(Native.ThemeActive(Name, RmlUi.Utf8Name(theme))) != 0;
    }

    /// <summary>Enables or disables context-driven mouse cursor changes.</summary>
    public RmlContext EnableMouseCursor(bool enabled = true)
    {
        Guard(); Ui.Check(Native.Cursor(Name, enabled)); return this;
    }

    private unsafe bool ProcessTouches(ReadOnlySpan<RmlTouch> touches, int phase, RmlModifiers modifiers)
    {
        Guard();
        var ids = new nuint[touches.Length];
        var xs = new float[touches.Length];
        var ys = new float[touches.Length];
        for (var i = 0; i < touches.Length; i++)
        {
            var touch = touches[i];
            ValidateTouchCoordinate(touch.X, nameof(touches));
            ValidateTouchCoordinate(touch.Y, nameof(touches));
            ids[i] = touch.Id;
            xs[i] = touch.X;
            ys[i] = touch.Y;
        }
        fixed (nuint* id = ids)
        fixed (float* x = xs)
        fixed (float* y = ys)
            return Process(Native.Touch(Name, phase, id, x, y, (nuint)ids.Length, (int)modifiers));
    }

    private static void ValidateTouchCoordinate(float coordinate, string parameterName)
    {
        // RmlUi converts touch positions to int for pointer events. Widen before comparing
        // so int.MaxValue does not round up to 2^31.
        if (!float.IsFinite(coordinate) || (double)coordinate < int.MinValue || (double)coordinate > int.MaxValue)
            throw new ArgumentOutOfRangeException(parameterName, coordinate, "Touch coordinates must fit within signed 32-bit pixel coordinates.");
    }

    /// <summary>Processes the supplied touch points as presses. Returns true when no touch points interact with an element.</summary>
    public bool TouchStart(ReadOnlySpan<RmlTouch> touches, RmlModifiers modifiers = default) => ProcessTouches(touches, 0, modifiers);
    /// <summary>Processes the supplied touch points as movements. Returns true when no touch points interact with an element.</summary>
    public bool TouchMove(ReadOnlySpan<RmlTouch> touches, RmlModifiers modifiers = default) => ProcessTouches(touches, 1, modifiers);
    /// <summary>Processes the supplied touch points as releases. Returns true when no touch points interact with an element.</summary>
    public bool TouchEnd(ReadOnlySpan<RmlTouch> touches, RmlModifiers modifiers = default) => ProcessTouches(touches, 2, modifiers);
    /// <summary>Processes cancellation of the supplied touch points. Returns true when no touch points interact with an element.</summary>
    public bool TouchCancel(ReadOnlySpan<RmlTouch> touches) => ProcessTouches(touches, 3, default);

    internal void Guard()
    {
        Ui.Guard();
        ObjectDisposedException.ThrowIf(IsDisposed, this);
    }

    internal static void ValidateSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    }

    /// <summary>Changes the context viewport size.</summary>
    /// <param name="width">Width in pixels, greater than zero.</param>
    /// <param name="height">Height in pixels, greater than zero.</param>
    /// <returns>This context.</returns>
    public RmlContext Resize(int width, int height)
    {
        Guard();
        ValidateSize(width, height);
        Ui.Check(Native.Resize(Name, width, height));
        return this;
    }

    /// <summary>Sets the device scale ratio used for layout and rendering.</summary>
    /// <param name="ratio">Finite positive scale ratio.</param>
    /// <returns>This context.</returns>
    public RmlContext SetScale(float ratio)
    {
        Guard();
        if (!float.IsFinite(ratio) || ratio <= 0)
            throw new ArgumentOutOfRangeException(nameof(ratio));
        Ui.Check(Native.Scale(Name, ratio));
        return this;
    }

    /// <summary>Advances layout and queues events generated by the update.</summary>
    /// <returns>This context.</returns>
    public RmlContext Update()
    {
        Guard();
        foreach (var model in _dataModels.Values) model.ApplyNotifications();
        Ui.Check(Native.Update(Name));
        Ui.DispatchEvents();
        return this;
    }

    /// <summary>Renders this context through the configured renderer.</summary>
    /// <returns>This context.</returns>
    public RmlContext Render()
    {
        Guard();
        if (Renderer is null)
            throw new InvalidOperationException("Configure a renderer with WithRenderer or pass one to CreateContext before rendering.");
        Ui.Check(Native.Render(Name));
        return this;
    }

    private string InputTarget
    {
        get { Guard(); return Name; }
    }

    private bool Process(long result)
    {
        var propagate = Ui.Check(result) != 0;
        Ui.DispatchEvents();
        return propagate;
    }

    /// <summary>Reports pointer movement.</summary>
    /// <param name="x">Pointer x coordinate in pixels.</param>
    /// <param name="y">Pointer y coordinate in pixels.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi reports no mouse interaction after handling the movement.</returns>
    public bool MouseMove(int x, int y, RmlModifiers modifiers = default) =>
        Process(Native.MouseMove(InputTarget, x, y, (int)modifiers));

    /// <summary>Reports a pointer button press.</summary>
    /// <param name="button">Pressed button.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi reports no mouse interaction after handling the press.</returns>
    public bool MouseDown(RmlMouseButton button = RmlMouseButton.Left, RmlModifiers modifiers = default) =>
        MouseDown((int)button, modifiers);

    /// <summary>Reports a pointer button press using a native RmlUi button index.</summary>
    /// <param name="button">Button index. RmlUi uses 0 for left, 1 for right and 2 for middle.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi reports no mouse interaction after handling the press.</returns>
    public bool MouseDown(int button, RmlModifiers modifiers = default) =>
        Process(Native.MouseButton(InputTarget, button, true, (int)modifiers));

    /// <summary>Reports a pointer button release.</summary>
    /// <param name="button">Released button.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi reports no mouse interaction before handling the release.</returns>
    public bool MouseUp(RmlMouseButton button = RmlMouseButton.Left, RmlModifiers modifiers = default) =>
        MouseUp((int)button, modifiers);

    /// <summary>Reports a pointer button release using a native RmlUi button index.</summary>
    /// <param name="button">Button index. RmlUi uses 0 for left, 1 for right and 2 for middle.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi reports no mouse interaction before handling the release.</returns>
    public bool MouseUp(int button, RmlModifiers modifiers = default) =>
        Process(Native.MouseButton(InputTarget, button, false, (int)modifiers));

    /// <summary>Reports wheel motion.</summary>
    /// <param name="y">Vertical wheel delta.</param>
    /// <param name="x">Horizontal wheel delta.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>True when RmlUi leaves the wheel input unhandled. False when a listener stops propagation,
    /// the wheel cancels autoscroll, or RmlUi finds a scrollable container.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="y"/> or <paramref name="x"/> is not finite.</exception>
    public bool MouseWheel(float y, float x = 0, RmlModifiers modifiers = default)
    {
        if (!float.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        if (!float.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        return Process(Native.Wheel(InputTarget, x, y, (int)modifiers));
    }

    /// <summary>Reports that the pointer left the context.</summary>
    /// <returns><see langword="true"/> when no document interaction remains after clearing hover.</returns>
    public bool MouseLeave() => Process(Native.MouseLeave(InputTarget));
    /// <summary>Reports a key press.</summary>
    /// <param name="key">Pressed key identifier.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>Whether the event propagated.</returns>
    public bool KeyDown(RmlKey key, RmlModifiers modifiers = default) =>
        Process(Native.Key(InputTarget, (int)key, true, (int)modifiers));

    /// <summary>Reports a key release.</summary>
    /// <param name="key">Released key identifier.</param>
    /// <param name="modifiers">Active keyboard modifiers.</param>
    /// <returns>Whether the event propagated.</returns>
    public bool KeyUp(RmlKey key, RmlModifiers modifiers = default) =>
        Process(Native.Key(InputTarget, (int)key, false, (int)modifiers));

    /// <summary>Reports committed text input.</summary>
    /// <param name="text">Text to insert, not a key name.</param>
    /// <returns>Whether the event propagated.</returns>
    public bool TextInput(string text) => Process(Native.TextInput(InputTarget, RmlUi.Utf8Text(text)));

    /// <summary>Reports a single committed Unicode scalar, including supplementary characters.</summary>
    public bool TextInput(Rune character)
    {
        ArgumentOutOfRangeException.ThrowIfZero(character.Value, nameof(character));
        return Process(Native.TextInputCharacter(InputTarget, character.Value));
    }

    /// <summary>Reports a single non-surrogate character. Use a rune or string for a surrogate pair.</summary>
    public bool TextInput(char character) => TextInput(new Rune(character));

    /// <summary>Reports one byte using RmlUi's ASCII overload. Values above 127 return false.</summary>
    public bool TextInput(byte ascii)
    {
        ArgumentOutOfRangeException.ThrowIfZero(ascii);
        return Process(Native.TextInputAscii(InputTarget, ascii));
    }

    internal void ClearDocuments()
    {
        _documents.Clear();
    }

    /// <summary>Removes this context and invalidates its documents and elements.</summary>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        Guard();
        var result = Native.Remove(Name);
        if (result >= 0)
        {
            IsDisposed = true;
            ClearDocuments();
            Ui.ForgetContext(Name);
            DetachProperties();
        }
        Ui.Check(result);
    }
}

/// <summary>A touch identifier and position in context coordinates, within the signed 32-bit pixel range.</summary>
public readonly record struct RmlTouch(nuint Id, float X, float Y);

/// <summary>Common RmlUi pointer button indices. Other native button indices can be passed as integers.</summary>
public enum RmlMouseButton
{
    /// <summary>Primary or left button.</summary>
    Left,
    /// <summary>Secondary or right button.</summary>
    Right,
    /// <summary>Middle button.</summary>
    Middle,
    /// <summary>First extra pointer button, conventionally index 3.</summary>
    Extra1,
    /// <summary>Second extra pointer button, conventionally index 4.</summary>
    Extra2
}

/// <summary>Bit flags describing active keyboard modifiers and lock keys.</summary>
[Flags]
public enum RmlModifiers
{
    /// <summary>No modifiers.</summary>
    None = 0,
    /// <summary>Control key.</summary>
    Control = 1,
    /// <summary>Shift key.</summary>
    Shift = 2,
    /// <summary>Alt key.</summary>
    Alt = 4,
    /// <summary>Meta or command key.</summary>
    Meta = 8,
    /// <summary>Caps Lock is active.</summary>
    CapsLock = 16,
    /// <summary>Num Lock is active.</summary>
    NumLock = 32,
    /// <summary>Scroll Lock is active.</summary>
    ScrollLock = 64
}

/// <summary>RmlUi key identifiers, including the reserved range for application-defined keys.</summary>
public enum RmlKey : byte
{
    /// <summary>Unknown key.</summary>
    Unknown,
    /// <summary>Space bar.</summary>
    Space,
    /// <summary>Digit 0.</summary>
    D0,
    /// <summary>Digit 1.</summary>
    D1,
    /// <summary>Digit 2.</summary>
    D2,
    /// <summary>Digit 3.</summary>
    D3,
    /// <summary>Digit 4.</summary>
    D4,
    /// <summary>Digit 5.</summary>
    D5,
    /// <summary>Digit 6.</summary>
    D6,
    /// <summary>Digit 7.</summary>
    D7,
    /// <summary>Digit 8.</summary>
    D8,
    /// <summary>Digit 9.</summary>
    D9,
    /// <summary>Letter A.</summary>
    A,
    /// <summary>Letter B.</summary>
    B,
    /// <summary>Letter C.</summary>
    C,
    /// <summary>Letter D.</summary>
    D,
    /// <summary>Letter E.</summary>
    E,
    /// <summary>Letter F.</summary>
    F,
    /// <summary>Letter G.</summary>
    G,
    /// <summary>Letter H.</summary>
    H,
    /// <summary>Letter I.</summary>
    I,
    /// <summary>Letter J.</summary>
    J,
    /// <summary>Letter K.</summary>
    K,
    /// <summary>Letter L.</summary>
    L,
    /// <summary>Letter M.</summary>
    M,
    /// <summary>Letter N.</summary>
    N,
    /// <summary>Letter O.</summary>
    O,
    /// <summary>Letter P.</summary>
    P,
    /// <summary>Letter Q.</summary>
    Q,
    /// <summary>Letter R.</summary>
    R,
    /// <summary>Letter S.</summary>
    S,
    /// <summary>Letter T.</summary>
    T,
    /// <summary>Letter U.</summary>
    U,
    /// <summary>Letter V.</summary>
    V,
    /// <summary>Letter W.</summary>
    W,
    /// <summary>Letter X.</summary>
    X,
    /// <summary>Letter Y.</summary>
    Y,
    /// <summary>Letter Z.</summary>
    Z,
    /// <summary>US semicolon/colon key.</summary>
    Oem1 = 38,
    /// <summary>Equals/plus key.</summary>
    OemPlus = 39,
    /// <summary>Comma/less-than key.</summary>
    OemComma = 40,
    /// <summary>Minus/underscore key.</summary>
    OemMinus = 41,
    /// <summary>Period/greater-than key.</summary>
    OemPeriod = 42,
    /// <summary>Slash/question-mark key.</summary>
    Oem2 = 43,
    /// <summary>Grave accent/tilde key.</summary>
    Oem3 = 44,
    /// <summary>Left bracket key.</summary>
    Oem4 = 45,
    /// <summary>Backslash/pipe key.</summary>
    Oem5 = 46,
    /// <summary>Right bracket key.</summary>
    Oem6 = 47,
    /// <summary>Quote key.</summary>
    Oem7 = 48,
    /// <summary>Additional OEM key.</summary>
    Oem8 = 49,
    /// <summary>102-key keyboard extra OEM key.</summary>
    Oem102 = 50,
    /// <summary>Numeric keypad digit 0.</summary>
    NumPad0 = 51,
    /// <summary>Numeric keypad digit 1.</summary>
    NumPad1,
    /// <summary>Numeric keypad digit 2.</summary>
    NumPad2,
    /// <summary>Numeric keypad digit 3.</summary>
    NumPad3,
    /// <summary>Numeric keypad digit 4.</summary>
    NumPad4,
    /// <summary>Numeric keypad digit 5.</summary>
    NumPad5,
    /// <summary>Numeric keypad digit 6.</summary>
    NumPad6,
    /// <summary>Numeric keypad digit 7.</summary>
    NumPad7,
    /// <summary>Numeric keypad digit 8.</summary>
    NumPad8,
    /// <summary>Numeric keypad digit 9.</summary>
    NumPad9,
    /// <summary>Numeric keypad Enter.</summary>
    NumPadEnter,
    /// <summary>Numeric keypad multiply.</summary>
    Multiply = 62,
    /// <summary>Numeric keypad add.</summary>
    Add = 63,
    /// <summary>Numeric keypad separator.</summary>
    Separator = 64,
    /// <summary>Numeric keypad subtract.</summary>
    Subtract = 65,
    /// <summary>Numeric keypad decimal.</summary>
    Decimal = 66,
    /// <summary>Numeric keypad divide.</summary>
    Divide = 67,
    /// <summary>NEC keypad equals key.</summary>
    OemNecEqual = 68,
    /// <summary>Backspace key.</summary>
    Backspace = 69,
    /// <summary>Tab key.</summary>
    Tab,
    /// <summary>Clear key.</summary>
    Clear,
    /// <summary>Enter key.</summary>
    Enter,
    /// <summary>Pause key.</summary>
    Pause,
    /// <summary>Caps Lock key.</summary>
    CapsLock,
    /// <summary>IME Kana mode.</summary>
    Kana = 75,
    /// <summary>IME Hangul mode.</summary>
    Hangul = 76,
    /// <summary>IME Junja mode.</summary>
    Junja = 77,
    /// <summary>IME final mode.</summary>
    Final = 78,
    /// <summary>IME Hanja mode.</summary>
    Hanja = 79,
    /// <summary>IME Kanji mode.</summary>
    Kanji = 80,
    /// <summary>Escape key.</summary>
    Escape = 81,
    /// <summary>IME convert key.</summary>
    Convert = 82,
    /// <summary>IME non-convert key.</summary>
    NonConvert = 83,
    /// <summary>IME accept key.</summary>
    Accept = 84,
    /// <summary>IME mode-change key.</summary>
    ModeChange = 85,
    /// <summary>Page Up key.</summary>
    PageUp = 86,
    /// <summary>Page Down key.</summary>
    PageDown,
    /// <summary>End key.</summary>
    End,
    /// <summary>Home key.</summary>
    Home,
    /// <summary>Left arrow.</summary>
    Left,
    /// <summary>Up arrow.</summary>
    Up,
    /// <summary>Right arrow.</summary>
    Right,
    /// <summary>Down arrow.</summary>
    Down,
    /// <summary>Select key.</summary>
    Select = 94,
    /// <summary>Print key.</summary>
    Print = 95,
    /// <summary>Execute key.</summary>
    Execute = 96,
    /// <summary>Print Screen key.</summary>
    PrintScreen = 97,
    /// <summary>Insert key.</summary>
    Insert,
    /// <summary>Delete key.</summary>
    Delete,
    /// <summary>Help key.</summary>
    Help = 100,
    /// <summary>Left Windows key.</summary>
    LeftWindows = 101,
    /// <summary>Right Windows key.</summary>
    RightWindows = 102,
    /// <summary>Applications menu key.</summary>
    Apps = 103,
    /// <summary>Power key.</summary>
    Power = 104,
    /// <summary>Sleep key.</summary>
    Sleep = 105,
    /// <summary>Wake key.</summary>
    Wake = 106,
    /// <summary>Function key F1.</summary>
    F1 = 107,
    /// <summary>Function key F2.</summary>
    F2,
    /// <summary>Function key F3.</summary>
    F3,
    /// <summary>Function key F4.</summary>
    F4,
    /// <summary>Function key F5.</summary>
    F5,
    /// <summary>Function key F6.</summary>
    F6,
    /// <summary>Function key F7.</summary>
    F7,
    /// <summary>Function key F8.</summary>
    F8,
    /// <summary>Function key F9.</summary>
    F9,
    /// <summary>Function key F10.</summary>
    F10,
    /// <summary>Function key F11.</summary>
    F11,
    /// <summary>Function key F12.</summary>
    F12,
    /// <summary>Function key F13.</summary>
    F13 = 119,
    /// <summary>Function key F14.</summary>
    F14,
    /// <summary>Function key F15.</summary>
    F15,
    /// <summary>Function key F16.</summary>
    F16,
    /// <summary>Function key F17.</summary>
    F17,
    /// <summary>Function key F18.</summary>
    F18,
    /// <summary>Function key F19.</summary>
    F19,
    /// <summary>Function key F20.</summary>
    F20,
    /// <summary>Function key F21.</summary>
    F21,
    /// <summary>Function key F22.</summary>
    F22,
    /// <summary>Function key F23.</summary>
    F23,
    /// <summary>Function key F24.</summary>
    F24,
    /// <summary>Num Lock key.</summary>
    NumLock = 131,
    /// <summary>Scroll Lock key.</summary>
    ScrollLock = 132,
    /// <summary>Fujitsu dictionary key.</summary>
    OemFjJisho = 133,
    /// <summary>Fujitsu unregister-word key.</summary>
    OemFjMasshou = 134,
    /// <summary>Fujitsu register-word key.</summary>
    OemFjTouroku = 135,
    /// <summary>Fujitsu left OYAYUBI key.</summary>
    OemFjLoya = 136,
    /// <summary>Fujitsu right OYAYUBI key.</summary>
    OemFjRoya = 137,
    /// <summary>Left Shift key.</summary>
    LeftShift = 138,
    /// <summary>Right Shift key.</summary>
    RightShift,
    /// <summary>Left Control key.</summary>
    LeftControl,
    /// <summary>Right Control key.</summary>
    RightControl,
    /// <summary>Left Alt key.</summary>
    LeftAlt,
    /// <summary>Right Alt key.</summary>
    RightAlt,
    /// <summary>Browser Back key.</summary>
    BrowserBack = 144,
    /// <summary>Browser Forward key.</summary>
    BrowserForward,
    /// <summary>Browser Refresh key.</summary>
    BrowserRefresh,
    /// <summary>Browser Stop key.</summary>
    BrowserStop,
    /// <summary>Browser Search key.</summary>
    BrowserSearch,
    /// <summary>Browser Favorites key.</summary>
    BrowserFavorites,
    /// <summary>Browser Home key.</summary>
    BrowserHome,
    /// <summary>Volume mute key.</summary>
    VolumeMute,
    /// <summary>Volume down key.</summary>
    VolumeDown,
    /// <summary>Volume up key.</summary>
    VolumeUp,
    /// <summary>Next media track key.</summary>
    MediaNextTrack,
    /// <summary>Previous media track key.</summary>
    MediaPreviousTrack,
    /// <summary>Media stop key.</summary>
    MediaStop,
    /// <summary>Media play/pause key.</summary>
    MediaPlayPause,
    /// <summary>Launch mail key.</summary>
    LaunchMail,
    /// <summary>Launch media selector key.</summary>
    LaunchMediaSelect,
    /// <summary>Launch application 1 key.</summary>
    LaunchApp1,
    /// <summary>Launch application 2 key.</summary>
    LaunchApp2,
    /// <summary>OEM AX key.</summary>
    OemAx,
    /// <summary>ICO help key.</summary>
    IcoHelp,
    /// <summary>ICO 00 key.</summary>
    Ico00,
    /// <summary>IME process key.</summary>
    ProcessKey,
    /// <summary>ICO clear key.</summary>
    IcoClear,
    /// <summary>Attention key.</summary>
    Attn,
    /// <summary>Cursor select key.</summary>
    CrSel,
    /// <summary>Extend selection key.</summary>
    ExSel,
    /// <summary>Erase EOF key.</summary>
    ErEof,
    /// <summary>Play key.</summary>
    Play,
    /// <summary>Zoom key.</summary>
    Zoom,
    /// <summary>PA1 key.</summary>
    Pa1,
    /// <summary>OEM clear key.</summary>
    OemClear,
    /// <summary>Left Meta key.</summary>
    LeftMeta = 175,
    /// <summary>Right Meta key.</summary>
    RightMeta,
    /// <summary>First value reserved for custom keys.</summary>
    FirstCustomKey = 177,
    /// <summary>Last value reserved for custom keys.</summary>
    LastCustomKey = 250
}
