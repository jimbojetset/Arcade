using Arcade.CPU;

namespace Arcade.Rampage;

internal sealed partial class RampageBoard : IGameBoard, IZ80Bus, IDisposable
{
    private const int Width = 512, Height = 480, Clock = 5000000;
    private readonly byte[] program, tiles, objects;
    private readonly byte[] nvram = new byte[0x800], sprites = new byte[0x200], work = new byte[0x200], video = new byte[0x800];
    private readonly uint[] palette = new uint[64];
    private readonly bool[] occupied = new bool[Width * Height];
    private readonly Z80 cpu;
    private readonly Ctc ctc = new();
    private readonly SoundsGood sound;
    private readonly HighScoreRam scores;
    private readonly short[] samples = new short[1600];
    private Controls controls;
    private uint dips = Game.DefaultDips;
    private long frameClocks;
    private int watchdog;
    private bool flip;

    private RampageBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        tiles = roms["gfx1"];
        objects = roms["gfx2"];
        sound = new SoundsGood(roms["sound_even"], roms["sound_odd"]);
        cpu = new Z80(this);
        scores = new HighScoreRam(nvram.AsMemory());
        Array.Fill(palette, 0xff000000);
    }

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint values) => dips = values;
    public void Dispose() => sound.Dispose();

    public byte ReadMemory(ushort address)
    {
        if (address < 0xe000) return program[address];
        if (address >= 0xf800) return 0xff;
        if (address < 0xe800) return nvram[address & 0x7ff];
        if (address < 0xea00) return sprites[address & 0x1ff];
        if (address < 0xec00) return work[address & 0x1ff];
        return address >= 0xf000 ? video[address & 0x7ff] : (byte)0xff;
    }

    public void WriteMemory(ushort address, byte data)
    {
        if (address is >= 0xe000 and < 0xe800) nvram[address & 0x7ff] = data;
        else if (address is >= 0xe800 and < 0xea00) sprites[address & 0x1ff] = data;
        else if (address is >= 0xea00 and < 0xec00) work[address & 0x1ff] = data;
        else if (address is >= 0xec00 and < 0xf000)
        {
            int color = ((address & 1) << 8) | data, index = (address >> 1) & 63;
            palette[index] = 0xff000000u | (uint)(Color(color >> 6) << 16 | Color(color) << 8 | Color(color >> 3));
        }
        else if (address is >= 0xf000 and < 0xf800) video[address & 0x7ff] = data;
    }

    private static int Color(int bits) => ((bits & 7) * 255 + 3) / 7;
    private int Active(Controls key, int bit) => (controls & key) != 0 ? bit : 0;

    public byte ReadPort(ushort port)
    {
        int address = (byte)port;
        if (address is >= 0xf0) return ctc.Read(address & 3);
        if (address >= 0x80) return 255;
        int stick = Active(Controls.Up, 1) | Active(Controls.Right, 2) | Active(Controls.Down, 4) |
            Active(Controls.Left, 8) | Active(Controls.Fire, 16) | Active(Controls.Fire2 | Controls.Start1, 32);
        int value = (address & 7) switch
        {
            0 => (0xdf | (int)((dips >> 8) & 32)) ^ Active(Controls.Coin, 1),
            1 => 255 ^ stick,
            2 => 255 ^ (Active(Controls.Player2Up, 1) | Active(Controls.Player2Right, 2) |
                Active(Controls.Player2Down, 4) | Active(Controls.Player2Left, 8) |
                Active(Controls.Player2Fire, 16) | Active(Controls.Player2Fire2, 32)),
            3 => (byte)dips,
            4 => (127 ^ (Active(Controls.Player3Up, 1) | Active(Controls.Player3Right, 2) |
                Active(Controls.Player3Down, 4) | Active(Controls.Player3Left, 8) |
                Active(Controls.Player3Fire, 16) | Active(Controls.Player3Fire2, 32))) | ((sound.Status & 1) << 7),
            _ => 255
        };
        return (byte)value;
    }

    public void WritePort(ushort port, byte value)
    {
        int address = (byte)port;
        if (address is >= 0xf0) { ctc.Write(address & 3, value); return; }
        if (address == 6) sound.Write(value);
        switch (address & 0x87)
        {
            case 5: flip = (value & 64) != 0; break;
            case 7: watchdog = 0; break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc) => ctc.Acknowledge();
    public void ReturnFromInterrupt() => ctc.Return();

    public void RunFrame(Controls input)
    {
        controls = input;
        scores.Initialize();
        if (++watchdog >= 16)
        {
            cpu.Reset();
            ctc.Reset();
            frameClocks = 0;
            watchdog = 0;
        }

        long start = (frameClocks + 29) / 30;
        frameClocks += Clock;
        long end = (frameClocks + 29) / 30;
        for (int slice = 0; slice < samples.Length; slice++)
        {
            if (slice == 0 || slice == samples.Length / 2) ctc.Trigger(2);
            if (slice == 0) ctc.Trigger(3);
            long next = start + (end - start) * (slice + 1) / samples.Length;
            while (cpu.TStates < next)
            {
                cpu.IntLine = ctc.Interrupt;
                ctc.Advance(cpu.Step());
            }
            samples[slice] = sound.Sample();
        }
        scores.Capture();
        Draw();
    }

    private void Draw()
    {
        Array.Clear(occupied);
        for (int y = 0; y < Height; y++)
        {
            int sy = flip ? Height - 1 - y : y;
            for (int x = 0; x < Width; x++)
            {
                int sx = flip ? Width - 1 - x : x;
                int tile = ((sy >> 4) * 32 + (sx >> 4)) * 2;
                int flags = video[tile + 1], code = (video[tile] | ((flags & 3) << 8) | ((flags & 64) << 4)) & 1023;
                int pixelX = ((sx >> 1) & 7) ^ ((flags & 4) == 0 ? 0 : 7);
                int pixelY = ((sy >> 1) & 7) ^ ((flags & 8) == 0 ? 0 : 7);
                int index = code * 16 + pixelY * 2 + (pixelX >> 2), shift = 6 - 2 * (pixelX & 3);
                int pen = (((tiles[index + 0x4000] >> shift) & 3) * 4 | ((tiles[index] >> shift) & 3)) ^ 15;
                Pixels[y * Width + x] = palette[(((flags >> 4) & 3) ^ 3) * 16 + pen];
            }
        }

        for (int i = sprites.Length - 4; i >= 0; i -= 4)
        {
            if (sprites[i] == 0) continue;
            int flags = sprites[i + 1], code = sprites[i + 2] | ((flags & 8) << 5);
            int x = (sprites[i + 3] - 3) * 2, y = (241 - sprites[i]) * 2;
            if (flip) { x = 480 - x; y = 452 - y; }
            int colour = (~flags & 3) * 16;
            int flipX = (((flags & 16) != 0) ^ flip) ? 31 : 0, flipY = (((flags & 32) != 0) ^ flip) ? 31 : 0;
            for (int dy = 0; dy < 32; dy++)
            {
                if ((uint)(y + dy) >= Height) continue;
                int source = code * 128 + (dy ^ flipY) * 4;
                for (int dx = 0; dx < 32; dx++)
                {
                    if ((uint)(x + dx) >= Width) continue;
                    int target = (y + dy) * Width + x + dx;
                    if (occupied[target]) continue;
                    int sx = dx ^ flipX;
                    int index = source + ((sx >> 1) & 3) * 0x10000 + (sx >> 3);
                    int pixel = objects[index] >> (4 - (sx & 1) * 4) & 15;
                    if (pixel == 0) continue;
                    occupied[target] = true;
                    if (pixel != 8) Pixels[target] = palette[colour + pixel];
                }
            }
        }
    }
}
