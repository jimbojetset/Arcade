using Arcade.CPU;

namespace Arcade.GunSmoke;

internal sealed partial class GunSmokeBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FirstVisible = 16;
    private const int LineClocks = 192, FrameClocks = LineClocks * 262, VblankStart = LineClocks * 240;
    private const int ClocksPerTwoSamples = 125;
    private readonly byte[] program, map, characters, tiles, sprites;
    private readonly byte[] ram = new byte[0x3000], bufferedSprites = new byte[0x1000];
    private readonly uint[] characterColours = new uint[128], tileColours = new uint[256], spriteColours = new uint[256];
    private readonly short[] samples = new short[(2 * FrameClocks + ClocksPerTwoSamples - 1) / ClocksPerTwoSamples];
    private readonly HighScoreRam scores;
    private readonly Z80 cpu;
    private readonly SoundBoard sound;
    private uint dips = Game.DefaultDips;
    private long frameStart, frame, audioSamples, scoreWrite;
    private int bank, spriteBank, sampleCount;
    private bool charactersOn, backgroundOn, spritesOn, flipped, vblank, scoresReady;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;

    private GunSmokeBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        map = roms["bgtiles"];
        characters = DecodeCharacters(roms["chars"]);
        tiles = DecodeFourPlanes(roms["tiles"], 32);
        sprites = DecodeFourPlanes(roms["sprites"], 16);

        byte[] prom = roms["proms"];
        Span<uint> palette = stackalloc uint[256];
        for (int i = 0; i < palette.Length; i++)
        {
            int r = (prom[i] & 15) * 17, g = (prom[i + 0x100] & 15) * 17, b = (prom[i + 0x200] & 15) * 17;
            palette[i] = 0xff000000 | (uint)(r << 16 | g << 8 | b);
        }

        for (int i = 0; i < characterColours.Length; i++)
        {
            int index = prom[0x300 + i] & 15;
            characterColours[i] = index == 15 ? 0 : palette[0x40 | index];
        }
        for (int i = 0; i < tileColours.Length; i++)
        {
            tileColours[i] = palette[(prom[0x400 + i] & 15) | ((prom[0x500 + i] & 3) << 4)];
            spriteColours[i] = palette[0x80 | (prom[0x600 + i] & 15) | ((prom[0x700 + i] & 7) << 4)];
        }

        scores = new HighScoreRam(ram.AsMemory(0x1680, 0x50), ram.AsMemory(0x1600, 8));
        cpu = new Z80(this);
        sound = new SoundBoard(roms["audiocpu"]);
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x8000) return program[address];
        if (address < 0xc000) return program[0x8000 + bank * 0x4000 + (address & 0x3fff)];
        if (address is >= 0xd000 and <= 0xd802 or >= 0xe000) return ram[address - 0xd000];

        return address switch
        {
            0xc000 => (byte)(0xff ^ (Pressed(Controls.Start1, 1) | Pressed(Controls.Start2, 2) |
                Pressed(Controls.Coin, 0x40))),
            0xc001 => PlayerInput(),
            0xc002 => (dips & 8) != 0 ? PlayerInput() : (byte)0xff,
            0xc003 => (byte)dips,
            0xc004 => (byte)(dips >> 8),
            0xc4ca or 0xc4cb => 0,
            _ => 0xff
        };
    }

    private byte PlayerInput() => (byte)(0xff ^ (Pressed(Controls.Right, 1) | Pressed(Controls.Left, 2) |
        Pressed(Controls.Down, 4) | Pressed(Controls.Up, 8) | Pressed(Controls.Fire, 0x10) |
        Pressed(Controls.Fire2, 0x20) | Pressed(Controls.Fire3, 0x40)));

    private int Pressed(Controls button, int bit) => (controls & button) == 0 ? 0 : bit;

    public void WriteMemory(ushort address, byte value)
    {
        if (address is >= 0xd000 and <= 0xd802 or >= 0xe000)
        {
            int offset = address - 0xd000;
            if ((offset is >= 0x1600 and < 0x1608 or >= 0x1680 and < 0x16d0) && ram[offset] != value)
                scoreWrite = frame;
            ram[offset] = value;
            return;
        }

        switch (address)
        {
            case 0xc800:
                sound.RunTo(cpu.TStates);
                sound.Latch = value;
                break;
            case 0xc804:
                bank = (value >> 2) & 3;
                flipped = (value & 0x40) != 0;
                charactersOn = (value & 0x80) != 0;
                break;
            case 0xc806:
                ram.AsSpan(0x2000, bufferedSprites.Length).CopyTo(bufferedSprites);
                break;
            case 0xd806:
                spriteBank = value & 7;
                backgroundOn = (value & 0x10) != 0;
                spritesOn = (value & 0x20) != 0;
                break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        cpu.IntLine = false;
        return 0xff;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        vblank = false;
        sampleCount = 0;
        long end = frameStart + FrameClocks;
        while (true)
        {
            long sampleClock = ((audioSamples + 1) * ClocksPerTwoSamples + 1) / 2;
            long target = Math.Min(sampleClock, end);
            if (!vblank && target >= frameStart + VblankStart)
            {
                RunTo(frameStart + VblankStart);
                vblank = true;
                cpu.IntLine = true;
            }
            RunTo(target);
            if (target != sampleClock) break;
            samples[sampleCount++] = sound.Sample(target);
            audioSamples++;
        }

        frameStart = end;
        frame++;
        if (!scoresReady && ram[0x1680] == 0 && ram[0x16cf] == 0x14 &&
            ram[0x1600] == 0 && ram[0x1607] == 0)
        {
            scoresReady = true;
            scores.Initialize();
        }

        if (scoresReady && frame - scoreWrite >= 60) scores.Capture();
        Render();
    }

    private void RunTo(long target)
    {
        while (cpu.TStates < target) cpu.Step();
        sound.RunTo(target);
    }

    private void Render()
    {
        if (backgroundOn) DrawBackground();
        else Array.Fill(Pixels, 0xff000000);
        if (spritesOn) DrawSprites();
        if (charactersOn) DrawCharacters();
    }

    private void DrawBackground()
    {
        int scrollX = ram[0x800] | ram[0x801] << 8, scrollY = ram[0x802];
        for (int y = 0; y < Height; y++)
        {
            int sy = ((y + FirstVisible) ^ (flipped ? 255 : 0)) + scrollY;
            int tileRow = (sy >> 5) & 7;
            for (int x = 0; x < Width; x++)
            {
                int sx = ((x ^ (flipped ? 255 : 0)) + scrollX) & 0xffff;
                int position = ((sx >> 5) * 8 + tileRow) * 2;
                int attr = map[position + 1], code = map[position] | ((attr & 1) << 8);
                int px = (sx & 31) ^ ((attr & 0x40) != 0 ? 31 : 0);
                int py = (sy & 31) ^ ((attr & 0x80) != 0 ? 31 : 0);
                int pen = tiles[(code * 32 + py) * 32 + px];
                Pixels[y * Width + x] = tileColours[((attr >> 2) & 15) * 16 + pen];
            }
        }
    }

    private void DrawSprites()
    {
        for (int offset = bufferedSprites.Length - 32; offset >= 0; offset -= 32)
        {
            int attr = bufferedSprites[offset + 1], page = attr >> 6;
            if (page == 3) page += spriteBank;
            int code = bufferedSprites[offset] | ((page & 7) << 8);
            int x = bufferedSprites[offset + 3] - ((attr & 0x20) << 3);
            int y = bufferedSprites[offset + 2];
            bool flipY = (attr & 0x10) != 0;
            if (flipped)
            {
                x = 240 - x;
                y = 240 - y;
                flipY = !flipY;
            }

            for (int dy = 0; dy < 16; dy++)
            {
                int screenY = y + dy - FirstVisible;
                if ((uint)screenY >= Height) continue;
                int row = (code * 16 + (flipY ? 15 - dy : dy)) * 16;
                for (int dx = 0; dx < 16; dx++)
                {
                    int screenX = x + dx;
                    if ((uint)screenX >= Width) continue;
                    int pen = sprites[row + (flipped ? 15 - dx : dx)];
                    if (pen != 0) Pixels[screenY * Width + screenX] = spriteColours[(attr & 15) * 16 + pen];
                }
            }
        }
    }

    private void DrawCharacters()
    {
        for (int y = 0; y < Height; y++)
        {
            int sy = (y + FirstVisible) ^ (flipped ? 255 : 0);
            for (int x = 0; x < Width; x++)
            {
                int sx = x ^ (flipped ? 255 : 0);
                int cell = (sy >> 3) * 32 + (sx >> 3), attr = ram[cell + 0x400];
                int code = ram[cell] | ((attr & 0xe0) << 2);
                int pen = characters[(code * 8 + (sy & 7)) * 8 + (sx & 7)];
                uint colour = characterColours[(attr & 31) * 4 + pen];
                if (colour != 0) Pixels[y * Width + x] = colour;
            }
        }
    }

    private static byte[] DecodeCharacters(byte[] rom)
    {
        var pixels = new byte[1024 * 64];
        for (int code = 0; code < 1024; code++)
        for (int y = 0; y < 8; y++)
        for (int x = 0; x < 8; x++)
        {
            int value = rom[code * 16 + (7 - y) * 2 + 1 - (x >> 2)];
            pixels[code * 64 + y * 8 + x] = (byte)TwoPlanes(value, x & 3);
        }
        return pixels;
    }

    private static byte[] DecodeFourPlanes(byte[] rom, int size)
    {
        int half = rom.Length / 2, bytesPerTile = size * size / 4;
        int count = half / bytesPerTile;
        var pixels = new byte[count * size * size];
        for (int code = 0; code < count; code++)
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int offset = code * bytesPerTile + (x >> 3) * size * 2 + y * 2 + ((x & 4) >> 2);
            int bit = 3 - (x & 3);
            pixels[(code * size + y) * size + x] = (byte)(TwoPlanes(rom[offset + half], bit) * 4 +
                TwoPlanes(rom[offset], bit));
        }
        return pixels;
    }

    private static int TwoPlanes(int data, int bit) => ((data >> bit) & 1) * 2 + ((data >> (bit + 4)) & 1);

    private sealed class SoundBoard : IZ80Bus
    {
        private const int IrqClocks = FrameClocks / 4;
        private readonly byte[] rom, ram = new byte[0x800];
        private readonly Ym2203[] chips = [new(), new()];
        private readonly Queue<(long Clock, int Port, byte Value)> writes = new();
        private readonly Z80 cpu;
        private long irqClock = IrqClocks, audioClock;

        public byte Latch { get; set; }

        public SoundBoard(byte[] rom)
        {
            this.rom = rom;
            cpu = new Z80(this);
        }

        public byte ReadMemory(ushort address) => address switch
        {
            < 0x8000 => rom[address],
            >= 0xc000 and < 0xc800 => ram[address & 0x7ff],
            0xc800 => Latch,
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            if (address is >= 0xc000 and < 0xc800) ram[address & 0x7ff] = value;
            if (address is >= 0xe000 and < 0xe004) writes.Enqueue((cpu.TStates, address & 3, value));
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            cpu.IntLine = false;
            return 0xff;
        }

        public void RunTo(long target)
        {
            while (irqClock <= target)
            {
                while (cpu.TStates < irqClock) cpu.Step();
                cpu.IntLine = true;
                irqClock += IrqClocks;
            }
            while (cpu.TStates < target) cpu.Step();
        }

        public short Sample(long target)
        {
            long area = 0;
            while (writes.TryPeek(out var write) && write.Clock <= target)
            {
                area += chips[0].IntegrateTo(write.Clock) + chips[1].IntegrateTo(write.Clock);
                var chip = chips[write.Port >> 1];
                if ((write.Port & 1) == 0) chip.Select(write.Value);
                else chip.Write(write.Value);
                writes.Dequeue();
            }

            area += chips[0].IntegrateTo(target) + chips[1].IntegrateTo(target);
            long duration = target - audioClock;
            audioClock = target;
            return (short)Math.Clamp(area / (duration * 50), short.MinValue, short.MaxValue);
        }
    }
}
