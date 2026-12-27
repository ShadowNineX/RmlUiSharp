using Microsoft.Xna.Framework.Input;

namespace RmlUiSharp.MonoGame;

/// <summary>Forwards polled MonoGame input and host-provided text to an RmlUi context.</summary>
/// <param name="context">Context to receive input on its owning thread.</param>
public sealed class MonoGameInput(RmlContext context)
{
    private readonly RmlContext _context = context ?? throw new ArgumentNullException(nameof(context));
    private MouseState _mouse;
    private KeyboardState _keyboard;
    private bool _initialized;

    /// <summary>Forwards changes in mouse and keyboard state. The first call establishes a baseline.</summary>
    /// <param name="mouse">Current mouse state in context coordinates.</param>
    /// <param name="keyboard">Current keyboard state.</param>
    public void Update(MouseState mouse, KeyboardState keyboard) => Update(mouse, keyboard, false);

    /// <summary>Forwards polled input with an optional host-supplied Scroll Lock state.</summary>
    /// <param name="mouse">Current mouse state in context coordinates.</param>
    /// <param name="keyboard">Current keyboard state.</param>
    /// <param name="scrollLock">Whether Scroll Lock is active.</param>
    public void Update(MouseState mouse, KeyboardState keyboard, bool scrollLock)
    {
        var modifiers = Modifiers(keyboard, scrollLock);
        if (!_initialized)
        {
            _mouse = mouse;
            _keyboard = keyboard;
            _initialized = true;
            _context.MouseMove(mouse.X, mouse.Y, modifiers);
            return;
        }
        if (mouse.X != _mouse.X || mouse.Y != _mouse.Y) _context.MouseMove(mouse.X, mouse.Y, modifiers);
        Button(mouse.LeftButton, _mouse.LeftButton, RmlMouseButton.Left, modifiers);
        Button(mouse.RightButton, _mouse.RightButton, RmlMouseButton.Right, modifiers);
        Button(mouse.MiddleButton, _mouse.MiddleButton, RmlMouseButton.Middle, modifiers);
        Button(mouse.XButton1, _mouse.XButton1, RmlMouseButton.Extra1, modifiers);
        Button(mouse.XButton2, _mouse.XButton2, RmlMouseButton.Extra2, modifiers);
        if (mouse.ScrollWheelValue != _mouse.ScrollWheelValue || mouse.HorizontalScrollWheelValue != _mouse.HorizontalScrollWheelValue)
            _context.MouseWheel(-((float)mouse.ScrollWheelValue - _mouse.ScrollWheelValue) / 120,
                -((float)mouse.HorizontalScrollWheelValue - _mouse.HorizontalScrollWheelValue) / 120, modifiers);
        foreach (var key in _keyboard.GetPressedKeys())
            if (!keyboard.IsKeyDown(key) && MapKey(key) is { } mapped) _context.KeyUp(mapped, modifiers);
        foreach (var key in keyboard.GetPressedKeys())
            if (!_keyboard.IsKeyDown(key) && MapKey(key) is { } mapped) _context.KeyDown(mapped, modifiers);
        _mouse = mouse;
        _keyboard = keyboard;
    }

    private void Button(ButtonState current, ButtonState previous, RmlMouseButton button, RmlModifiers modifiers)
    {
        if (current == previous) return;
        if (current == ButtonState.Pressed) _context.MouseDown(button, modifiers);
        else _context.MouseUp(button, modifiers);
    }

    /// <summary>Forwards text supplied by the window's text input event.</summary>
    /// <param name="text">Text to insert, including composed characters.</param>
    /// <returns>Whether the input may propagate to the host.</returns>
    public bool TextInput(string text) => _context.TextInput(text);

    /// <summary>Notifies RmlUi that the pointer left the window.</summary>
    /// <returns>Whether the input may propagate to the host.</returns>
    public bool MouseLeave() => _context.MouseLeave();

    /// <summary>Maps a supported MonoGame key to its RmlUi identifier.</summary>
    /// <param name="key">MonoGame key.</param>
    /// <returns>The mapped key, or null if unsupported.</returns>
    public static RmlKey? MapKey(Keys key)
    {
        if (key >= Keys.A && key <= Keys.Z) return (RmlKey)((int)RmlKey.A + (key - Keys.A));
        if (key >= Keys.D0 && key <= Keys.D9) return (RmlKey)((int)RmlKey.D0 + (key - Keys.D0));
        if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return (RmlKey)((int)RmlKey.NumPad0 + (key - Keys.NumPad0));
        if (key >= Keys.F1 && key <= Keys.F24) return (RmlKey)((int)RmlKey.F1 + (key - Keys.F1));
        return key switch
        {
            Keys.Space => RmlKey.Space, Keys.Back => RmlKey.Backspace, Keys.Tab => RmlKey.Tab,
            Keys.Enter => RmlKey.Enter, Keys.Escape => RmlKey.Escape, Keys.Delete => RmlKey.Delete,
            Keys.Insert => RmlKey.Insert, Keys.Home => RmlKey.Home, Keys.End => RmlKey.End,
            Keys.PageUp => RmlKey.PageUp, Keys.PageDown => RmlKey.PageDown,
            Keys.Left => RmlKey.Left, Keys.Right => RmlKey.Right, Keys.Up => RmlKey.Up, Keys.Down => RmlKey.Down,
            Keys.LeftShift => RmlKey.LeftShift, Keys.RightShift => RmlKey.RightShift,
            Keys.LeftControl => RmlKey.LeftControl, Keys.RightControl => RmlKey.RightControl,
            Keys.LeftAlt => RmlKey.LeftAlt, Keys.RightAlt => RmlKey.RightAlt,
            Keys.LeftWindows => RmlKey.LeftMeta, Keys.RightWindows => RmlKey.RightMeta,
            Keys.CapsLock => RmlKey.CapsLock, Keys.Pause => RmlKey.Pause, Keys.PrintScreen => RmlKey.PrintScreen,
            Keys.Select => RmlKey.Select, Keys.Print => RmlKey.Print, Keys.Execute => RmlKey.Execute,
            Keys.Help => RmlKey.Help, Keys.Apps => RmlKey.Apps, Keys.Sleep => RmlKey.Sleep,
            Keys.Multiply => RmlKey.Multiply, Keys.Add => RmlKey.Add, Keys.Separator => RmlKey.Separator,
            Keys.Subtract => RmlKey.Subtract, Keys.Decimal => RmlKey.Decimal, Keys.Divide => RmlKey.Divide,
            Keys.NumLock => RmlKey.NumLock, Keys.Scroll => RmlKey.ScrollLock,
            Keys.OemSemicolon => RmlKey.Oem1, Keys.OemPlus => RmlKey.OemPlus,
            Keys.OemComma => RmlKey.OemComma, Keys.OemMinus => RmlKey.OemMinus,
            Keys.OemPeriod => RmlKey.OemPeriod, Keys.OemQuestion => RmlKey.Oem2,
            Keys.OemTilde => RmlKey.Oem3, Keys.OemOpenBrackets => RmlKey.Oem4,
            Keys.OemPipe => RmlKey.Oem5, Keys.OemCloseBrackets => RmlKey.Oem6,
            Keys.OemQuotes => RmlKey.Oem7, Keys.Oem8 => RmlKey.Oem8, Keys.OemBackslash => RmlKey.Oem102,
            Keys.BrowserBack => RmlKey.BrowserBack, Keys.BrowserForward => RmlKey.BrowserForward,
            Keys.BrowserRefresh => RmlKey.BrowserRefresh, Keys.BrowserStop => RmlKey.BrowserStop,
            Keys.BrowserSearch => RmlKey.BrowserSearch, Keys.BrowserFavorites => RmlKey.BrowserFavorites,
            Keys.BrowserHome => RmlKey.BrowserHome, Keys.VolumeMute => RmlKey.VolumeMute,
            Keys.VolumeDown => RmlKey.VolumeDown, Keys.VolumeUp => RmlKey.VolumeUp,
            Keys.MediaNextTrack => RmlKey.MediaNextTrack, Keys.MediaPreviousTrack => RmlKey.MediaPreviousTrack,
            Keys.MediaStop => RmlKey.MediaStop, Keys.MediaPlayPause => RmlKey.MediaPlayPause,
            Keys.LaunchMail => RmlKey.LaunchMail, Keys.SelectMedia => RmlKey.LaunchMediaSelect,
            Keys.LaunchApplication1 => RmlKey.LaunchApp1, Keys.LaunchApplication2 => RmlKey.LaunchApp2,
            Keys.ImeConvert => RmlKey.Convert, Keys.ImeNoConvert => RmlKey.NonConvert,
            Keys.Kana => RmlKey.Kana, Keys.Kanji => RmlKey.Kanji, Keys.ProcessKey => RmlKey.ProcessKey,
            Keys.Attn => RmlKey.Attn, Keys.Crsel => RmlKey.CrSel, Keys.Exsel => RmlKey.ExSel,
            Keys.EraseEof => RmlKey.ErEof, Keys.Play => RmlKey.Play, Keys.Zoom => RmlKey.Zoom,
            Keys.Pa1 => RmlKey.Pa1, Keys.OemClear => RmlKey.OemClear,
            _ => null
        };
    }

    /// <summary>Gets active keyboard modifier flags.</summary>
    /// <param name="keyboard">Current keyboard state.</param>
    /// <returns>Active modifiers.</returns>
    public static RmlModifiers Modifiers(KeyboardState keyboard) => Modifiers(keyboard, false);

    /// <summary>Gets active keyboard modifier flags with a host-supplied Scroll Lock state.</summary>
    /// <param name="keyboard">Current keyboard state.</param>
    /// <param name="scrollLock">Whether Scroll Lock is active.</param>
    /// <returns>Active modifiers.</returns>
    public static RmlModifiers Modifiers(KeyboardState keyboard, bool scrollLock)
    {
        RmlModifiers result = 0;
        if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift)) result |= RmlModifiers.Shift;
        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl)) result |= RmlModifiers.Control;
        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)) result |= RmlModifiers.Alt;
        if (keyboard.IsKeyDown(Keys.LeftWindows) || keyboard.IsKeyDown(Keys.RightWindows)) result |= RmlModifiers.Meta;
        if (keyboard.CapsLock) result |= RmlModifiers.CapsLock;
        if (keyboard.NumLock) result |= RmlModifiers.NumLock;
        if (scrollLock) result |= RmlModifiers.ScrollLock;
        return result;
    }
}
