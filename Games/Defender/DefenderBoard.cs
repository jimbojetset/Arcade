using Arcade.CPU;

namespace Arcade.Defender;

internal sealed class DefenderBoard : IGameBoard, IZ80Bus
{
    private const int Width = 512, Height = 192, Clock = 6000000, LineClocks = 384;
    private const ushort RedefineKeysRead = 0x8e67;
    private readonly byte[] bios, ram = new byte[0x80000];
    private readonly byte[] clut = new byte[16], keys = new byte[8];
    private readonly Z80 cpu;
    private readonly SamDrive drive;
    private readonly Saa1099 sound = new();
    private readonly DallasClock dallas = new();
    private readonly short[] audio = new short[960];
    private uint dips = Game.DefaultDips;
    private int lower = 0x0f, upper = 1, video = 0x81, border, interruptLine = 255, interruptStatus = 31, attribute;
    private int frames, sampleCount;
    private long clocks, audioClocks, endInterrupt;

    private DefenderBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        bios = roms["firmware"];
        drive = new SamDrive(roms["floppy"]);
        cpu = new Z80(this);
        Array.Fill(Pixels, 0xff000000);
    }

    public static readonly GameDefinition Game = new("defender", "Defender", "SAM Coupé arcade conversion (2007 update)",
        Width, Height, 0, 6000000.0 / (384 * 312),
        [
            new("rom30.z5", 0x8000, "d390f0be420dfb12b1e54a4f528b5055d7d97e2a", "firmware", 0, AlternateName: "ROM30"),
            new("defender.dsk", 819200, "ca61982b9a31aca5a6cfe136387cc0529081ddd6", "floppy", 0)
        ],
        roms => new DefenderBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DipSwitches = [DipSwitch.Toggle("Swap thrust and reverse", 1)]
    };

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => audio.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => dallas;
    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x4000 && (lower & 32) == 0) return bios[address];
        if (address >= 0xc000 && (lower & 64) != 0) return bios[address - 0x8000];
        return address >= 0x8000 && (upper & 128) != 0 ? (byte)255 : ram[RamAddress(address)];
    }

    public void WriteMemory(ushort address, byte data)
    {
        if (address < 0x4000 && (lower & 128) != 0 || address >= 0x8000 && (upper & 128) != 0) return;
        ram[RamAddress(address)] = data;
    }

    private int RamAddress(int address)
    {
        int pages = address < 0x8000 ? lower : upper;
        return (((pages + ((address >> 14) & 1)) & 31) << 14) | (address & 0x3fff);
    }

    public byte ReadPort(ushort address)
    {
        int port = address & 255;
        if (port is >= 0xe0 and <= 0xe7) return drive.Read(port, cpu.TStates);
        if (dallas.Handles(address)) return dallas.Read(address);
        return port switch
        {
            0xf8 => (byte)((address & 0x100) != 0 ? VideoLine() : (((int)(cpu.TStates % LineClocks) * 2) & 0xfc) | (border & 1)),
            0xf9 => (byte)((Keyboard(address) & 0xe0) | interruptStatus),
            0xfa => (byte)lower,
            0xfb => (byte)upper,
            0xfc => (byte)video,
            0xfe => ReadKeyboard(address),
            0xff => (byte)attribute,
            _ => 255
        };
    }

    public void WritePort(ushort address, byte value)
    {
        int port = address & 255;
        if (port is >= 0xe0 and <= 0xe7) { drive.Write(port, value); return; }
        if (dallas.Handles(address)) { dallas.Write(address, value); return; }
        switch (port)
        {
            case 0xf8: clut[(address >> 8) & 15] = (byte)(value & 127); break;
            case 0xf9: interruptLine = value; break;
            case 0xfa: lower = value; break;
            case 0xfb: upper = value; break;
            case 0xfc: video = value; break;
            case 0xfe: border = value; break;
            case 0xff when (address & 0x100) != 0: sound.Select(value); break;
            case 0xff: sound.Write(value); break;
        }
    }

    private int VideoLine()
    {
        int y = (int)(cpu.TStates / LineClocks % 312) - 37;
        return (uint)y < 192 ? y : 192;
    }

    private byte ReadKeyboard(ushort port)
    {
        int matrix = Keyboard(port);
        if (port == 0xbffe && cpu.PC == RedefineKeysRead) matrix |= 4;
        return (byte)(0xa0 | (matrix & 31));
    }

    private int Keyboard(int port)
    {
        int data = 255;
        for (int row = 0; row < keys.Length; row++)
            if ((port & (0x100 << row)) == 0) data &= keys[row];
        return data;
    }

    private void SetKeyboard(Controls input)
    {
        Array.Fill(keys, (byte)255);
        if (!drive.Started)
        {
            if (frames > 45 && (frames % 30) < 10) keys[2] &= 127;
            return;
        }

        if ((input & Controls.Start1) != 0) keys[3] &= 254;
        if ((input & Controls.Start2) != 0) keys[3] &= 253;
        if ((input & Controls.Up) != 0) keys[2] &= 254;
        if ((input & Controls.Down) != 0) keys[1] &= 254;
        if ((input & Controls.Right) != 0) keys[5] &= (byte)((dips & 1) == 0 ? 253 : 254);
        if ((input & Controls.Left) != 0) keys[5] &= (byte)((dips & 1) == 0 ? 254 : 253);
        if ((input & Controls.Fire) != 0) keys[6] &= 251;
        if ((input & Controls.Fire2) != 0) keys[7] &= 254;
        if ((input & Controls.Fire3) != 0) keys[6] &= 239;
    }

    public void RunFrame(Controls input)
    {
        frames++;
        SetKeyboard(input);
        sampleCount = 0;
        for (int line = 0; line < 312; line++)
        {
            if (line is >= 37 and < 229) DrawLine(line - 37);
            if (line == 275) Interrupt(8);
            if (interruptLine < 192 && line == 37 + interruptLine) Interrupt(1);
            clocks += LineClocks;
            while (cpu.TStates < clocks)
            {
                if (cpu.IntLine && cpu.TStates >= endInterrupt)
                {
                    interruptStatus = 31;
                    cpu.IntLine = false;
                }
                cpu.Step();
            }
            audioClocks += 48000 * LineClocks;
            while (audioClocks >= Clock)
            {
                audio[sampleCount++] = sound.Sample((border & 16) != 0);
                audioClocks -= Clock;
            }
        }
    }

    private void Interrupt(int source)
    {
        cpu.IntLine = true;
        interruptStatus &= ~source;
        endInterrupt = cpu.TStates + 120;
    }

    private void DrawLine(int y)
    {
        Span<uint> line = Pixels.AsSpan(y * Width, Width);
        int mode = (video >> 5) & 3;
        if ((border & 128) != 0 && mode >= 2)
        {
            line.Fill(0xff000000);
            return;
        }

        int offset = (video & (mode >= 2 ? 30 : 31)) << 14;
        if (mode >= 2)
        {
            int source = offset + y * 128;
            for (int x = 0; x < 128; x++)
            {
                int pixel = ram[source + x], pos = x * 4;
                if (mode == 3)
                {
                    line[pos] = line[pos + 1] = Color(pixel >> 4);
                    line[pos + 2] = line[pos + 3] = Color(pixel & 15);
                }
                else
                {
                    int bank = (upper >> 5) & 3;
                    for (int i = 0; i < 4; i++) line[pos + i] = Color(bank * 4 + ((pixel >> (6 - i * 2)) & 3));
                }
            }
            attribute = ram[source + 2];
        }
        else for (int x = 0; x < 32; x++)
        {
            int screenAddress = mode == 0 ? ((y & 192) << 5) | ((y & 7) << 8) | ((y & 56) << 2) : y * 32;
            int attributeAddress = mode == 0 ? 0x1800 + (y >> 3) * 32 : 0x2000 + screenAddress;
            attribute = ram[offset + attributeAddress + x];
            int bits = ram[offset + screenAddress + x];
            uint ink = Color((attribute & 7) | ((attribute >> 3) & 8)), paper = Color((attribute >> 3) & 15);
            for (int bit = 0; bit < 8; bit++) line[x * 16 + bit * 2] = line[x * 16 + bit * 2 + 1] =
                (bits & (128 >> bit)) != 0 ? ink : paper;
        }
    }

    private uint Color(int index)
    {
        int color = clut[index], intensity = (color >> 3) & 1;
        int r = ((color >> 3) & 4) | (color & 2) | intensity;
        int g = ((color >> 4) & 4) | ((color >> 1) & 2) | intensity;
        int b = ((color >> 2) & 4) | ((color << 1) & 2) | intensity;
        return 0xff000000u | (uint)((r * 255 / 7) << 16 | (g * 255 / 7) << 8 | b * 255 / 7);
    }
}
