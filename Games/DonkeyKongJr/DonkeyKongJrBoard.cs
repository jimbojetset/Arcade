using Arcade.CPU;

namespace Arcade.DonkeyKongJr;

internal sealed partial class DonkeyKongJrBoard : IGameBoard, IZ80Bus
{
    private readonly byte[] program, characterRom, spriteRom, colourProm;
    private readonly byte[] ram = new byte[0x1000], spriteRam = new byte[0x400], video = new byte[0x400];
    private readonly HighScoreRam highScores;
    private readonly ushort[] dmaRegisters = new ushort[8];
    private readonly uint[] palette = new uint[256];
    private readonly short[] samples = new short[792];
    private readonly Z80 z80;
    private readonly SoundMb8884 sound;
    private long frameClocks, stolenClocks;
    private int paletteBank, spriteBank, characterBank;
    private bool nmiEnabled, flip, dmaHighByte, dmaRequest, coinPressed;
    private byte dmaMode, dmaStatus;
    private bool scoresReady;
    private long lastScoreWrite;
    private Controls controls;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[256 * 224];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => highScores;

    private DonkeyKongJrBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(ram.AsMemory(0x105, 0x9e), ram.AsMemory(0xb8, 3),
            video.AsMemory(0x261, 1), video.AsMemory(0x241, 1), video.AsMemory(0x221, 1),
            video.AsMemory(0x201, 1), video.AsMemory(0x1e1, 1), video.AsMemory(0x1c1, 1),
            video.AsMemory(0x1a1, 1));
        program = ConnectProgramRoms(roms["maincpu"]);
        characterRom = roms["gfx1"];
        spriteRom = roms["gfx2"];
        colourProm = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
        {
            int low = ~colourProm[i], high = ~colourProm[0x100 + i];
            int r = Intensity(high >> 1), g = Intensity(((high & 1) << 2) | ((low >> 2) & 3));
            int b = (low & 1) * 0x55 + ((low >> 1) & 1) * 0xaa;
            palette[i] = 0xff000000u | (uint)((i & 3) == 0 ? 0 : r << 16 | g << 8 | b);
        }
        z80 = new Z80(this);
        sound = new SoundMb8884(roms["soundcpu"]);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x21 + ((bits >> 1) & 1) * 0x47 + ((bits >> 2) & 1) * 0x97;
    private static byte[] ConnectProgramRoms(byte[] chips)
    {
        int[] addresses = [0x0000, 0x0800, 0x3000, 0x3800, 0x2000, 0x4800, 0x1000, 0x5800,
            0x4000, 0x2800, 0x5000, 0x1800];
        byte[] mapped = new byte[0x6000];
        for (int i = 0; i < addresses.Length; i++)
            chips.AsSpan(i * 0x800, 0x800).CopyTo(mapped.AsSpan(addresses[i]));
        return mapped;
    }

    private int Input(Controls key, int bit) => (controls & key) == 0 ? 0 : bit;

    public byte ReadMemory(ushort a)
    {
        return a switch
        {
            < 0x6000 => program[a],
            < 0x7000 => ram[a - 0x6000],
            >= 0x7000 and < 0x7400 => spriteRam[a & 0x3ff],
            >= 0x7400 and < 0x7800 => video[a & 0x3ff],
            >= 0x7800 and < 0x7810 => ReadDma(a & 15),
            0x7c00 => PlayerInputs(),
            0x7c80 => (dipSettings & 0x80) == 0 ? PlayerInputs() : (byte)0,
            0x7d00 => ReadSystem(),
            0x7d80 => (byte)dipSettings,
            _ => 0xff
        };
    }

    private byte PlayerInputs() => (byte)(Input(Controls.Right, 1) | Input(Controls.Left, 2) |
        Input(Controls.Up, 4) | Input(Controls.Down, 8) | Input(Controls.Fire, 0x10));

    private byte ReadSystem()
    {
        return (byte)(Input(Controls.Start1, 4) | Input(Controls.Start2, 8) |
            0x40 | (coinPressed ? 0x80 : 0));
    }

    public void WriteMemory(ushort a, byte value)
    {
        switch (a)
        {
            case >= 0x6000 and < 0x7000:
                ram[a - 0x6000] = value;
                if (a is >= 0x6105 and < 0x61a3 or >= 0x60b8 and <= 0x60ba)
                    lastScoreWrite = frameClocks;
                break;
            case >= 0x7000 and < 0x7400: spriteRam[a & 0x3ff] = value; break;
            case >= 0x7400 and < 0x7800: video[a & 0x3ff] = value; break;
            case >= 0x7800 and < 0x7810: WriteDma(a & 15, value); break;
            case 0x7c00: sound.Command = (byte)(value & 0x1f); break;
            case >= 0x7c80 and <= 0x7c87:
                if (a == 0x7c80) characterBank = value & 1;
                if (a == 0x7c81) sound.WritePort2Input(value);
                break;
            case >= 0x7d00 and <= 0x7d07: sound.WriteLatch(a & 7, value); break;
            case 0x7d80: sound.Interrupt = value != 0; break;
            case 0x7d81: sound.WriteLanding(value); break;
            case 0x7d82: flip = (value & 1) != 0; break;
            case 0x7d83: spriteBank = value & 1; break;
            case 0x7d84:
                nmiEnabled = (value & 1) != 0;
                if (!nmiEnabled) z80.NmiLine = false;
                break;
            case 0x7d85: dmaRequest = (value & 1) != 0; break;
            case 0x7d86 or 0x7d87:
                int bit = a & 1;
                paletteBank = (paletteBank & ~(1 << bit)) | ((value & 1) << bit);
                break;
        }
    }

    private void WriteDma(int register, byte data)
    {
        if (register < 8)
        {
            dmaRegisters[register] = (ushort)(dmaHighByte
                ? (dmaRegisters[register] & 255) | (data << 8)
                : (dmaRegisters[register] & 0xff00) | data);
            dmaHighByte = !dmaHighByte;
        }
        else if (register == 8) dmaMode = data;
    }

    private byte ReadDma(int register)
    {
        if (register < 8)
        {
            int value = dmaRegisters[register] >> (dmaHighByte ? 8 : 0);
            dmaHighByte = !dmaHighByte;
            return (byte)value;
        }
        if (register != 8) return 0xff;
        byte status = dmaStatus;
        dmaStatus = 0;
        return status;
    }

    private void TransferSprites()
    {
        dmaRequest = false;
        int count = Math.Min(dmaRegisters[1] & 0x3fff, dmaRegisters[3] & 0x3fff) + 1;
        for (int n = 0; n < count; n++)
        {
            ushort from = dmaRegisters[0]++;
            ushort to = dmaRegisters[2]++;
            if (to is >= 0x7000 and < 0x7400) spriteRam[to & 0x3ff] = ReadMemory(from);
            else if (to is >= 0x6000 and < 0x7000) ram[to - 0x6000] = ReadMemory(from);
        }
        dmaRegisters[1] = (ushort)((dmaRegisters[1] & 0xc000) | ((dmaRegisters[1] - count) & 0x3fff));
        dmaRegisters[3] = (ushort)((dmaRegisters[3] & 0xc000) | ((dmaRegisters[3] - count) & 0x3fff));
        dmaStatus |= 3;
        if ((dmaMode & 0x40) != 0) dmaMode &= 0xfc;
        stolenClocks += count * 8L;
    }

    public void RunFrame(Controls input)
    {
        coinPressed = (input & Controls.Coin) != 0 && (controls & Controls.Coin) == 0;
        controls = input;
        for (int i = 0; i < samples.Length; i++)
        {
            if (i == 720 && nmiEnabled)
            {
                z80.NmiLine = false;
                z80.NmiLine = true;
            }
            long deadline = frameClocks + (i + 1) * 64;
            while (z80.TStates + stolenClocks < deadline)
            {
                z80.Step();
                if (dmaRequest && (dmaMode & 3) == 3) TransferSprites();
            }
            samples[i] = sound.Sample();
        }
        frameClocks += 192 * 264;
        if (!scoresReady && ram[0x105] == 0x10 && ram[0x1a2] == 0x10 &&
            ram[0xb8] == 0x50 && ram[0xba] == 0 && video[0x261] == 0x10 &&
            video[0x241] == 0 && video[0x221] == 0 && video[0x201] == 7 &&
            video[0x1e1] == 6 && video[0x1c1] == 5 && video[0x1a1] == 0)
        {
            highScores.Initialize();
            scoresReady = true;
        }
        if (scoresReady && frameClocks - lastScoreWrite >= 60 * 192 * 264 && NameEntryComplete())
            highScores.Capture();
        Render();
    }

    private bool NameEntryComplete()
    {
        for (int entry = 0; entry < 5; entry++)
            if (ram[0x11c + entry * 0x22] is 1 or 3)
                return false;
        return true;
    }

    private void Render()
    {
        for (int y = 16; y < 240; y++)
        {
            int row = (y - 16) * 256;
            int ty = flip ? 255 - y : y;
            for (int x = 0; x < 256; x++)
            {
                int tx = flip ? 255 - x : x;
                int code = video[(ty >> 3) * 32 + (tx >> 3)] | characterBank << 8;
                int offset = code * 8 + (ty & 7);
                int bit = 7 - (tx & 7);
                int pen = ((characterRom[offset + 0x1000] >> bit) & 1) * 2 + ((characterRom[offset] >> bit) & 1);
                int colour = (colourProm[0x200 + (ty >> 5) * 32 + (tx >> 3)] & 15) + paletteBank * 16;
                Pixels[row + x] = palette[colour * 4 + pen];
            }

            int counterY = ((y - 1) & 255) ^ (flip ? 255 : 0);
            int first = spriteBank * 0x200, drawn = 0;
            for (int i = first; i < first + 0x200 && drawn < 16; i += 4)
            {
                int match = (spriteRam[i] + (flip ? 0xf8 : 0xfa) + counterY) & 255;
                if (match < 240) continue;
                drawn++;
                int code = spriteRam[i + 1] & 127;
                int flags = spriteRam[i + 2];
                int colour = (flags & 15) + paletteBank * 16;
                int py = (match & 15) ^ ((spriteRam[i + 1] & 0x80) != 0 ? 15 : 0);
                int x = (spriteRam[i + 3] - 8) & 255;
                bool flipSprite = ((flags & 128) != 0) ^ flip;
                if (flip) x = 240 - x;
                for (int dx = 0; dx < 16; dx++)
                {
                    int px = flipSprite ? 15 - dx : dx;
                    int offset = code * 16 + py + ((px & 8) << 8);
                    int bit = 7 - (px & 7);
                    int pen = ((spriteRom[offset + 0x1000] >> bit) & 1) * 2 + ((spriteRom[offset] >> bit) & 1);
                    if (pen != 0) Pixels[row + ((x + dx) & 255)] = palette[colour * 4 + pen];
                }
            }
        }
    }
}
