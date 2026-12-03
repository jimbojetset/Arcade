using Arcade.CPU;

namespace Arcade.PunchOut;

internal sealed partial class PunchOutBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, ScreenHeight = 224, SamplesPerFrame = 800;
    private readonly byte[] program, topTiles, bottomTiles, opponentTiles, playerTiles;
    private readonly byte[] batteryRam = new byte[0x400], ram = new byte[0x3000];
    private readonly uint[] colours = new uint[0x400];
    private readonly short[] audio = new short[SamplesPerFrame];
    private readonly Z80 cpu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private uint dips = Game.DefaultDips;
    private long audioSamples;
    private bool nmiEnabled, scoresReady;
    private Controls controls, direction;

    public uint[] Pixels { get; } = new uint[Width * ScreenHeight * 2];
    public ReadOnlySpan<short> Audio => audio;
    public IHighScoreBoard HighScores => scores;

    private PunchOutBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        topTiles = DecodeTiles(roms["gfx1"], 0x2000, 2, true);
        bottomTiles = DecodeTiles(roms["gfx2"], 0x2000, 2, true);
        opponentTiles = DecodeTiles(roms["gfx3"], 0x10000, 3, false);
        playerTiles = DecodeTiles(roms["gfx4"], 0x8000, 2, true);

        byte[] prom = roms["proms"];
        for (int monitor = 0; monitor < 2; monitor++)
        for (int i = 0; i < 512; i++)
        {
            int offset = monitor * 0x600 + i;
            uint red = (uint)(15 - (prom[offset] & 15)) * 17;
            uint green = (uint)(15 - (prom[offset + 0x200] & 15)) * 17;
            uint blue = (uint)(15 - (prom[offset + 0x400] & 15)) * 17;
            colours[monitor * 512 + i] = 0xff000000 | red << 16 | green << 8 | blue;
        }

        cpu = new Z80(this);
        sound = new SoundBoard(roms["audiocpu"], roms["vlm"]);
        scores = new HighScoreRam(batteryRam);
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address) => address switch
    {
        < 0xc000 => program[address],
        < 0xc400 => batteryRam[address & 0x3ff],
        >= 0xd000 => ram[address - 0xd000],
        _ => 0xff
    };

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0xc000 and < 0xc400) batteryRam[address & 0x3ff] = value;
        if (address >= 0xd000) ram[address - 0xd000] = value;
    }

    public byte ReadPort(ushort address) => (address & 0xff) switch
    {
        0x00 => (byte)(Input(Controls.Fire | Controls.Start1, 1) | Input(Controls.Fire2, 4) |
            Input(Controls.Fire3, 8)),
        0x01 => (byte)((direction switch
        {
            Controls.Right => 1, Controls.Left => 2, Controls.Up => 4, Controls.Down => 8, _ => 0
        }) | Input(Controls.Coin, 0x80)),
        0x02 => (byte)dips,
        0x03 => (byte)(((dips >> 8) & 0xcf) | (sound.SpeechBusy ? 0u : 0x10u)),
        _ => 0xff
    };

    private int Input(Controls mask, int bit) => (controls & mask) != 0 ? bit : 0;

    public void WritePort(ushort address, byte value)
    {
        int port = address & 0xff;
        if (port is >= 2 and <= 4 or >= 0x0b and <= 0x0e)
            sound.WriteFromMain(port, value, cpu.TStates);
        else if (port == 8)
        {
            nmiEnabled = (value & 1) != 0;
            if (!nmiEnabled) cpu.NmiLine = false;
        }
    }

    public void RunFrame(Controls input)
    {
        if (!scoresReady)
        {
            scores.Initialize();
            scoresReady = true;
        }

        const Controls directions = Controls.Up | Controls.Down | Controls.Left | Controls.Right;
        Controls held = input & directions;
        Controls moved = (held & ~controls) != 0 ? held & ~controls : held;
        if (moved != held || (direction & held) == 0)
            direction = LowestDirection(moved);
        controls = input;

        for (int i = 0; i < SamplesPerFrame; i++)
        {
            long target = (++audioSamples * 250 + 2) / 3;
            while (cpu.TStates < target) cpu.Step();
            audio[i] = sound.Sample(target);
        }

        if (nmiEnabled) cpu.NmiLine = true;
        sound.Vblank();
        scores.Capture();
        DrawMonitors();
    }

    private static Controls LowestDirection(Controls direction)
    {
        uint bits = (uint)direction;
        return (Controls)(bits & unchecked(0u - bits));
    }

    private void DrawMonitors()
    {
        int banks = ram[0xffd];
        int topBank = (banks & 2) * 128;
        int bottomBank = 512 + (banks & 1) * 256;
        DrawBackground(0x800, topTiles, 0, topBank, false);
        DrawBackground(0x2000, bottomTiles, ScreenHeight * Width, bottomBank, true);
        int outputs = ram[0xff7];
        if ((outputs & 1) != 0) DrawOpponent(0, topBank);
        if ((outputs & 2) != 0) DrawOpponent(ScreenHeight * Width, bottomBank);
        DrawPlayer(bottomBank);
    }

    private void DrawBackground(int address, byte[] tiles, int target, int palette, bool scrolled)
    {
        int columns = scrolled ? 64 : 32;
        for (int y = 0; y < ScreenHeight; y++)
        {
            int screenY = y + 16;
            int row = screenY >> 3;
            int tileRow = (screenY & 7) * 8;
            int scroll = scrolled ? 58 + ram[address + 2 * row] + 256 * (ram[address + 2 * row + 1] & 1) : 0;
            for (int x = 0; x < Width; x++)
            {
                int sourceX = x + scroll;
                int cell = address + 2 * (row * columns + ((sourceX >> 3) & (columns - 1)));
                int attr = ram[cell + 1], tile = ram[cell] | ((attr & 3) << 8);
                int px = sourceX & 7;
                if ((attr & 0x80) != 0) px ^= 7;
                int colour = (attr & 0x7c) | tiles[tile * 64 + tileRow + px];
                Pixels[target + x] = colours[palette + colour];
            }
            target += Width;
        }
    }

    private void DrawOpponent(int target, int palette)
    {
        ReadOnlySpan<byte> sprite = ram.AsSpan(0xff0, 8);
        int zoom = sprite[0] | ((sprite[1] & 15) << 8);
        if (zoom == 0) return;

        int x = 4096 - (sprite[2] | ((sprite[3] & 15) << 8));
        if (x > 4096 - 4 * 127) x -= 4096;
        int y = -(sprite[4] | ((sprite[5] & 1) << 8));
        if (y <= -256 + zoom / 64) y += 512;
        y += 12;

        int step = zoom * 64;
        int sourceX = -x * 0x4000 + 3740 * zoom;
        int sourceY = -y * 0x10000 + (1024 - 178) * zoom + 16 * step;
        DrawSprite(target, palette, 0x1000, opponentTiles, sourceX, sourceY, step, 3, (sprite[6] & 1) != 0);
    }

    private void DrawPlayer(int palette)
    {
        ReadOnlySpan<byte> sprite = ram.AsSpan(0xff8, 5);
        int x = 512 - (sprite[0] | ((sprite[1] & 1) << 8));
        if (x > 512 - 127) x -= 512;
        x -= 55;
        int y = -sprite[2] + ((sprite[3] & 1) << 8) + 3;
        DrawSprite(ScreenHeight * Width, palette, 0x1800, playerTiles, -x << 16, (16 - y) << 16,
            0x10000, 2, (sprite[4] & 1) != 0);
    }

    private void DrawSprite(int target, int palette, int address, byte[] tiles, int sourceX,
        int sourceY, int step, int planes, bool flip)
    {
        int transparent = (1 << planes) - 1;
        int tileMask = (tiles.Length / 64 - 1) >> 8;
        if (flip) sourceX = (128 << 16) - sourceX - 1;
        int stepX = flip ? -step : step;
        for (int y = 0; y < ScreenHeight; y++, sourceY += step, target += Width)
        {
            int sy = sourceY >> 16;
            if ((uint)sy >= 256) continue;
            int tileRow = (sy & 7) * 8;
            int row = address + (sy >> 3) * 64;

            for (int x = 0, sx = sourceX; x < Width; x++, sx += stepX)
            {
                int px = sx >> 16;
                if ((uint)px >= 128) continue;
                int cell = row + (px >> 3) * 4;
                int attr = ram[cell + 3], tile = ram[cell] | ((ram[cell + 1] & tileMask) << 8);
                int tileX = px & 7;
                if ((attr & 0x80) != 0) tileX ^= 7;
                int pen = tiles[tile * 64 + tileRow + tileX];
                if (pen != transparent)
                    Pixels[target + x] = colours[palette + ((attr << planes) & 0xff) + pen];
            }
        }
    }

    private static byte[] DecodeTiles(byte[] rom, int planeSize, int planes, bool swapped)
    {
        var tiles = new byte[planeSize * 8];
        for (int row = 0; row < planeSize; row++)
        {
            for (int plane = 0; plane < planes; plane++)
            {
                int offset = row + plane * planeSize;
                if (swapped)
                    offset = (offset & ~0x1800) | ((offset & 0x800) << 1) | ((offset & 0x1000) >> 1);
                int data = IsGraphicsSocketPopulated(offset, planeSize) && offset < rom.Length ? rom[offset] : 0xff;
                for (int x = 0; x < 8; x++)
                    tiles[row * 8 + x] |= (byte)(((data >> (7 - x)) & 1) << plane);
            }
        }
        return tiles;
    }

    private static bool IsGraphicsSocketPopulated(int offset, int planeSize) => planeSize switch
    {
        0x10000 => (offset & 0xffff) < 0xa000 || offset < 0x20000 && (offset & 0xe000) == 0xc000,
        0x8000 => (offset & 0x4000) == 0,
        _ => true
    };
}
