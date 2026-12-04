using Arcade.CPU;

namespace Arcade.Berzerk;

internal sealed partial class BerzerkBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, LineClocks = 160, Lines = 262;
    private readonly byte[] program, nvram = new byte[0x400], video = new byte[0x2000], colours = new byte[0x800];
    private readonly Z80 cpu;
    private readonly HighScoreRam scores;
    private readonly BerzerkSound sound;
    private uint dips = Game.DefaultDips;
    private Controls controls;
    private long clocks, audioClocks;
    private int line, shift, shifter, sampleCount;
    private bool collision, irqEnabled, nmiEnabled;
    private static readonly uint[] Palette = MakePalette();
    private readonly short[] samples = new short[806];

    private BerzerkBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        sound = new BerzerkSound(roms["speech"]);
        cpu = new Z80(this);
        scores = new HighScoreRam(video.AsMemory(0x301, 0x3d));
    }

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if ((address & 0xf800) == 0x0800) return nvram[address & 0x3ff];
        if (address < 0x4000) return address < program.Length ? program[address] : (byte)0xff;
        if (address < 0x8000) return video[address & 0x1fff];
        return address < 0xc000 ? colours[address & 0x7ff] : (byte)0xff;
    }

    public void WriteMemory(ushort address, byte data)
    {
        if ((address & 0xf800) == 0x0800) nvram[address & 0x3ff] = data;
        else if (address is >= 0x4000 and < 0x6000) video[address & 0x1fff] = data;
        else if (address is >= 0x6000 and < 0x8000) WriteMagic(address & 0x1fff, data);
        else if (address is >= 0x8000 and < 0xc000) colours[address & 0x7ff] = data;
    }

    private void WriteMagic(int index, int value)
    {
        int a = ((shifter << 8 | value) >> (shift & 7)) & 255;
        if ((shift & 8) != 0)
        {
            a = ((a & 0x55) << 1) | ((a >> 1) & 0x55);
            a = ((a & 0x33) << 2) | ((a >> 2) & 0x33);
            a = (a << 4 | a >> 4) & 255;
        }
        int b = video[index];
        collision |= (a & b) != 0;
        video[index] = (byte)((shift >> 4) switch
        {
            0 => a, 1 => a | b, 2 => a | ~b, 3 => 255,
            4 => a & b, 5 => b, 6 => ~(a ^ b), 7 => ~a | b,
            8 => a & ~b, 9 => a ^ b, 10 => ~b, 11 => ~(a & b),
            12 => 0, 13 => ~a & b, 14 => ~(a | b), _ => ~a
        });
        shifter = value & 127;
    }

    private int Active(Controls key, int bit) => (controls & key) != 0 ? bit : 0;

    public byte ReadPort(ushort port)
    {
        int address = port & 255;
        if (address is >= 0x40 and <= 0x47) return sound.Read(address & 7);
        if (address is >= 0x60 and < 0x80) address &= ~0x18;
        int player = 0xff ^ (Active(Controls.Left, 1) | Active(Controls.Right, 2) |
            Active(Controls.Up, 4) | Active(Controls.Down, 8) | Active(Controls.Fire, 16));
        switch (address)
        {
            case 0x48: return (byte)player;
            case 0x49: return (byte)(0xff ^ (Active(Controls.Start1, 1) | Active(Controls.Start2, 2) | Active(Controls.Coin, 128)));
            case 0x4a: return (byte)((player & 127) | (byte)(dips >> 24 & 128));
            case 0x4c: nmiEnabled = true; return 0;
            case 0x4d: nmiEnabled = false; return 0;
            case 0x4e: return (byte)((collision ? 128 : 0) | (line < 32 || line >= 256 ? 1 : 0));
            case 0x60: return (byte)(dips >> 8);
            case 0x61: return (byte)dips;
            case 0x62: return (byte)(0xf0 | (dips >> 24 & 15));
            case 0x63: return (byte)(0xf0 | (dips >> 20 & 15));
            case 0x64: return (byte)(0xf0 | (dips >> 16 & 15));
            case 0x65: return 0x7e;
            case 0x66:
            case 0x67: return 0;
            default: return 0xff;
        }
    }

    public void WritePort(ushort port, byte data)
    {
        int address = port & 255;
        if (address is >= 0x40 and <= 0x47) sound.Write(address & 7, data);
        switch (address)
        {
            case 0x4b: shift = data; shifter = 0; collision = false; break;
            case 0x4c: nmiEnabled = true; break;
            case 0x4d: nmiEnabled = false; break;
            case 0x4f: irqEnabled = (data & 1) != 0; break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        cpu.IntLine = false;
        return 0xfc;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        sampleCount = 0;
        for (line = 0; line < Lines; line++)
        {
            if (irqEnabled && (line == 128 || line == 256)) cpu.IntLine = true;
            if (nmiEnabled && ((line >= 48 && line <= 240 && (line & 31) == 16) || line == 16))
            {
                cpu.NmiLine = true;
                cpu.NmiLine = false;
            }
            clocks += LineClocks;
            while (cpu.TStates < clocks) cpu.Step();
            audioClocks += 48000L * LineClocks;
            while (audioClocks >= 2500000)
            {
                samples[sampleCount++] = sound.Sample();
                audioClocks -= 2500000;
            }
        }
        if (video[0x301] == 0x42)
        {
            scores.Initialize();
            scores.Capture();
        }
        for (int offset = 0x400; offset < video.Length; offset++)
        {
            int colour = colours[((offset >> 2) & 0x7e0) | (offset & 31)];
            int bits = video[offset], dst = (offset - 0x400) * 8;
            for (int x = 0; x < 8; x++)
                Pixels[dst + x] = (bits & (0x80 >> x)) == 0 ? 0xff000000u : Palette[x < 4 ? colour >> 4 : colour & 15];
        }
    }

    private static uint[] MakePalette()
    {
        var pens = new uint[16];
        for (int i = 0; i < pens.Length; i++)
        {
            uint level = i < 8 ? 174u : 255u;
            pens[i] = 0xff000000 | ((i & 1) != 0 ? level << 16 : 0) |
                ((i & 2) != 0 ? level << 8 : 0) | ((i & 4) != 0 ? level : 0);
        }
        return pens;
    }
}
