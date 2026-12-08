using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Arcade;

internal sealed unsafe partial class Sdl : IDisposable
{
    public const int Enter = 9, Escape = 10, Refresh = 11, Pause = 15, Screenshot = 16, ToggleScanlines = 17;
    private const string Library = "SDL3", CabinetTitle = "Arcade";
    private const ulong WindowFullscreen = 0x1, WindowBorderless = 0x10, WindowResizable = 0x20;
    private const int MenuWidth = 1024, MenuHeight = 768;
    private const float AttractGameHeight = 0.88f;
    private const int KeyA = 4, KeyC = 6, KeyD = 7, KeyF = 9, KeyG = 10, KeyI = 12, KeyJ = 13, KeyK = 14, KeyL = 15;
    private const int KeyO = 18, KeyQ = 20, KeyR = 21, KeyS = 22, KeyU = 24, KeyW = 26, KeyZ = 29, KeyF1 = 58, KeyF6 = 63, LeftCtrl = 224, RightCtrl = 228;
    private const ushort CtrlModifier = 0x00c0;
    private const uint Argb8888 = 0x16362004;
    private const uint AlphaBlend = 1;
    private const uint GamepadSubsystem = 0x2000, JoystickAdded = 0x605, JoystickRemoved = 0x606;
    private const uint WindowFocusLost = 0x20f, WindowClose = 0x210, KeyDownEvent = 0x300, KeyUpEvent = 0x301;
    private const uint MouseMotion = 0x400, MouseDownEvent = 0x401, MouseWheel = 0x403;
    private const uint JoystickButtonDown = 0x603, GamepadAxisMotion = 0x650, GamepadButtonDown = 0x651;
    private static readonly int[] Scancodes = [82, 81, 80, 79, KeyZ, 27, 30, 31, 34, 40, 41, 62, 18, 19, 23];
    private static readonly (ControlIcons Icon, string File)[] ControlIconFiles =
    [
        (ControlIcons.Button, "button"),
        (ControlIcons.Joystick, "joystick"),
        (ControlIcons.DualStick, "dual-stick"),
        (ControlIcons.Mouse, "mouse")
    ];
    private nint window, renderer, texture, backdrop, audio;
    private bool audioMuted;
    private int textureWidth, textureHeight;
    private readonly uint windowId;
    private nint joystick, gamepad;
    private int joystickAxes, joystickButtons;
    private bool joystickHasHat, pauseChord;
    private bool screenshotChord, attractChord, relativeMouse;
    private bool gamepadDipHeld, gamepadMuteHeld;
    private uint gamepadShortcuts;
    private uint controlKeyPresses;
    private readonly TrackField.RunButtons trackRunButtons = new();
    private bool captureTrackRunKeys;
    private nint menuBackground;
    private nint[] banners = [];
    private readonly nint[] controlIcons = new nint[ControlIconFiles.Length];

    public bool MuteAction { get; private set; }
    public bool ControlsPanelAction { get; private set; }
    public bool StartAttractAction { get; private set; }
    public bool InputActivity { get; private set; }

    static Sdl() => NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, FindSdl);

    private static nint FindSdl(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Library)
            return 0;
        string? configured = Environment.GetEnvironmentVariable("ARCADE_SDL3");
        if (!string.IsNullOrWhiteSpace(configured))
            return NativeLibrary.Load(configured);

        string[] paths = OperatingSystem.IsMacOS()
            ? ["libSDL3.0.dylib", "/opt/homebrew/lib/libSDL3.0.dylib", "/usr/local/lib/libSDL3.0.dylib",
                "/Library/Frameworks/SDL3.framework/SDL3"]
            : OperatingSystem.IsWindows() ? ["SDL3.dll"] : ["libSDL3.so.0", "libSDL3.so"];
        foreach (var path in paths)
            if (NativeLibrary.TryLoad(path, assembly, searchPath, out nint handle))
                return handle;
        return 0;
    }

    public Sdl(bool windowed = false)
    {
        if (!SDL_Init(0x20))
            throw Error("SDL video");
        ulong flags = windowed ? WindowResizable : WindowFullscreen | WindowBorderless | WindowResizable;
        if (!SDL_CreateWindowAndRenderer(CabinetTitle, MenuWidth, MenuHeight, flags, out window, out renderer))
        {
            var error = Error("SDL window");
            Dispose();
            throw error;
        }

        windowId = SDL_GetWindowID(window);
        if (SDL_InitSubSystem(0x10))
        {
            var spec = new AudioSpec { Format = BitConverter.IsLittleEndian ? 0x8010u : 0x9010u,
                Channels = 1, Frequency = 48000 };
            audio = SDL_OpenAudioDeviceStream(0xffffffffu, &spec, 0, 0);
            if (audio != 0 && !SDL_ResumeAudioStreamDevice(audio))
            {
                SDL_DestroyAudioStream(audio);
                audio = 0;
            }
        }
        if (audio == 0)
            Console.Error.WriteLine("SDL audio is unavailable. The cabinet will run muted.");
        if (SDL_InitSubSystem(GamepadSubsystem))
            FindJoystick();
    }

    public bool PumpEvents(bool trackFieldPlaying = false)
    {
        if (trackFieldPlaying != captureTrackRunKeys)
        {
            trackRunButtons.Reset(trackFieldPlaying ? HeldTrackFieldRunKeys() : Controls.None);
            captureTrackRunKeys = trackFieldPlaying;
        }

        DipSwitchAction = false;
        MuteAction = false;
        ControlsPanelAction = false;
        StartAttractAction = false;
        InputActivity = false;
        controlKeyPresses = 0;
        SdlEvent data;
        bool joysticksChanged = false;
        while (SDL_PollEvent(&data))
        {
            if (data.Type == 0x100 || (data.Type == WindowClose && data.WindowId == windowId))
                return false;

            if (data.WindowId == windowId && data.Scancode == KeyA)
            {
                if (data.Type == KeyUpEvent)
                    attractChord = false;
                else if (data.Type == KeyDownEvent && (attractChord || (data.KeyModifiers & CtrlModifier) != 0))
                {
                    StartAttractAction |= !attractChord && data.KeyRepeat == 0;
                    attractChord = true;
                    continue;
                }
            }

            if ((data.WindowId == windowId && (data.Type is MouseMotion or MouseDownEvent or MouseWheel ||
                data.Type == KeyDownEvent && data.Scancode is not (LeftCtrl or RightCtrl))) ||
                data.Type is JoystickButtonDown or GamepadButtonDown ||
                (data.Type == GamepadAxisMotion && Math.Abs((int)data.AxisValue) > StickInput.DirectionDeadZone))
                InputActivity = true;

            if (captureTrackRunKeys && data.WindowId == windowId &&
                data.Type is KeyDownEvent or KeyUpEvent && data.KeyRepeat == 0)
            {
                if (data.Scancode == KeyZ)
                    trackRunButtons.Set(Controls.Fire, data.Type == KeyDownEvent);
                else if (data.Scancode == KeyC)
                    trackRunButtons.Set(Controls.Fire3, data.Type == KeyDownEvent);
            }

            bool dipEvent = DipSwitchesOpen && data.WindowId == dipWindowId;
            switch (data.Type)
            {
                case WindowClose when dipEvent:
                case KeyDownEvent when data.Scancode == KeyF1 && data.KeyRepeat == 0 &&
                    (dipEvent || data.WindowId == windowId):
                    DipSwitchAction = true;
                    break;
                case KeyDownEvent when data.WindowId == windowId && data.KeyRepeat == 0 &&
                    data.Scancode == KeyQ && (data.KeyModifiers & CtrlModifier) != 0:
                    MuteAction = true;
                    break;
                case KeyDownEvent when data.WindowId == windowId && data.KeyRepeat == 0 &&
                    data.Scancode == KeyK && (data.KeyModifiers & CtrlModifier) != 0:
                    ControlsPanelAction = true;
                    break;
                case KeyDownEvent when data.WindowId == windowId && data.KeyRepeat == 0:
                    int control = Array.IndexOf(Scancodes, data.Scancode, 0, Enter);
                    if (control >= 0)
                        controlKeyPresses |= 1u << control;
                    else if (data.Scancode == KeyC)
                        controlKeyPresses |= (uint)Controls.Fire3;
                    break;
                case WindowFocusLost when data.WindowId == windowId:
                    controlKeyPresses = 0;
                    attractChord = false;
                    trackRunButtons.Reset();
                    break;
                case MouseDownEvent when dipEvent && data.MouseButton == 1:
                    ClickDipSwitch(data.MouseX, data.MouseY);
                    break;
                case JoystickAdded or JoystickRemoved:
                    joysticksChanged = true;
                    break;
            }
        }
        if (joysticksChanged)
            FindJoystick();

        gamepadShortcuts = 0;
        if (GamepadDown(GamepadButton.Back)) gamepadShortcuts |= 1u << Escape;
        if (GamepadDown(GamepadButton.LeftStick)) gamepadShortcuts |= 1u << Pause;
        bool dip = GamepadDown(GamepadButton.North), mute = GamepadDown(GamepadButton.RightStick);
        DipSwitchAction |= dip && !gamepadDipHeld;
        MuteAction |= mute && !gamepadMuteHeld;
        (gamepadDipHeld, gamepadMuteHeld) = (dip, mute);

        bool showCursor = SDL_GetMouseFocus() != window;
        if (SDL_CursorVisible() != showCursor)
        {
            bool changed = showCursor ? SDL_ShowCursor() : SDL_HideCursor();
            if (!changed) throw Error("SDL mouse cursor");
        }

        return true;
    }

    public MouseInput GetMouseInput(GameDefinition? game)
    {
        bool useRelativeMouse = game?.RelativeMouse == true;
        if (relativeMouse != useRelativeMouse)
        {
            _ = SDL_SetWindowRelativeMouseMode(window, useRelativeMouse);
            relativeMouse = useRelativeMouse;
        }

        _ = SDL_GetRelativeMouseState(out float dx, out float dy);
        if (game?.UsesMouse != true || SDL_GetMouseFocus() != window ||
            !SDL_GetWindowSize(window, out int width, out int height) || width <= 0 || height <= 0)
            return default;

        uint buttons = SDL_GetMouseState(out float x, out float y);
        float aspect = game.DisplayAspect ?? (game.Rotation is 90 or 270
            ? (float)game.Height / game.Width : (float)game.Width / game.Height);
        float viewportWidth = Math.Min(width, height * aspect);
        float viewportHeight = viewportWidth / aspect;
        x = (x - (width - viewportWidth) / 2) / viewportWidth;
        y = (y - (height - viewportHeight) / 2) / viewportHeight;
        return new(x, y, dx, dy, dx != 0 || dy != 0, (buttons & 1) != 0, (buttons & 4) != 0, (buttons & 2) != 0);
    }

    public (Controls FourthPlayer, byte Coins) GauntletInputs()
    {
        byte* state = SDL_GetKeyboardState(out int count);
        bool Down(int code) => code < count && state[code] != 0;
        Controls fourth = Controls.None;
        if (Down(96)) fourth |= Controls.Up;
        if (Down(90)) fourth |= Controls.Down;
        if (Down(92)) fourth |= Controls.Left;
        if (Down(94)) fourth |= Controls.Right;
        if (Down(89)) fourth |= Controls.Fire;
        if (Down(91)) fourth |= Controls.Fire2;
        int coin = (Down(35) ? 4 : 0) | (Down(36) ? 2 : 0) | (Down(37) ? 1 : 0);
        return (fourth, (byte)coin);
    }

    public uint Keys()
    {
        byte* state = SDL_GetKeyboardState(out int count);
        bool KeyDown(int scancode) => scancode < count && state[scancode] != 0;
        uint keys = 0;
        for (int i = 0; i < Scancodes.Length; i++)
            if (KeyDown(Scancodes[i]))
                keys |= 1u << i;

        const uint plainP = (uint)Controls.InvadersEgg2;
        bool ctrl = KeyDown(LeftCtrl) || KeyDown(RightCtrl);
        pauseChord = (keys & plainP) != 0 && (pauseChord || ctrl);
        if (pauseChord)
            keys = (keys & ~plainP) | (1u << Pause);
        screenshotChord = KeyDown(KeyS) && (screenshotChord || ctrl);
        if (screenshotChord)
            keys |= 1u << Screenshot;
        if (KeyDown(KeyF6))
            keys |= 1u << ToggleScanlines;
        if (KeyDown(KeyC))
            keys |= (uint)Controls.Fire3;
        if (KeyDown(KeyW)) keys |= (uint)Controls.Player2Up;
        if (KeyDown(KeyS) && !screenshotChord) keys |= (uint)Controls.Player2Down;
        if (KeyDown(KeyA) && !attractChord) keys |= (uint)Controls.Player2Left;
        if (KeyDown(KeyD)) keys |= (uint)Controls.Player2Right;
        if (KeyDown(KeyF)) keys |= (uint)Controls.Player2Fire;
        if (KeyDown(KeyG)) keys |= (uint)Controls.Player2Fire2;
        if (KeyDown(KeyR)) keys |= (uint)Controls.Player2Fire3;
        if (KeyDown(KeyI)) keys |= (uint)Controls.Player3Up;
        if (KeyDown(KeyK)) keys |= (uint)Controls.Player3Down;
        if (KeyDown(KeyJ)) keys |= (uint)Controls.Player3Left;
        if (KeyDown(KeyL)) keys |= (uint)Controls.Player3Right;
        if (KeyDown(KeyU)) keys |= (uint)Controls.Player3Fire;
        if (KeyDown(KeyO)) keys |= (uint)Controls.Player3Fire2;
        return keys | controlKeyPresses | gamepadShortcuts;
    }

    public Controls TrackFieldRunKeys() => trackRunButtons.Read();

    private static Controls HeldTrackFieldRunKeys()
    {
        byte* state = SDL_GetKeyboardState(out int count);
        Controls keys = KeyZ < count && state[KeyZ] != 0 ? Controls.Fire : Controls.None;
        if (KeyC < count && state[KeyC] != 0)
            keys |= Controls.Fire3;
        return keys;
    }

    public (byte In0, byte In1) TrackFieldPlayers()
    {
        byte* state = SDL_GetKeyboardState(out int count);
        int Pin(int scancode, int bit) => scancode < count && state[scancode] != 0 ? bit : 0;
        return ((byte)~(Pin(32, 8) | Pin(KeyG, 0x10) | Pin(11, 0x20) | Pin(KeyF, 0x40)),
            (byte)~(Pin(KeyO, 1) | Pin(28, 2) | Pin(KeyU, 4) | Pin(33, 8)
                | Pin(17, 0x10) | Pin(16, 0x20) | Pin(5, 0x40)));
    }

    public (bool Advance, bool Manual, bool ResetScore) WilliamsServiceButtons()
    {
        byte* state = SDL_GetKeyboardState(out int count);
        return (Pressed(59), Pressed(60), Pressed(61));

        bool Pressed(int scancode) => scancode < count && state[scancode] != 0;
    }

    public Controls JoystickControls(out StickInput stick)
    {
        stick = default;
        if (joystick == 0)
            return Controls.None;

        if (gamepad != 0)
        {
            stick = new(SDL_GetGamepadAxis(gamepad, 0), SDL_GetGamepadAxis(gamepad, 1));
            Controls controls = Controls.None;
            if (GamepadDown(GamepadButton.DPadUp)) controls |= Controls.Up;
            if (GamepadDown(GamepadButton.DPadDown)) controls |= Controls.Down;
            if (GamepadDown(GamepadButton.DPadLeft)) controls |= Controls.Left;
            if (GamepadDown(GamepadButton.DPadRight)) controls |= Controls.Right;
            if (GamepadDown(GamepadButton.South)) controls |= Controls.Fire;
            if (GamepadDown(GamepadButton.East)) controls |= Controls.Fire2;
            if (GamepadDown(GamepadButton.West)) controls |= Controls.Fire3;
            if (GamepadDown(GamepadButton.LeftShoulder)) controls |= Controls.Coin;
            if (GamepadDown(GamepadButton.Start)) controls |= Controls.Start1;
            if (GamepadDown(GamepadButton.RightShoulder)) controls |= Controls.Start2;
            return controls;
        }

        short x = joystickAxes > 0 ? SDL_GetJoystickAxis(joystick, 0) : (short)0;
        short y = joystickAxes > 1 ? SDL_GetJoystickAxis(joystick, 1) : (short)0;
        byte hat = joystickHasHat ? SDL_GetJoystickHat(joystick, 0) : (byte)0;
        stick = new(x, y);
        Controls input = Controls.None;
        if ((hat & 0x01) != 0) input |= Controls.Up;
        if ((hat & 0x04) != 0) input |= Controls.Down;
        if ((hat & 0x08) != 0) input |= Controls.Left;
        if ((hat & 0x02) != 0) input |= Controls.Right;
        if (joystickButtons > 0 && SDL_GetJoystickButton(joystick, 0)) input |= Controls.Fire;
        if (joystickButtons > 1 && SDL_GetJoystickButton(joystick, 1)) input |= Controls.Fire2;
        if (joystickButtons > 2 && SDL_GetJoystickButton(joystick, 2)) input |= Controls.Fire3;
        return input;
    }

    public Controls RightStickControls()
    {
        StickInput rightStick = default;
        if (gamepad != 0)
            rightStick = new(SDL_GetGamepadAxis(gamepad, 2), SDL_GetGamepadAxis(gamepad, 3));
        else if (joystick != 0 && joystickAxes >= 4)
            rightStick = new(SDL_GetJoystickAxis(joystick, 2), SDL_GetJoystickAxis(joystick, 3));
        return (Controls)((uint)rightStick.Directions * (uint)Controls.Player2Up);
    }

    private bool GamepadDown(GamepadButton button) => gamepad != 0 && SDL_GetGamepadButton(gamepad, button);

    private void FindJoystick()
    {
        if (joystick != 0 && SDL_JoystickConnected(joystick))
            return;
        CloseJoystick();

        uint* devices = SDL_GetJoysticks(out int count);
        if (devices == null)
            return;

        try
        {
            for (int i = 0; i < count; i++)
            {
                uint id = devices[i];
                if (SDL_IsGamepad(id))
                    gamepad = SDL_OpenGamepad(id);
                if (gamepad != 0)
                {
                    joystick = SDL_GetGamepadJoystick(gamepad);
                    if (joystick != 0) return;
                    CloseJoystick();
                }

                joystick = SDL_OpenJoystick(id);
                if (joystick == 0) continue;
                joystickAxes = SDL_GetNumJoystickAxes(joystick);
                joystickHasHat = SDL_GetNumJoystickHats(joystick) > 0;
                joystickButtons = SDL_GetNumJoystickButtons(joystick);
                return;
            }
        }
        finally
        {
            SDL_free(devices);
        }
    }

    private void CloseJoystick()
    {
        if (gamepad != 0) SDL_CloseGamepad(gamepad);
        else if (joystick != 0) SDL_CloseJoystick(joystick);
        gamepad = joystick = 0;
    }

    public void SetGame(GameDefinition? game)
    {
        if (!SDL_SetWindowTitle(window, game?.Title ?? CabinetTitle))
            throw Error("SDL window title");
        if (backdrop != 0)
        {
            SDL_DestroyTexture(backdrop);
            backdrop = 0;
        }
        if (texture != 0)
        {
            SDL_DestroyTexture(texture);
            texture = 0;
            textureWidth = textureHeight = 0;
        }
        if (game is null) return;
        SetTextureSize(game.Width, game.Height);
        if (game.Backdrop is string path)
        {
            nint surface = SDL_LoadPNG(Path.Combine(AppContext.BaseDirectory, path));
            if (surface == 0)
                throw Error("SDL cabinet backdrop");
            backdrop = SDL_CreateTextureFromSurface(renderer, surface);
            SDL_DestroySurface(surface);
            if (backdrop == 0 || !SDL_SetTextureColorMod(backdrop, 204, 204, 204) ||
                !SDL_SetTextureBlendMode(texture, AlphaBlend))
                throw Error("SDL cabinet texture");
        }
    }

    public void SetVectorViewport(GameDefinition game, IGameBoard board, bool attract = false)
    {
        if (board is not IVectorGameBoard vectors)
            return;
        if (!SDL_GetRenderOutputSize(renderer, out int width, out int height))
            throw Error("SDL renderer size");

        Rect screen = GetGameScreen(game, width, attract ? (int)(height * AttractGameHeight) : height);
        bool sideways = game.Rotation is 90 or 270;
        int viewportWidth = Math.Max(1, (int)MathF.Round(sideways ? screen.H : screen.W));
        int viewportHeight = Math.Max(1, (int)MathF.Round(sideways ? screen.W : screen.H));
        vectors.SetViewportSize(viewportWidth, viewportHeight);
    }

    public void DrawGame(GameDefinition game, IGameBoard board, bool paused = false, bool screenshot = false,
        bool showScanlines = true, bool attract = false)
    {
        int width = game.Width, height = game.Height;
        if (board is IVectorGameBoard vectors)
            (width, height) = (vectors.ViewportWidth, vectors.ViewportHeight);
        DrawGame(game, board.Pixels, width, height, paused, screenshot, showScanlines, attract);
    }

    public void DrawGame(GameDefinition game, uint[] pixels, bool paused = false, bool screenshot = false,
        bool showScanlines = true)
        => DrawGame(game, pixels, game.Width, game.Height, paused, screenshot, showScanlines);

    private void DrawGame(GameDefinition game, uint[] pixels, int pixelWidth, int pixelHeight,
        bool paused, bool screenshot, bool showScanlines, bool attract = false)
    {
        SetTextureSize(pixelWidth, pixelHeight);
        fixed (uint* data = pixels)
            if (!SDL_UpdateTexture(texture, 0, data, pixelWidth * 4))
                throw Error("SDL upload");
        if (!SDL_GetRenderOutputSize(renderer, out int width, out int height))
            throw Error("SDL renderer size");
        if (width <= 0 || height <= 0)
            return;
        bool sideways = game.Rotation is 90 or 270;
        Rect screen = GetGameScreen(game, width, attract ? (int)(height * AttractGameHeight) : height);
        var rect = game.Rotation switch
        {
            90 => new Rect(screen.X + screen.W, screen.Y, screen.H, screen.W),
            180 => new Rect(screen.X + screen.W, screen.Y + screen.H, screen.W, screen.H),
            270 => new Rect(screen.X, screen.Y + screen.H, screen.H, screen.W),
            _ => screen
        };
        var origin = new Point(0, 0);
        Colour(0);
        SDL_RenderClear(renderer);
        if (backdrop != 0 && !SDL_RenderTextureRotated(renderer, backdrop, 0, &screen, 0, null, 0))
            throw Error("SDL draw cabinet backdrop");
        if (!SDL_RenderTextureRotated(renderer, texture, 0, &rect, game.Rotation, &origin, 0))
            throw Error("SDL draw");
        if (showScanlines && !game.VectorDisplay)
            DrawScanlines(screen, game.Height, sideways);
        if (screenshot)
            SaveScreenshot(game.Id, screen);
        if (paused)
        {
            float x = (width - 112) / 2f, y = (height - 28) / 2f;
            Fill(x, y, 112, 28, 0);
            Text(x + 8, y + 6, "PAUSED", 0xffe8b1, 2);
        }
        if (attract)
            DrawAttractCaption(game, width, height);
        if (audioMuted)
            DrawMuteIcon();
        SDL_RenderPresent(renderer);
    }

    private void SetTextureSize(int width, int height)
    {
        if (texture != 0 && textureWidth == width && textureHeight == height)
            return;
        if (texture != 0)
            SDL_DestroyTexture(texture);
        texture = SDL_CreateTexture(renderer, Argb8888, 1, width, height);
        textureWidth = width;
        textureHeight = height;
        if (texture == 0 || !SDL_SetTextureScaleMode(texture, 0))
            throw Error("SDL framebuffer");
    }

    private static Rect GetGameScreen(GameDefinition game, int width, int height)
    {
        bool sideways = game.Rotation is 90 or 270;
        int nativeWidth = sideways ? game.Height : game.Width;
        int nativeHeight = sideways ? game.Width : game.Height;
        float scale = Math.Min((float)width / nativeWidth, (float)height / nativeHeight);
        int screenWidth = (int)MathF.Round(scale * nativeWidth);
        int screenHeight = (int)MathF.Round(scale * nativeHeight);
        if (game.DisplayAspect is float aspect)
        {
            screenHeight = Math.Min(height, (int)MathF.Round(width / aspect));
            screenWidth = Math.Min(width, (int)MathF.Round(screenHeight * aspect));
        }
        screenWidth = (int)MathF.Round(screenWidth * game.DisplayScale);
        screenHeight = (int)MathF.Round(screenHeight * game.DisplayScale);
        return new((width - screenWidth) / 2, (height - screenHeight) / 2, screenWidth, screenHeight);
    }

    private void SaveScreenshot(string gameId, Rect screen)
    {
        var bounds = new PixelRect((int)screen.X, (int)screen.Y, (int)screen.W, (int)screen.H);
        nint surface = SDL_RenderReadPixels(renderer, &bounds);
        if (surface == 0)
        {
            Console.Error.WriteLine(Error("SDL capture screenshot").Message);
            return;
        }

        try
        {
            string folder = Path.GetFullPath("Screenshots");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, $"{gameId}-{DateTime.Now:yyyyMMdd-HHmmss-fffffff}.png");
            if (SDL_SavePNG(surface, file))
                Console.WriteLine($"Screenshot saved to {file}");
            else
                Console.Error.WriteLine(Error("SDL save screenshot").Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save screenshot. {ex.Message}");
        }
        finally
        {
            SDL_DestroySurface(surface);
        }
    }

    private void DrawScanlines(Rect screen, int rasterHeight, bool sideways)
    {
        int span = (int)(sideways ? screen.W : screen.H);
        int count = Math.Min(rasterHeight, span / 2);
        if (count == 0)
            return;

        int thickness = Math.Max(1, span / count / 3);
        Rect* lines = stackalloc Rect[count];
        for (int i = 0; i < count; i++)
        {
            int offset = (i + 1) * span / count - thickness;
            lines[i] = sideways
                ? new Rect(screen.X + offset, screen.Y, thickness, screen.H)
                : new Rect(screen.X, screen.Y + offset, screen.W, thickness);
        }

        if (!SDL_GetRenderDrawBlendMode(renderer, out uint previousBlend) ||
            !SDL_SetRenderDrawBlendMode(renderer, AlphaBlend))
            throw Error("SDL scanline blending");
        try
        {
            if (!SDL_SetRenderDrawColor(renderer, 0, 0, 0, 63) ||
                !SDL_RenderFillRects(renderer, lines, count))
                throw Error("SDL scanlines");
        }
        finally
        {
            SDL_SetRenderDrawBlendMode(renderer, previousBlend);
        }
    }

    public void LoadBanners(GameDefinition[] games)
    {
        ClearMenuTextures();
        menuBackground = LoadMenuTexture("Banners", "background");
        banners = new nint[games.Length];
        for (int i = 0; i < games.Length; i++)
            banners[i] = LoadMenuTexture("Banners", games[i].Id);
        for (int i = 0; i < controlIcons.Length; i++)
            controlIcons[i] = LoadMenuTexture("Controls", ControlIconFiles[i].File);
    }

    private nint LoadMenuTexture(string folder, string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", folder, name + ".png");
        if (!File.Exists(path))
            return 0;

        nint surface = SDL_LoadPNG(path);
        if (surface == 0)
        {
            Console.Error.WriteLine(Error($"Menu image {name}").Message);
            return 0;
        }

        nint image = SDL_CreateTextureFromSurface(renderer, surface);
        SDL_DestroySurface(surface);
        if (image == 0)
            throw Error("SDL menu texture");
        if (!SDL_SetTextureScaleMode(image, 1) || !SDL_SetTextureBlendMode(image, AlphaBlend))
        {
            var error = Error("SDL menu texture");
            SDL_DestroyTexture(image);
            throw error;
        }
        return image;
    }

    public void DrawAttractArtwork(GameDefinition game, int index)
    {
        if (!SDL_GetRenderOutputSize(renderer, out int width, out int height))
            throw Error("SDL attract artwork size");
        if (width <= 0 || height <= 0)
            return;

        Colour(0x0d1423);
        SDL_RenderClear(renderer);
        if (banners[index] != 0)
        {
            float size = Math.Min(width * 0.86f, height * 0.78f);
            var artwork = new Rect((width - size) / 2, (height * 0.86f - size) / 2, size, size);
            Fill(artwork.X - 2, artwork.Y - 2, size + 4, size + 4, 0xffd477);
            if (!SDL_SetTextureAlphaMod(banners[index], 255) ||
                !SDL_RenderTexture(renderer, banners[index], null, &artwork))
                throw Error("SDL attract artwork draw");
        }
        DrawAttractCaption(game, width, height);
        if (audioMuted)
            DrawMuteIcon();
        SDL_RenderPresent(renderer);
    }

    private void DrawAttractCaption(GameDefinition game, int width, int height)
    {
        const string prompt = "ATTRACT MODE  |  PRESS A KEY OR BUTTON";
        float scale = Math.Min(width / 480f, height / 430f);
        float y = height - 50 * scale;
        float captionWidth = (Math.Max(12 * game.Title.Length, 8 * prompt.Length) + 24) * scale;
        Fill((width - captionWidth) / 2, y, captionWidth, 42 * scale, 0x0d1423);
        Text(width / 2f - 6 * game.Title.Length * scale, y + 6 * scale, game.Title, 0xffe8b1, 1.5f * scale);
        Text(width / 2f - 4 * prompt.Length * scale, y + 25 * scale, prompt, 0xa9bbd2, scale);
    }

    public void DrawMenu(GameDefinition[] games, RomStatus[] status, MenuCarousel menu, string? message,
        bool showControls = false)
    {
        if (!SDL_GetRenderOutputSize(renderer, out int width, out int height))
            throw Error("SDL menu size");
        if (width <= 0 || height <= 0)
            return;

        Colour(0);
        SDL_RenderClear(renderer);
        if (menuBackground != 0 && !SDL_RenderTexture(renderer, menuBackground, null, null))
            throw Error("SDL menu background");

        float bandHeight = height / 3f;
        float stride = Math.Min(width / (float)MenuCarousel.VisibleCount, bandHeight * 0.85f);
        float iconSize = Math.Min(28, stride * 0.20f);
        float iconGap = iconSize * 0.24f;
        float iconRow = iconSize + iconGap;
        float yearScale = Math.Min(stride / 40, Math.Clamp(stride / 180, 1f, 1.5f));
        float yearGap = Math.Min(8, stride * 0.04f);
        float yearRow = yearGap + 8 * yearScale;
        float statusScale = width >= 48 && height >= 60 ? Math.Min(1, bandHeight / 36) : 0;
        float statusRow = statusScale * 20;
        float footer = Math.Max(Math.Min(38, bandHeight * 0.19f), yearRow + statusRow);
        float size = Math.Min(stride * 0.92f, bandHeight - iconRow - footer);
        float y = height - (bandHeight + size - iconRow + yearRow + statusRow) / 2;
        float yearY = y + size + yearGap;
        if (showControls)
            DrawGameControlCard(games[menu.Selected], width, height, y - iconRow);
        int count = Math.Min(games.Length, MenuCarousel.VisibleCount);
        for (int slot = -count / 2; slot < (count + 1) / 2; slot++)
        {
            float distance = slot - menu.Offset;
            byte alpha = (byte)MathF.Round(255 * Math.Clamp((2.5f - Math.Abs(distance)) * 2, 0, 1));
            if (alpha == 0)
                continue;

            int index = menu.GameAt(slot);
            float x = (width - size) / 2 + distance * stride;
            DrawControlIcons(games[index].RecommendedControls, x + size / 2, y - iconRow, iconSize, alpha);
            if (slot == 0)
            {
                float border = Math.Clamp(stride * 0.018f, 1, 5);
                Fill(x - border, y - border, size + 2 * border, size + 2 * border, 0xffd477);
            }

            if (banners[index] != 0)
            {
                var rect = new Rect(x, y, size, size);
                if (!SDL_SetTextureAlphaMod(banners[index], alpha) ||
                    !SDL_RenderTexture(renderer, banners[index], null, &rect))
                    throw Error("SDL banner draw");
            }
            else
            {
                if (!SDL_SetRenderDrawBlendMode(renderer, AlphaBlend))
                    throw Error("SDL menu blend mode");
                Fill(x, y, size, size, 0x10192c, alpha: alpha);
                string title = games[index].Title.ToUpperInvariant();
                float scale = Math.Min(size * 0.8f / (8 * title.Length), size / 60);
                Text(x + (size - 8 * title.Length * scale) / 2, y + size / 2 - 4 * scale,
                    title, 0xffdc86, scale, alpha: alpha);
                if (!SDL_SetRenderDrawBlendMode(renderer, 0))
                    throw Error("SDL menu blend mode");
            }

            string year = games[index].ReleaseYear.ToString(CultureInfo.InvariantCulture);
            float yearX = x + (size - 8 * year.Length * yearScale) / 2;
            Text(yearX + yearScale, yearY + yearScale, year, 0, yearScale, alpha: alpha);
            Text(yearX, yearY, year, slot == 0 ? 0xffd477u : 0xd5deedu, yearScale, alpha: alpha);
        }

        if (!status[menu.Selected].Ready && statusRow > 0)
        {
            string detail = message ?? status[menu.Selected].Detail;
            int maxChars = (int)((width - 24) / (8 * statusScale));
            if (detail.Length > maxChars)
                detail = detail[..(maxChars - 3)] + "...";
            float textWidth = 8 * detail.Length * statusScale;
            float x = (width - textWidth) / 2;
            float textY = y + size + yearRow + 6 * statusScale;
            Fill(x - 6, textY - 3 * statusScale, textWidth + 12, 14 * statusScale, 0x10192c);
            Text(x, textY, detail, 0xffd6bc, statusScale);
        }

        if (audioMuted)
            DrawMuteIcon();
        SDL_RenderPresent(renderer);
    }

    private void DrawGameControlCard(GameDefinition game, int width, int height, float carouselTop)
    {
        if (GameControlCard.For(game.Id) is not { } card)
            return;

        const float panelWidth = 680, rowHeight = 25, inset = 18;
        const uint amber = 0xffd477, cream = 0xffe8b1;
        string? padHelp = gamepad == 0 ? null : game.Id == "gauntlet"
            ? "Pad (Warrior): Bottom: Fire / Join   Right: Magic   LB: Coin"
            : game.UsesTwinSticks
                ? "Pad: Use both sticks   LB: Coin   Start / RB: 1 / 2"
                : "Pad: Z/X/C = bottom/right/left   LB: Coin   Start / RB: 1 / 2";
        int columns = card.Columns?.Length ?? 2;
        int tableRows = card.Rows.Length + (card.Columns is null ? 0 : 1);
        float panelHeight = 78 + tableRows * rowHeight + (padHelp is null ? 0 : 16);
        float bottom = carouselTop - 12;
        float scale = Math.Min(width / 760f, Math.Min(height / 670f, (bottom - height * 0.30f) / panelHeight));
        if (scale <= 0)
            return;

        float widthScale = Math.Min(width / 760f, Math.Max(scale, 1));
        float textScale = Math.Min(Math.Max(scale, 1), Math.Min(width / 590f, 2 * scale));
        float w = panelWidth * widthScale, h = panelHeight * scale;
        float x = (width - w) / 2, y = bottom - h;
        float left = x + inset * widthScale, rowWidth = (panelWidth - 2 * inset) * widthScale;
        float columnWidth = rowWidth / columns;

        Fill(x, y, w, h, amber);
        Fill(x + 1, y + 1, w - 2, h - 2, 0x0d1423);
        CentreText(x + w / 2, y + 11 * scale, game.Title, cream, 2 * scale);
        string subtitle = game.UsesMouse ? "KEYBOARD & MOUSE CONTROLS" : "KEYBOARD CONTROLS";
        CentreText(x + w / 2, y + 34 * scale, subtitle, 0xa9bbd2, textScale);

        float rowY = y + 50 * scale;
        float textOffset = (rowHeight * scale - 8 * textScale) / 2;
        if (card.Columns is { } headings)
        {
            Fill(left, rowY, rowWidth, rowHeight * scale, 0x26334a);
            for (int column = 0; column < columns; column++)
                CentreText(left + (column + 0.5f) * columnWidth, rowY + textOffset, headings[column], cream, textScale);
            rowY += rowHeight * scale;
        }
        for (int row = 0; row < card.Rows.Length; row++)
        {
            string[] bindings = card.Rows[row];
            Fill(left, rowY, rowWidth, (rowHeight - 1) * scale, row % 2 == 0 ? 0x151f32u : 0x1a263b);
            float labelX = card.Columns is null ? left + columnWidth - 12 * widthScale - 8 * bindings[0].Length * textScale
                : left + 12 * widthScale;
            Text(labelX, rowY + textOffset, bindings[0], 0xf0e9d9, textScale);
            for (int column = 1; column < columns; column++)
            {
                string binding = bindings[column];
                float keyWidth = 8 * binding.Length * textScale + 14 * widthScale;
                float keyX = card.Columns is null ? left + columnWidth + 12 * widthScale
                    : left + (column + 0.5f) * columnWidth - keyWidth / 2;
                Fill(keyX, rowY + 3.5f * scale, keyWidth, 18 * scale, 0x71634f);
                Fill(keyX + scale, rowY + 4.5f * scale, keyWidth - 2 * scale, 16 * scale, 0x24334b);
                CentreText(keyX + keyWidth / 2, rowY + textOffset, binding, cream, textScale);
            }
            rowY += rowHeight * scale;
        }

        CentreText(x + w / 2, rowY + 8 * scale, card.Footer, cream, textScale);
        if (padHelp is not null)
            CentreText(x + w / 2, rowY + 24 * scale, padHelp, 0xa9bbd2, textScale);

        void CentreText(float centre, float top, string label, uint color, float textScale) =>
            Text(centre - label.Length * 4 * textScale, top, label, color, textScale);
    }

    private void DrawMuteIcon()
    {
        const int x = 12, y = 12;
        const uint ink = 0xffe8b1;
        Fill(x, y, 40, 30, 0);
        Fill(x + 7, y + 11, 6, 8, ink);
        Fill(x + 13, y + 9, 4, 12, ink);
        Fill(x + 17, y + 7, 4, 16, ink);
        for (int i = 0; i < 5; i++)
        {
            Fill(x + 24 + 2 * i, y + 10 + 2 * i, 2, 2, ink);
            if (i != 2)
                Fill(x + 32 - 2 * i, y + 10 + 2 * i, 2, 2, ink);
        }
    }

    private void DrawControlIcons(ControlIcons controls, float center, float y, float size, byte alpha)
    {
        int count = 0;
        for (int i = 0; i < controlIcons.Length; i++)
            if (controlIcons[i] != 0 && (controls & ControlIconFiles[i].Icon) != 0)
                count++;

        float gap = size * 0.18f;
        float x = center - (count * size + (count - 1) * gap) / 2;
        for (int i = 0; i < controlIcons.Length; i++)
        {
            nint icon = controlIcons[i];
            if (icon == 0 || (controls & ControlIconFiles[i].Icon) == 0)
                continue;

            var rect = new Rect(x, y, size, size);
            if (!SDL_SetTextureAlphaMod(icon, alpha) || !SDL_RenderTexture(renderer, icon, null, &rect))
                throw Error("SDL control icon draw");
            x += size + gap;
        }
    }

    private void Text(float x, float y, string text, uint rgb, float scale = 1, nint target = 0, byte alpha = 255)
    {
        if (target == 0) target = renderer;
        Colour(target, rgb, alpha);
        if (scale != 1) SDL_SetRenderScale(target, scale, scale);
        SDL_RenderDebugText(target, x / scale, y / scale, text);
        if (scale != 1) SDL_SetRenderScale(target, 1, 1);
    }

    private void Fill(float x, float y, float w, float h, uint color, nint target = 0, byte alpha = 255)
    {
        if (target == 0) target = renderer;
        Colour(target, color, alpha);
        var rect = new Rect(x, y, w, h);
        SDL_RenderFillRect(target, &rect);
    }

    private void Colour(uint rgb) => Colour(renderer, rgb);

    private static void Colour(nint target, uint rgb, byte alpha = 255) =>
        SDL_SetRenderDrawColor(target, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);

    private void ClearMenuTextures()
    {
        if (menuBackground != 0) SDL_DestroyTexture(menuBackground);
        menuBackground = 0;
        foreach (nint banner in banners)
            if (banner != 0) SDL_DestroyTexture(banner);
        banners = [];
        for (int i = 0; i < controlIcons.Length; i++)
        {
            if (controlIcons[i] != 0) SDL_DestroyTexture(controlIcons[i]);
            controlIcons[i] = 0;
        }
    }

    public void ToggleAudioMute()
    {
        audioMuted = !audioMuted;
        if (audioMuted) ClearAudio();
    }

    public void PlayAudio(ReadOnlySpan<short> samples)
    {
        if (audioMuted || audio == 0 || samples.IsEmpty || SDL_GetAudioStreamQueued(audio) > 16000)
            return;
        fixed (short* data = samples)
            SDL_PutAudioStreamData(audio, data, samples.Length * sizeof(short));
    }

    public void ClearAudio()
    {
        if (audio != 0)
            SDL_ClearAudioStream(audio);
    }

    public void Dispose()
    {
        CloseDipSwitches();
        ClearMenuTextures();
        CloseJoystick();
        if (audio != 0) SDL_DestroyAudioStream(audio);
        if (backdrop != 0) SDL_DestroyTexture(backdrop);
        if (texture != 0) SDL_DestroyTexture(texture);
        if (renderer != 0) SDL_DestroyRenderer(renderer);
        if (window != 0)
        {
            SDL_ShowCursor();
            SDL_DestroyWindow(window);
        }
        SDL_Quit();
        audio = texture = backdrop = renderer = window = 0;
    }

    private static InvalidOperationException Error(string operation) =>
        new($"{operation}: {Marshal.PtrToStringUTF8(SDL_GetError())}");

    private enum GamepadButton
    {
        South = 0, East, West, North, Back, Start = 6, LeftStick, RightStick,
        LeftShoulder, RightShoulder, DPadUp, DPadDown, DPadLeft, DPadRight
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rect(float X, float Y, float W, float H);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct PixelRect(int X, int Y, int W, int H);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Point(float X, float Y);
    [StructLayout(LayoutKind.Sequential)] private struct AudioSpec { public uint Format; public int Channels, Frequency; }

    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_Init(uint flags);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_InitSubSystem(uint flags);
    [DllImport(Library)] private static extern void SDL_Quit();
    [DllImport(Library)] private static extern nint SDL_GetError();
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_CreateWindowAndRenderer(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string title, int w, int h, ulong flags, out nint window, out nint renderer);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetWindowTitle(
        nint window, [MarshalAs(UnmanagedType.LPUTF8Str)] string title);
    [DllImport(Library)] private static extern void SDL_DestroyWindow(nint window);
    [DllImport(Library)] private static extern void SDL_DestroyRenderer(nint renderer);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_PollEvent(SdlEvent* data);
    [DllImport(Library)] private static extern byte* SDL_GetKeyboardState(out int count);
    [DllImport(Library)] private static extern nint SDL_GetMouseFocus();
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_CursorVisible();
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_ShowCursor();
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_HideCursor();
    [DllImport(Library)] private static extern uint SDL_GetMouseState(out float x, out float y);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetWindowRelativeMouseMode(nint window, [MarshalAs(UnmanagedType.I1)] bool enabled);
    [DllImport(Library)] private static extern uint SDL_GetRelativeMouseState(out float x, out float y);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetWindowSize(nint window, out int width, out int height);
    [DllImport(Library)] private static extern uint* SDL_GetJoysticks(out int count);
    [DllImport(Library)] private static extern void SDL_free(void* memory);
    [DllImport(Library)] private static extern nint SDL_OpenJoystick(uint id);
    [DllImport(Library)] private static extern void SDL_CloseJoystick(nint joystick);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_JoystickConnected(nint joystick);
    [DllImport(Library)] private static extern int SDL_GetNumJoystickAxes(nint joystick);
    [DllImport(Library)] private static extern int SDL_GetNumJoystickHats(nint joystick);
    [DllImport(Library)] private static extern int SDL_GetNumJoystickButtons(nint joystick);
    [DllImport(Library)] private static extern short SDL_GetJoystickAxis(nint joystick, int axis);
    [DllImport(Library)] private static extern byte SDL_GetJoystickHat(nint joystick, int hat);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetJoystickButton(nint joystick, int button);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_IsGamepad(uint id);
    [DllImport(Library)] private static extern nint SDL_OpenGamepad(uint id);
    [DllImport(Library)] private static extern void SDL_CloseGamepad(nint gamepad);
    [DllImport(Library)] private static extern nint SDL_GetGamepadJoystick(nint gamepad);
    [DllImport(Library)] private static extern short SDL_GetGamepadAxis(nint gamepad, int axis);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetGamepadButton(nint gamepad, GamepadButton button);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetRenderOutputSize(nint renderer, out int width, out int height);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetRenderScale(nint renderer, float x, float y);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetRenderLogicalPresentation(nint renderer, int width, int height, int mode);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetRenderDrawColor(nint renderer, byte r, byte g, byte b, byte a);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetRenderDrawBlendMode(nint renderer, out uint blendMode);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetRenderDrawBlendMode(nint renderer, uint blendMode);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderClear(nint renderer);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderPresent(nint renderer);
    [DllImport(Library)] private static extern nint SDL_RenderReadPixels(nint renderer, PixelRect* rect);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderFillRect(nint renderer, Rect* rect);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderFillRects(nint renderer, Rect* rects, int count);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderDebugText(nint renderer,
        float x, float y, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
    [DllImport(Library)] private static extern nint SDL_CreateTexture(nint renderer, uint format, int access, int w, int h);
    [DllImport(Library)] private static extern nint SDL_LoadPNG([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SavePNG(nint surface,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path);
    [DllImport(Library)] private static extern void SDL_DestroySurface(nint surface);
    [DllImport(Library)] private static extern nint SDL_CreateTextureFromSurface(nint renderer, nint surface);
    [DllImport(Library)] private static extern void SDL_DestroyTexture(nint texture);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetTextureScaleMode(nint texture, int mode);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetTextureColorMod(nint texture, byte r, byte g, byte b);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetTextureBlendMode(nint texture, uint blendMode);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_UpdateTexture(nint texture, nint rect, void* pixels, int pitch);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetTextureAlphaMod(nint texture, byte alpha);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderTexture(nint renderer, nint texture, Rect* src, Rect* dest);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderTextureRotated(nint renderer, nint texture,
        nint source, Rect* destination, double angle, Point* center, int flip);
    [DllImport(Library)] private static extern nint SDL_OpenAudioDeviceStream(uint device, AudioSpec* spec, nint callback, nint userdata);
    [DllImport(Library)] private static extern void SDL_DestroyAudioStream(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_ResumeAudioStreamDevice(nint stream);
    [DllImport(Library)] private static extern int SDL_GetAudioStreamQueued(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_ClearAudioStream(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_PutAudioStreamData(nint stream, void* data, int length);
}
