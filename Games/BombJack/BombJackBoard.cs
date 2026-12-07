using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.BombJack;

internal sealed partial class BombJackBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FirstVisible = 16, Vblank = 240;
    private const int MainFrame = 256 * 264, SoundFrame = 192 * 264;
    private readonly byte[] program, foregroundTiles, backgroundTiles, spriteTiles, largeSpriteTiles;
    private readonly byte[] backgroundMap = new byte[0x2000];
    private readonly byte[] ram = new byte[0x1000], video = new byte[0x800], sprites = new byte[0x80];
    private readonly byte[] paletteRam = new byte[0x100], spriteSize = new byte[2];
    private readonly uint[] palette = new uint[128];
    private readonly Z80 cpu, soundCpu;
    private readonly SoundBus sound;
    private readonly short[] samples = new short[811];
    private readonly HighScoreRam scores;
    private long mainClock, soundClock, frame, scoreWrite;
    private uint dips = Game.DefaultDips;
    private byte background;
    private Controls controls;
    private bool nmiEnabled, flip, watchdogEnabled, scoresReady;
    private int watchdogFrames;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;

    private BombJackBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        roms["bgmaps"].CopyTo(backgroundMap, 0);
        foregroundTiles = Decode(roms["fgtiles"], 8);
        backgroundTiles = Decode(roms["bgtiles"], 16);
        byte[] spriteRom = roms["sprites"];
        spriteTiles = Decode(spriteRom, 16);
        largeSpriteTiles = Decode(spriteRom, 32);
        Array.Fill(palette, 0xff000000);
        scores = new HighScoreRam(ram.AsMemory(0xe2, 4), ram.AsMemory(0x100, 0x96));
        cpu = new Z80(this);
        sound = new SoundBus(roms["audiocpu"]);
        soundCpu = new Z80(sound);
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x8000 || address is >= 0xc000 and < 0xe000) return program[address];
        if (address < 0x9000) return ram[address & 0xfff];
        if (address < 0x9800) return video[address & 0x7ff];
        if (address is >= 0x9c00 and < 0x9e00) return paletteRam[address & 0xff];
        if (address is < 0xb000 or >= 0xb800) return 0xff;

        return (address & 7) switch
        {
            0 => Player(),
            1 => (dips & 0x40) == 0 ? Player() : (byte)0,
            2 => (byte)(0xf0 | Input(Controls.Coin, 1) | Input(Controls.Start1, 4) | Input(Controls.Start2, 8)),
            3 => FeedWatchdog(),
            4 => (byte)dips,
            5 => (byte)(dips >> 8),
            _ => 0xff
        };
    }

    private byte Player() => (byte)(Input(Controls.Right, 1) | Input(Controls.Left, 2) |
        Input(Controls.Up, 4) | Input(Controls.Down, 8) | Input(Controls.Fire, 16));

    private int Input(Controls button, int bit) => (controls & button) != 0 ? bit : 0;

    private byte FeedWatchdog()
    {
        watchdogFrames = 0;
        return 0xff;
    }

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0x8000 and < 0x9000)
        {
            int offset = address & 0xfff;
            if (ram[offset] != value && (offset is >= 0xe2 and < 0xe6 or >= 0x100 and < 0x196))
                scoreWrite = frame;
            ram[offset] = value;
        }
        else if (address is >= 0x9000 and < 0x9800) video[address & 0x7ff] = value;
        else if (address is >= 0x9800 and < 0x9a00) sprites[address & 0x7f] = value;
        else if (address is >= 0x9a00 and < 0x9c00) spriteSize[address & 1] = (byte)(value & 15);
        else if (address is >= 0x9c00 and < 0x9e00)
        {
            int offset = address & 0xff;
            paletteRam[offset] = value;
            int low = paletteRam[offset & ~1], high = paletteRam[offset | 1];
            palette[offset >> 1] = 0xff000000 | (uint)(((low & 15) * 17 << 16) | ((low >> 4) * 17 << 8) | (high & 15) * 17);
        }
        else if (address is >= 0x9e00 and < 0xa000) background = (byte)(value & 31);
        else if (address is >= 0xb000 and < 0xb800)
        {
            switch (address & 7)
            {
                case 0: nmiEnabled = (value & 1) != 0; if (!nmiEnabled) cpu.NmiLine = false; break;
                case 3: watchdogEnabled = (value & 1) != 0; break;
                case 4: flip = (value & 1) != 0; break;
            }
        }
        else if (address is >= 0xb800 and < 0xc000) sound.Latch = value;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        long mainStart = frame * MainFrame, soundStart = frame * SoundFrame;
        soundCpu.NmiLine = false;
        bool vblank = false;
        for (int i = 1; i <= samples.Length; i++)
        {
            int mainTarget = i * MainFrame / samples.Length;
            if (!vblank && mainTarget >= Vblank * 256)
            {
                RunTo(mainStart + Vblank * 256, soundStart + Vblank * 192);
                cpu.NmiLine = nmiEnabled;
                soundCpu.NmiLine = true;
                vblank = true;
            }

            RunTo(mainStart + mainTarget, soundStart + i * SoundFrame / samples.Length);
            samples[i - 1] = sound.Sample();
        }

        frame++;
        UpdateScores();
        Render();
        if (watchdogEnabled && ++watchdogFrames >= 8)
        {
            cpu.Reset();
            soundCpu.Reset();
            cpu.NmiLine = soundCpu.NmiLine = false;
            watchdogEnabled = nmiEnabled = false;
            watchdogFrames = 0;
            scoresReady = false;
            scores.Reset();
        }
    }

    private void RunTo(long mainTarget, long soundTarget)
    {
        while (mainClock < mainTarget) mainClock += cpu.Step();
        while (soundClock < soundTarget) soundClock += soundCpu.Step();
    }

    private void UpdateScores()
    {
        if (!scoresReady && ram[0xe2] == 0 && ram[0xe5] == 0 && ram[0x100] == 0 && ram[0x195] == 0xff &&
            video[0x5f] == 0x30 && video[0x7f] == 0x30 && video[0x9f] == 0x30 && video[0xbf] == 0x30 &&
            video[0xde] == 0x53 && video[0xe0] == 0x24 && video[0xfe] == 0x2d && video[0x100] == 0x24 &&
            video[0x11f] == 0 && video[0x13f] == 0)
        {
            scoresReady = true;
            if (scores.Initialize()) RestoreHighScoreDisplay();
        }

        if (scoresReady && frame - scoreWrite >= 60) scores.Capture();
    }

    private void RestoreHighScoreDisplay()
    {
        bool leadingZero = true;
        for (int digit = 7; digit >= 0; digit--)
        {
            int value = (ram[0xe2 + digit / 2] >> ((digit & 1) * 4)) & 15;
            leadingZero &= value == 0;
            video[0x5f + digit * 0x20] = (byte)(leadingZero && digit != 0 ? 0 : 0x30 + value);
        }
    }

    private void Render()
    {
        for (int y = FirstVisible; y < Vblank; y++)
        {
            int sy = flip ? 255 - y : y;
            for (int x = 0; x < Width; x++)
            {
                int sx = flip ? 255 - x : x;
                int colour = 0;
                if ((background & 16) != 0)
                {
                    int tile = ((background & 15) << 9) | ((sy >> 4) << 4) | (sx >> 4);
                    int attr = backgroundMap[tile + 0x100];
                    int row = (sy & 15) ^ ((attr & 0x80) != 0 ? 15 : 0);
                    int pen = backgroundTiles[(backgroundMap[tile] * 16 + row) * 16 + (sx & 15)];
                    colour = (attr & 15) * 8 + pen;
                }

                int cell = (sy >> 3) * 32 + (sx >> 3);
                int fgAttr = video[cell + 0x400];
                int code = video[cell] | ((fgAttr & 16) << 4);
                int fgPen = foregroundTiles[(code * 8 + (sy & 7)) * 8 + (sx & 7)];
                if (fgPen != 0) colour = (fgAttr & 15) * 8 + fgPen;
                Pixels[(y - FirstVisible) * Width + x] = palette[colour];
            }
        }

        int firstLarge = Math.Min(spriteSize[0], spriteSize[1]);
        int lastLarge = Math.Max(spriteSize[0], spriteSize[1]);
        for (int index = 31; index >= 8; index--)
        {
            bool large = (index >> 1) > firstLarge && (index >> 1) <= lastLarge;
            if (large && (index & 1) != 0) continue;
            int offset = index * 4, size = large ? 32 : 16;
            int attr = sprites[offset + 1], code = sprites[offset];
            byte[] graphics = large ? largeSpriteTiles : spriteTiles;
            int origin = (large ? code & 63 : code) * size * size;
            int vpos = large ? Vblank - 16 : Vblank;
            int sx = sprites[offset + 3], sy = vpos + 1 - sprites[offset + 2];
            bool flipX = (attr & 0x40) != 0, flipY = (attr & 0x80) != 0;
            if (flip)
            {
                sx = vpos - sx;
                sy = vpos - sy;
                flipX = !flipX;
                flipY = !flipY;
            }

            for (int y = 0; y < size; y++)
            {
                int py = sy + y - FirstVisible;
                if ((uint)py >= Height) continue;
                int row = origin + (flipY ? size - 1 - y : y) * size;
                for (int x = 0; x < size; x++)
                {
                    int px = sx + x;
                    if ((uint)px >= Width) continue;
                    int pen = graphics[row + (flipX ? size - 1 - x : x)];
                    if (pen != 0) Pixels[py * Width + px] = palette[(attr & 15) * 8 + pen];
                }
            }
        }
    }

    private static byte[] Decode(byte[] rom, int size)
    {
        int planeSize = rom.Length / 3, bytesPerTile = size * size / 8;
        var pixels = new byte[planeSize * 8];
        for (int tile = 0; tile < planeSize / bytesPerTile; tile++)
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int offset = tile * bytesPerTile + (y & 7) + ((y & 8) << 1) + ((y & 16) << 2) + (x & 8) + ((x & 16) << 1);
            int bit = 7 - (x & 7);
            pixels[(tile * size + y) * size + x] = (byte)((((rom[offset] >> bit) & 1) << 2) |
                (((rom[offset + planeSize] >> bit) & 1) << 1) | ((rom[offset + 2 * planeSize] >> bit) & 1));
        }
        return pixels;
    }

    private sealed class SoundBus(byte[] rom) : IZ80Bus
    {
        private readonly Ay8910[] chips = [new(1_500_000), new(1_500_000), new(1_500_000)];
        private readonly byte[] ram = new byte[0x800];

        public byte Latch { get; set; }

        public byte ReadMemory(ushort address)
        {
            address &= 0x7fff;
            if (address < 0x4000) return address < rom.Length ? rom[address] : (byte)0xff;
            if (address < 0x6000) return ram[address & 0x7ff];
            byte command = Latch;
            Latch = 0;
            return command;
        }

        public void WriteMemory(ushort address, byte value)
        {
            if ((address & 0x6000) == 0x4000) ram[address & 0x7ff] = value;
        }

        private static int ChipIndex(ushort port) => (port & 0x90) switch
        {
            0x00 => 0, 0x10 => 1, 0x80 => 2, _ => -1
        };

        public byte ReadPort(ushort port)
        {
            int chip = ChipIndex(port);
            return chip >= 0 && (port & 1) == 1 && chips[chip].Selected < 14
                ? chips[chip].Read(0xff, 0xff) : (byte)0xff;
        }

        public void WritePort(ushort port, byte value)
        {
            int chip = ChipIndex(port);
            if (chip < 0) return;
            if ((port & 1) == 0) chips[chip].Select(value);
            else chips[chip].Write(value);
        }

        public short Sample() => (short)((chips[0].Sample() + chips[1].Sample() + chips[2].Sample()) / 3);
    }
}
