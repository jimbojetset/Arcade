using System.Reflection;
using System.Runtime.InteropServices;

namespace Arcade;

internal sealed unsafe partial class Sdl : IDisposable
{
    public const int Up = 0, Down = 1, Left = 2, Right = 3, Enter = 9, Escape = 10, Refresh = 11, Pause = 15, Screenshot = 16, ToggleScanlines = 17;
    private const string Library = "SDL3", CabinetTitle = "Arcade";
    private const ulong WindowFullscreen = 0x1, WindowBorderless = 0x10, WindowResizable = 0x20;
    private const int MenuColumnGap = 32, MenuTop = 16, MenuRowStride = MenuBanners.Height + 8;
    private const int MenuGridWidth = MenuBanners.Columns * MenuBanners.Width + (MenuBanners.Columns - 1) * MenuColumnGap;
    private const int MenuWidth = MenuGridWidth + 48, MenuHeight = MenuTop + MenuBanners.Rows * MenuRowStride + 18;
    private const int KeyA = 4, KeyC = 6, KeyD = 7, KeyF = 9, KeyG = 10, KeyI = 12, KeyJ = 13, KeyK = 14, KeyL = 15;
    private const int KeyO = 18, KeyS = 22, KeyU = 24, KeyW = 26, KeyF1 = 58, KeyF6 = 63, LeftCtrl = 224, RightCtrl = 228;
    private const uint Argb8888 = 0x16362004;
    private const uint AlphaBlend = 1;
    private const uint GamepadSubsystem = 0x2000, JoystickAdded = 0x605, JoystickRemoved = 0x606;
    private const uint WindowClose = 0x210, KeyDownEvent = 0x300, MouseDownEvent = 0x401;
    private static readonly int[] Scancodes = [82, 81, 80, 79, 29, 27, 30, 31, 34, 40, 41, 62, 18, 19, 23];
    private nint window, renderer, texture, backdrop, audio;
    private readonly uint windowId;
    private nint joystick, gamepad;
    private int joystickAxes, joystickButtons;
    private bool joystickHasHat, pauseChord;
    private bool screenshotChord;
    private nint[] banners = [];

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

    public bool PumpEvents()
    {
        DipSwitchAction = false;
        SdlEvent data;
        bool joysticksChanged = false;
        while (SDL_PollEvent(&data))
        {
            if (data.Type == 0x100 || (data.Type == WindowClose && data.WindowId == windowId))
                return false;

            bool dipEvent = DipSwitchesOpen && data.WindowId == dipWindowId;
            switch (data.Type)
            {
                case WindowClose when dipEvent:
                case KeyDownEvent when data.Scancode == KeyF1 && data.KeyRepeat == 0 &&
                    (dipEvent || data.WindowId == windowId):
                    DipSwitchAction = true;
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
        return new(x, y, dx, dy, dx != 0 || dy != 0, (buttons & 1) != 0, (buttons & 4) != 0);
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
        if (KeyDown(KeyA)) keys |= (uint)Controls.Player2Left;
        if (KeyDown(KeyD)) keys |= (uint)Controls.Player2Right;
        if (KeyDown(KeyF)) keys |= (uint)Controls.Player2Fire;
        if (KeyDown(KeyG)) keys |= (uint)Controls.Player2Fire2;
        if (KeyDown(KeyI)) keys |= (uint)Controls.Player3Up;
        if (KeyDown(KeyK)) keys |= (uint)Controls.Player3Down;
        if (KeyDown(KeyJ)) keys |= (uint)Controls.Player3Left;
        if (KeyDown(KeyL)) keys |= (uint)Controls.Player3Right;
        if (KeyDown(KeyU)) keys |= (uint)Controls.Player3Fire;
        if (KeyDown(KeyO)) keys |= (uint)Controls.Player3Fire2;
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

    public (bool Advance, bool Manual, bool ResetScore) DefenderServiceButtons()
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
            if (SDL_GetGamepadButton(gamepad, GamepadButton.DPadUp)) controls |= Controls.Up;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.DPadDown)) controls |= Controls.Down;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.DPadLeft)) controls |= Controls.Left;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.DPadRight)) controls |= Controls.Right;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.South)) controls |= Controls.Fire;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.East)) controls |= Controls.Fire2;
            if (SDL_GetGamepadButton(gamepad, GamepadButton.West)) controls |= Controls.Fire3;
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
        }
        if (game is null) return;
        if (!SDL_SetRenderLogicalPresentation(renderer, 0, 0, 0))
            throw Error("SDL game layout");
        texture = SDL_CreateTexture(renderer, Argb8888, 1, game.Width, game.Height);
        if (texture == 0 || !SDL_SetTextureScaleMode(texture, 0))
            throw Error("SDL framebuffer");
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

    public void DrawGame(GameDefinition game, uint[] pixels, bool paused = false, bool screenshot = false,
        bool showScanlines = true)
    {
        fixed (uint* data = pixels)
            if (!SDL_UpdateTexture(texture, 0, data, game.Width * 4))
                throw Error("SDL upload");
        if (!SDL_GetRenderOutputSize(renderer, out int width, out int height))
            throw Error("SDL renderer size");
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
        scale = Math.Min((float)screenWidth / nativeWidth, (float)screenHeight / nativeHeight);
        var screen = new Rect((width - screenWidth) / 2, (height - screenHeight) / 2,
            screenWidth, screenHeight);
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
        if (showScanlines && !game.VectorDisplay && scale >= 2)
            DrawScanlines(screen, 576, sideways);
        if (screenshot)
            SaveScreenshot(game.Id, screen);
        if (paused)
        {
            float x = (width - 112) / 2f, y = (height - 28) / 2f;
            Fill(x, y, 112, 28, 0);
            Text(x + 8, y + 6, "PAUSED", 0xffe8b1, 2);
        }
        SDL_RenderPresent(renderer);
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

    private void DrawScanlines(Rect screen, int count, bool sideways)
    {
        float spacing = (sideways ? screen.W : screen.H) / count;
        Rect* lines = stackalloc Rect[count];
        for (int i = 0; i < count; i++)
        {
            float offset = MathF.Round(i * spacing);
            lines[i] = sideways
                ? new Rect(screen.X + offset, screen.Y, 1, screen.H)
                : new Rect(screen.X, screen.Y + offset, screen.W, 1);
        }

        if (!SDL_GetRenderDrawBlendMode(renderer, out uint previousBlend) ||
            !SDL_SetRenderDrawBlendMode(renderer, AlphaBlend))
            throw Error("SDL scanline blending");
        try
        {
            if (!SDL_SetRenderDrawColor(renderer, 0, 0, 0, 20) ||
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
        ClearBanners();
        banners = new nint[games.Length];
        for (int i = 0; i < games.Length; i++)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Banners", games[i].Id + ".png");
            if (!File.Exists(path)) continue;
            nint surface = SDL_LoadPNG(path);
            if (surface == 0)
            {
                Console.Error.WriteLine(Error($"Marquee {games[i].Id}").Message);
                continue;
            }
            nint banner = SDL_CreateTextureFromSurface(renderer, surface);
            SDL_DestroySurface(surface);
            banners[i] = banner;
            if (banner == 0 || !SDL_SetTextureScaleMode(banner, 0))
                throw Error("SDL marquee texture");
        }
    }

    public void DrawMenu(GameDefinition[] games, RomStatus[] status, int selected, string? message)
    {
        if (!SDL_SetRenderLogicalPresentation(renderer, MenuWidth, MenuHeight, 2))
            throw Error("SDL menu layout");
        Colour(0);
        SDL_RenderClear(renderer);

        const int width = MenuBanners.Width, height = MenuBanners.Height;
        const int gridLeft = (MenuWidth - MenuGridWidth) / 2;

        for (int i = 0; i < games.Length; i++)
        {
            int x = gridLeft + i % MenuBanners.Columns * (width + MenuColumnGap);
            int y = MenuTop + i / MenuBanners.Columns * MenuRowStride;
            uint accent = MenuBanners.Accent(games[i].Id);
            if (i == selected)
            {
                Fill(x - 4, y - 3, width + 8, height + 6, 0x5f472f);
                Fill(x - 2, y - 2, width + 4, height + 4, 0xffdc86);
                Fill(x - 16, y + 34, 5, 11, 0xffdc86);
                Fill(x - 11, y + 37, 4, 5, 0xffdc86);
            }
            if (i < banners.Length && banners[i] != 0)
            {
                var rect = new Rect(x, y, width, height);
                if (!SDL_RenderTextureRotated(renderer, banners[i], 0, &rect, 0, null, 0))
                    throw Error("SDL marquee draw");
            }
            else
            {
                Fill(x, y, width, height, 0x1c1928);
                Text(x + 20, y + (status[i].Ready ? 29 : 18), games[i].Title.ToUpperInvariant(), accent, 2.5f);
            }
            if (!status[i].Ready)
            {
                Fill(x + width - 154, y + 54, 144, 17, 0x1c1928);
                Text(x + width - 146, y + 58, status[i].Label.ToUpperInvariant(), 0xeab89a);
            }
            Fill(x, y, 4, height, i == selected ? 0xffdc86 : accent);
        }
        if (!status[selected].Ready)
        {
            string detail = message ?? status[selected].Detail;
            const int maxChars = MenuGridWidth / 8;
            int rows = (games.Length + MenuBanners.Columns - 1) / MenuBanners.Columns;
            Text(gridLeft, MenuTop + rows * MenuRowStride,
                detail.Length > maxChars ? detail[..(maxChars - 3)] + "..." : detail, 0xeab89a);
        }

        SDL_RenderPresent(renderer);
    }

    private void Text(float x, float y, string text, uint rgb, float scale = 1, nint target = 0)
    {
        if (target == 0) target = renderer;
        Colour(target, rgb);
        if (scale != 1) SDL_SetRenderScale(target, scale, scale);
        SDL_RenderDebugText(target, x / scale, y / scale, text);
        if (scale != 1) SDL_SetRenderScale(target, 1, 1);
    }

    private void Fill(float x, float y, float w, float h, uint color, nint target = 0)
    {
        if (target == 0) target = renderer;
        Colour(target, color);
        var rect = new Rect(x, y, w, h);
        SDL_RenderFillRect(target, &rect);
    }

    private void Colour(uint rgb) => Colour(renderer, rgb);

    private static void Colour(nint target, uint rgb) =>
        SDL_SetRenderDrawColor(target, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    private void ClearBanners()
    {
        foreach (nint banner in banners)
            if (banner != 0) SDL_DestroyTexture(banner);
        banners = [];
    }

    public void PlayAudio(ReadOnlySpan<short> samples)
    {
        if (audio == 0 || samples.IsEmpty || SDL_GetAudioStreamQueued(audio) > 16000)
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
        ClearBanners();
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

    private enum GamepadButton { South = 0, East, West, DPadUp = 11, DPadDown, DPadLeft, DPadRight }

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
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderTextureRotated(nint renderer, nint texture,
        nint source, Rect* destination, double angle, Point* center, int flip);
    [DllImport(Library)] private static extern nint SDL_OpenAudioDeviceStream(uint device, AudioSpec* spec, nint callback, nint userdata);
    [DllImport(Library)] private static extern void SDL_DestroyAudioStream(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_ResumeAudioStreamDevice(nint stream);
    [DllImport(Library)] private static extern int SDL_GetAudioStreamQueued(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_ClearAudioStream(nint stream);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_PutAudioStreamData(nint stream, void* data, int length);
}
