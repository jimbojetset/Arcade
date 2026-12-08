using System.Runtime.InteropServices;

namespace Arcade;

internal sealed unsafe partial class Sdl
{
    private const int DipWidth = 604, FirstDipRow = 62, DipRowHeight = 42;
    private const int PreviousChoice = 226, NextChoice = 542, ChoiceEnd = 580;

    private nint dipWindow, dipRenderer;
    private uint dipWindowId;
    private GameDefinition? dipGame;
    private int dipRow;

    public bool DipSwitchesOpen => dipWindow != 0;
    public bool DipSwitchAction { get; private set; }
    public uint DipSettings { get; private set; }
    public bool RememberDipSettings { get; private set; }

    public void OpenDipSwitches(GameDefinition game, uint settings, bool remember = false)
    {
        int height = FirstDipRow + (game.DipSwitches.Length + 1) * DipRowHeight + 46;
        if (!SDL_CreateWindowAndRenderer($"{game.Title} - DIP Switches", DipWidth, height, 0, out dipWindow, out dipRenderer))
            throw Error("SDL DIP switch window");

        dipGame = game;
        DipSettings = settings;
        RememberDipSettings = remember;
        dipRow = 0;
        dipWindowId = SDL_GetWindowID(dipWindow);
        SDL_SetWindowParent(dipWindow, window);
        SDL_SetWindowModal(dipWindow, true);
        if (!SDL_SetRenderLogicalPresentation(dipRenderer, DipWidth, height, 2))
            throw Error("SDL DIP switch layout");
    }

    public void CloseDipSwitches()
    {
        if (dipWindow == 0) return;
        SDL_DestroyRenderer(dipRenderer);
        SDL_DestroyWindow(dipWindow);
        dipRenderer = dipWindow = 0;
        dipWindowId = 0;
        dipGame = null;
        SDL_RaiseWindow(window);
    }

    public void DrawDipSwitches()
    {
        if (dipGame is not { } game) return;

        Colour(dipRenderer, 0x14131a);
        SDL_RenderClear(dipRenderer);
        Text(24, 20, "DIP SWITCHES", 0xffe8b1, 2, dipRenderer);
        Fill(24, 49, DipWidth - 48, 1, 0x605147, dipRenderer);

        for (int row = 0; row <= game.DipSwitches.Length; row++)
        {
            string name, label;
            bool changed;
            if (row == game.DipSwitches.Length)
            {
                name = "Remember for this game";
                label = RememberDipSettings ? "On" : "Off";
                changed = RememberDipSettings;
            }
            else
            {
                DipSwitch setting = game.DipSwitches[row];
                uint bits = DipSettings & setting.Mask;
                name = setting.Name;
                label = setting.Options(DipSettings).First(choice => choice.Bits == bits).Label;
                changed = bits != (game.DefaultDips & setting.Mask);
            }
            int y = FirstDipRow + row * DipRowHeight;

            Fill(24, y, DipWidth - 48, 34, row == dipRow ? 0x44352fu : 0x211e2bu, dipRenderer);
            Text(36, y + 13, name, 0xe1d8eb, target: dipRenderer);
            Fill(PreviousChoice, y, 38, 34, 0x393043, dipRenderer);
            Fill(264, y, NextChoice - 264, 34, 0x2e2838, dipRenderer);
            Fill(NextChoice, y, 38, 34, 0x393043, dipRenderer);
            Text(237, y + 9, "<", 0xffe8b1, 2, dipRenderer);
            Text(553, y + 9, ">", 0xffe8b1, 2, dipRenderer);
            Text((264 + NextChoice - label.Length * 8) / 2, y + 13, label,
                changed ? 0xffdc86u : 0xf3ecf8u, target: dipRenderer);
        }

        int footerY = FirstDipRow + (game.DipSwitches.Length + 1) * DipRowHeight;
        Text(24, footerY + 4, "Up/Down: Select   Left/Right: Change", 0xbdb0c9, target: dipRenderer);
        Text(24, footerY + 20, "F1 / Top face: Apply and restart   Esc / Back: Arcade menu", 0xbdb0c9, target: dipRenderer);
        SDL_RenderPresent(dipRenderer);
    }

    public void NavigateDipSwitches(Controls pressed)
    {
        if (dipGame is not { } game) return;
        if ((pressed & Controls.Up) != 0)
            dipRow = Math.Max(0, dipRow - 1);
        if ((pressed & Controls.Down) != 0)
            dipRow = Math.Min(game.DipSwitches.Length, dipRow + 1);
        if ((pressed & Controls.Left) != 0)
            StepDipSwitch(game, -1);
        else if ((pressed & Controls.Right) != 0)
            StepDipSwitch(game, 1);
    }

    private void ClickDipSwitch(float windowX, float windowY)
    {
        if (dipGame is not { } game ||
            !SDL_RenderCoordinatesFromWindow(dipRenderer, windowX, windowY, out float x, out float y) ||
            x < PreviousChoice || x >= ChoiceEnd || y < FirstDipRow)
            return;

        int row = (int)(y - FirstDipRow) / DipRowHeight;
        if (row > game.DipSwitches.Length || (y - FirstDipRow) % DipRowHeight >= 34)
            return;

        dipRow = row;
        StepDipSwitch(game, x < PreviousChoice + 38 ? -1 : 1);
    }

    private void StepDipSwitch(GameDefinition game, int step)
    {
        if (dipRow == game.DipSwitches.Length)
        {
            RememberDipSettings = !RememberDipSettings;
            return;
        }

        DipSwitch setting = game.DipSwitches[dipRow];
        var choices = setting.Options(DipSettings);
        uint bits = DipSettings & setting.Mask;
        int index = Array.FindIndex(choices, choice => choice.Bits == bits);
        var next = choices[(index + choices.Length + step) % choices.Length];
        DipSettings = (DipSettings & ~setting.Mask) | next.Bits;
    }

    [StructLayout(LayoutKind.Explicit, Size = 128)]
    private struct SdlEvent
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(16)] public uint WindowId;
        [FieldOffset(24)] public int Scancode;
        [FieldOffset(24)] public short AxisValue;
        [FieldOffset(32)] public ushort KeyModifiers;
        [FieldOffset(37)] public byte KeyRepeat;
        [FieldOffset(24)] public byte MouseButton;
        [FieldOffset(28)] public float MouseX;
        [FieldOffset(32)] public float MouseY;
    }

    [DllImport(Library)] private static extern uint SDL_GetWindowID(nint window);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetWindowParent(nint window, nint parent);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetWindowModal(
        nint window, [MarshalAs(UnmanagedType.I1)] bool modal);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RaiseWindow(nint window);
    [DllImport(Library)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_RenderCoordinatesFromWindow(
        nint renderer, float windowX, float windowY, out float x, out float y);
}
