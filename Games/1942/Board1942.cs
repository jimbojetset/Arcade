using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.Capcom1942;

internal sealed partial class Board1942 : IGameBoard, IZ80Bus
{
    private readonly byte[] program, characterRom, tileRom, spriteRom, charProm, tileProm, spriteProm, irqProm;
    private readonly byte[] ram = new byte[0x1000], characters = new byte[0x800], tiles = new byte[0x400];
    private readonly HighScoreRam highScores;
    private readonly byte[] sprites = new byte[0x80], soundLatch = new byte[2];
    private readonly uint[] palette = new uint[256];
    private readonly short[] samples = new short[806];
    private readonly Z80 gameCpu, soundCpu;
    private readonly SoundBus sound;
    private long frameTime, soundEpoch;
    private int bank, paletteBank, scroll, sampleCount, audioFraction;
    private bool flip, soundReset;
    private byte irqVector;
    private Controls controls;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[256 * 224];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => highScores;

    private Board1942(IReadOnlyDictionary<string, byte[]> roms)
    {
        highScores = new HighScoreRam(ram.AsMemory(0x800, 25 * 16), ram.AsMemory(0x40, 8));
        program = roms["maincpu"];
        characterRom = roms["gfx1"];
        tileRom = roms["gfx2"];
        spriteRom = roms["gfx3"];
        charProm = roms["charprom"];
        tileProm = roms["tileprom"];
        spriteProm = roms["sprprom"];
        irqProm = roms["irqprom"];
        byte[] colours = roms["palproms"];
        for (int i = 0; i < 256; i++)
            palette[i] = 0xff000000u | (uint)(Intensity(colours[i]) << 16 |
                Intensity(colours[i + 0x100]) << 8 | Intensity(colours[i + 0x200]));
        gameCpu = new Z80(this);
        sound = new SoundBus(this, roms["audiocpu"]);
        soundCpu = new Z80(sound);
    }

    private static int Intensity(int bits) => (bits & 1) * 0x0e + ((bits >> 1) & 1) * 0x1f +
        ((bits >> 2) & 1) * 0x43 + ((bits >> 3) & 1) * 0x8f;

    private int Input(Controls key, int bit) => (controls & key) == 0 ? 0 : bit;

    private byte PlayerInputs() => (byte)(0xff ^ Input(Controls.Right, 1) ^ Input(Controls.Left, 2) ^
        Input(Controls.Down, 4) ^ Input(Controls.Up, 8) ^ Input(Controls.Fire, 16) ^ Input(Controls.Fire2, 32));

    public byte ReadMemory(ushort a) => a switch
    {
        < 0x8000 => program[a],
        < 0xa000 when bank == 1 => program[0x14000 + (a & 0x1fff)],
        < 0xc000 when bank == 0 || bank == 2 => program[0x10000 + bank * 0x4000 + (a & 0x3fff)],
        0xc000 => (byte)(0xff ^ Input(Controls.Start1, 1) ^ Input(Controls.Start2, 2) ^ Input(Controls.Coin, 0x80)),
        0xc001 => PlayerInputs(),
        0xc002 => (dipSettings & 8) != 0 ? PlayerInputs() : (byte)0xff,
        0xc003 => (byte)dipSettings,
        0xc004 => (byte)(dipSettings >> 8),
        >= 0xd000 and < 0xd800 => characters[a & 0x7ff],
        >= 0xd800 and < 0xdc00 => tiles[a & 0x3ff],
        >= 0xe000 and < 0xf000 => ram[a & 0xfff],
        _ => 0xff
    };

    public void WriteMemory(ushort a, byte value)
    {
        switch (a)
        {
            case 0xc800 or 0xc801: soundLatch[a & 1] = value; break;
            case 0xc802: scroll = (scroll & 0xff00) | value; break;
            case 0xc803: scroll = (scroll & 0xff) | (value << 8); break;
            case 0xc804:
                flip = (value & 0x80) != 0;
                bool reset = (value & 0x10) != 0;
                if (reset != soundReset)
                {
                    soundEpoch = gameCpu.TStates;
                    if (reset) { soundCpu.Reset(); soundCpu.IntLine = false; }
                }
                soundReset = reset;
                break;
            case 0xc805: paletteBank = value & 3; break;
            case 0xc806: bank = value & 3; break;
            case >= 0xcc00 and < 0xcc80: sprites[a & 0x7f] = value; break;
            case >= 0xd000 and < 0xd800: characters[a & 0x7ff] = value; break;
            case >= 0xd800 and < 0xdc00: tiles[a & 0x3ff] = value; break;
            case >= 0xe000 and < 0xf000: ram[a & 0xfff] = value; break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        gameCpu.IntLine = false;
        return irqVector;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        sampleCount = 0;
        for (int line = 0; line < 262; line++)
        {
            int irq = irqProm[line & 255];
            if ((irq & 8) != 0)
            {
                irqVector = (byte)(0xc7 | ((irq << 3) & 0x18));
                gameCpu.IntLine = true;
            }
            if ((irq & 4) != 0 && !soundReset) soundCpu.IntLine = true;

            for (int part = 0; part < 12; part++)
            {
                frameTime += 16;
                while (gameCpu.TStates < frameTime)
                {
                    gameCpu.Step();
                    if (gameCpu.PC == 0x0415)
                        highScores.Initialize();
                    else if (gameCpu.PC is 0x6add or 0x6cdf)
                        highScores.Capture();
                }
                while (!soundReset && soundCpu.TStates + soundEpoch < frameTime) soundCpu.Step();
                audioFraction += 16 * 48000;
                if (audioFraction >= 3_000_000)
                {
                    audioFraction -= 3_000_000;
                    samples[sampleCount++] = sound.Sample();
                }
            }
            if (line is >= 16 and < 240) DrawLine(line);
        }
    }

    private void DrawLine(int screenY)
    {
        int y = flip ? 255 - screenY : screenY;
        int row = (screenY - 16) * 256;
        for (int x = 0; x < 256; x++)
        {
            int screenX = flip ? 255 - x : x;
            int sx = (screenX + (flip ? -scroll : scroll)) & 511;
            int index = (sx / 16) * 32 + y / 16;
            int flags = tiles[index + 16];
            int py = (y & 15) ^ ((flags & 0x40) == 0 ? 0 : 15);
            int px = (sx & 15) ^ ((flags & 0x20) == 0 ? 0 : 15);
            int offset = (tiles[index] | ((flags & 0x80) << 1)) * 32 + py + (px & 8) * 2;
            int bit = 7 - (px & 7);
            int pen = ((tileRom[offset] >> bit) & 1) * 4 + ((tileRom[0x4000 + offset] >> bit) & 1) * 2 +
                ((tileRom[0x8000 + offset] >> bit) & 1);
            Pixels[row + x] = palette[(paletteBank << 4) | (tileProm[(flags & 31) * 8 + pen] & 15)];
        }

        for (int i = 31; i >= 0; i--)
        {
            if (i >= 16 && (i < 24) != (y < 128)) continue;
            int offset = i * 4, flags = sprites[offset + 1];
            int x = sprites[offset + 3] - ((flags & 16) << 4);
            int height = (flags >> 6) == 3 ? 256 : 16 << (flags >> 6);
            int sy = y - sprites[offset + 2];
            if ((uint)sy >= height) continue;
            int code = (sprites[offset] & 127) | ((flags & 32) << 2) | ((sprites[offset] & 128) << 1);
            code = (code & ~(height / 16 - 1)) + sy / 16;
            for (int sx = 0; sx < 16; sx++)
            {
                if ((uint)(x + sx) >= 256) continue;
                int byteOffset = code * 64 + 2 * (sy & 15) + ((sx >> 2) & 1) + ((sx & 8) << 2);
                int bit = 7 - (sx & 3);
                int hi = spriteRom[0x8000 + byteOffset] >> (bit - 4), lo = spriteRom[byteOffset] >> (bit - 4);
                int pen = (hi & 1) * 8 + ((hi >> 4) & 1) * 4 + (lo & 1) * 2 + ((lo >> 4) & 1);
                if (pen == 15) continue;
                uint colour = palette[0x40 | (spriteProm[(flags & 15) * 16 + pen] & 15)];
                Pixels[row + (flip ? 255 - x - sx : x + sx)] = colour;
            }
        }

        for (int x = 0; x < 256; x++)
        {
            int sx = flip ? 255 - x : x;
            int index = (y >> 3) * 32 + (sx >> 3), flags = characters[0x400 + index];
            int code = characters[index] | ((flags & 0x80) << 1);
            int value = characterRom[code * 16 + 2 * (y & 7) + ((sx & 4) >> 2)];
            int bits = value >> (3 - (sx & 3));
            int pen = (bits & 1) * 2 + ((bits >> 4) & 1);
            if (pen != 0) Pixels[row + x] = palette[0x80 | (charProm[(flags & 63) * 4 + pen] & 15)];
        }
    }

    private sealed class SoundBus(Board1942 board, byte[] program) : IZ80Bus
    {
        private readonly byte[] ram = new byte[0x800];
        private readonly Ay8910 ay1 = new(1_500_000), ay2 = new(1_500_000);

        public byte ReadMemory(ushort address) => address switch
        {
            < 0x4000 => program[address],
            >= 0x4000 and < 0x4800 => ram[address & 0x7ff],
            0x6000 or 0x6001 => board.soundLatch[address & 1],
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            switch (address)
            {
                case >= 0x4000 and < 0x4800: ram[address & 0x7ff] = value; break;
                case 0x8000: ay1.Select(value); break;
                case 0x8001: ay1.Write(value); break;
                case 0xc000: ay2.Select(value); break;
                case 0xc001: ay2.Write(value); break;
            }
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            board.soundCpu.IntLine = false;
            return 0xff;
        }

        public short Sample() => (short)((ay1.Sample() + ay2.Sample()) / 2);
    }
}
