using Arcade.CPU;

namespace Arcade.Commando;

internal sealed partial class CommandoBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FirstVisible = 16;
    private const int LineClocks = 192, Lines = 262, FrameClocks = LineClocks * Lines;
    private const int ClocksPerTwoSamples = 125;
    private readonly byte[] program, opcodes, irqProm, chars, tiles, sprites;
    private readonly byte[] ram = new byte[0x3000], spriteBuffer = new byte[0x180];
    private readonly uint[] palette = new uint[256];
    private readonly short[] samples = new short[(2 * FrameClocks + ClocksPerTwoSamples - 1) / ClocksPerTwoSamples];
    private readonly Z80 cpu;
    private readonly SoundBus sound;
    private readonly HighScoreRam scores;
    private long frame, scoreWrite, audioSamples;
    private int audioLength;
    private uint dips = Game.DefaultDips;
    private int scrollX, scrollY;
    private byte vector;
    private bool opcodeFetch, flip, scoresReady;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, audioLength);
    public IHighScoreBoard HighScores => scores;

    private CommandoBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        opcodes = (byte[])program.Clone();
        for (int i = 1; i < opcodes.Length; i++)
        {
            int raw = program[i];
            opcodes[i] = (byte)((raw & 0x11) | ((raw & 0xe0) >> 4) | ((raw & 0x0e) << 4));
        }

        irqProm = roms["irqprom"];
        chars = roms["chars"];
        tiles = roms["tiles"];
        sprites = roms["sprites"];
        var prom = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
        {
            int r = (prom[i] & 15) * 17, g = (prom[i + 0x100] & 15) * 17, b = (prom[i + 0x200] & 15) * 17;
            palette[i] = 0xff000000 | (uint)(r << 16 | g << 8 | b);
        }

        scores = new HighScoreRam(ram.AsMemory(0x1e00, 0x5b), ram.AsMemory(0x1e97, 3));
        cpu = new Z80(this);
        sound = new SoundBus(roms["audiocpu"]);
    }

    public void SetDips(uint settings) => dips = settings;

    public int WaitStates(Z80BusCycle cycle, ushort address, long tState)
    {
        opcodeFetch = cycle == Z80BusCycle.OpcodeFetch;
        return 0;
    }

    public byte ReadMemory(ushort address)
    {
        bool fetch = opcodeFetch;
        opcodeFetch = false;
        if (address < 0xc000) return fetch ? opcodes[address] : program[address];
        if (address >= 0xd000) return ram[address - 0xd000];

        return address switch
        {
            0xc000 => (byte)(0xff ^ (Input(Controls.Start1, 1) | Input(Controls.Start2, 2) | Input(Controls.Coin, 0x80))),
            0xc001 => Player(),
            0xc002 => (dips & 0xc000) != 0 ? Player() : (byte)0xff,
            0xc003 => (byte)dips,
            0xc004 => (byte)(dips >> 8),
            _ => 0xff
        };
    }

    private byte Player() => (byte)(0xff ^ (Input(Controls.Right, 1) | Input(Controls.Left, 2) |
        Input(Controls.Down, 4) | Input(Controls.Up, 8) | Input(Controls.Fire, 16) | Input(Controls.Fire2, 32)));

    private int Input(Controls button, int bit) => (controls & button) != 0 ? bit : 0;

    public void WriteMemory(ushort address, byte value)
    {
        if (address >= 0xd000)
        {
            int offset = address - 0xd000;
            if (ram[offset] != value && (offset is >= 0x1e00 and < 0x1e5b or >= 0x1e97 and < 0x1e9a))
                scoreWrite = frame;
            ram[offset] = value;
            return;
        }

        switch (address)
        {
            case 0xc800: sound.Latch = value; break;
            case 0xc804:
                sound.SetReset((value & 0x10) != 0, cpu.TStates);
                flip = (value & 0x80) != 0;
                break;
            case 0xc806: ram.AsSpan(0x2e00, spriteBuffer.Length).CopyTo(spriteBuffer); break;
            case 0xc808: scrollX = (scrollX & 0xff00) | value; break;
            case 0xc809: scrollX = (scrollX & 0xff) | (value << 8); break;
            case 0xc80a: scrollY = (scrollY & 0xff00) | value; break;
            case 0xc80b: scrollY = (scrollY & 0xff) | (value << 8); break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        cpu.IntLine = false;
        return vector;
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        long start = frame * FrameClocks, end = start + FrameClocks;
        int line = 0;
        audioLength = 0;
        while (true)
        {
            long nextSample = ((audioSamples + 1) * ClocksPerTwoSamples + 1) / 2;
            long target = Math.Min(end, nextSample);
            while (line < Lines && start + line * LineClocks <= target)
            {
                RunTo(start + line * LineClocks);
                int irq = irqProm[line++ & 255];
                if ((irq & 8) != 0)
                {
                    vector = (byte)(0xc7 | ((irq << 3) & 0x18));
                    cpu.IntLine = true;
                }

                if ((irq & 4) != 0) sound.Interrupt();
            }

            RunTo(target);
            if (target != nextSample) break;
            samples[audioLength++] = sound.Sample(target);
            audioSamples++;
        }

        frame++;
        if (!scoresReady && ram[0x1e00] == 0 && ram[0x1e5a] == 0x2e && ram[0x1e97] == 0 && ram[0x1e99] == 0)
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
        for (int y = 0; y < Height; y++)
        {
            int sy = (y + FirstVisible) ^ (flip ? 255 : 0);
            int by = (sy + scrollY) & 511;
            for (int x = 0; x < Width; x++)
            {
                int bx = ((x ^ (flip ? 255 : 0)) + scrollX) & 511;
                int tile = (bx >> 4) * 32 + (by >> 4);
                int attr = ram[tile + 0xc00];
                int code = ram[tile + 0x800] | ((attr & 0xc0) << 2);
                int tx = (bx & 15) ^ ((attr & 0x10) != 0 ? 15 : 0);
                int ty = (by & 15) ^ ((attr & 0x20) != 0 ? 15 : 0);
                int offset = code * 32 + ty + ((tx & 8) << 1);
                int bit = 7 - (tx & 7);
                int pen = (((tiles[offset] >> bit) & 1) << 2) |
                    (((tiles[offset + 0x8000] >> bit) & 1) << 1) | ((tiles[offset + 0x10000] >> bit) & 1);
                Pixels[y * Width + x] = palette[(attr & 15) * 8 + pen];
            }
        }

        DrawSprites();
        for (int y = 0; y < Height; y++)
        {
            int sy = (y + FirstVisible) ^ (flip ? 255 : 0);
            for (int x = 0; x < Width; x++)
            {
                int sx = x ^ (flip ? 255 : 0);
                int tile = (sy >> 3) * 32 + (sx >> 3);
                int attr = ram[tile + 0x400];
                int code = ram[tile] | ((attr & 0xc0) << 2);
                int tx = (sx & 7) ^ ((attr & 0x10) != 0 ? 7 : 0);
                int ty = (sy & 7) ^ ((attr & 0x20) != 0 ? 7 : 0);
                int data = chars[code * 16 + ty * 2 + (tx >> 2)];
                int pen = TwoPlanes(data, tx);
                if (pen != 3) Pixels[y * Width + x] = palette[192 + (attr & 15) * 4 + pen];
            }
        }
    }

    private void DrawSprites()
    {
        for (int entry = spriteBuffer.Length - 4; entry >= 0; entry -= 4)
        {
            int attr = spriteBuffer[entry + 1];
            if (attr >= 0xc0) continue;
            int code = spriteBuffer[entry] | ((attr & 0xc0) << 2);
            int sx = spriteBuffer[entry + 3] - ((attr & 1) << 8);
            int sy = spriteBuffer[entry + 2];
            bool flipX = (attr & 4) != 0, flipY = (attr & 8) != 0;
            if (flip)
            {
                sx = 240 - sx;
                sy = 240 - sy;
                flipX = !flipX;
                flipY = !flipY;
            }

            for (int y = 0; y < 16; y++)
            {
                int py = sy + y - FirstVisible;
                if ((uint)py >= Height) continue;
                int row = code * 64 + (flipY ? 15 - y : y) * 2;
                for (int x = 0; x < 16; x++)
                {
                    int px = sx + x;
                    if ((uint)px >= Width) continue;
                    int tx = flipX ? 15 - x : x;
                    int offset = row + ((tx & 8) << 2) + ((tx & 4) >> 2);
                    int pen = TwoPlanes(sprites[offset + 0xc000], tx) * 4 + TwoPlanes(sprites[offset], tx);
                    if (pen != 15) Pixels[py * Width + px] = palette[128 + (attr & 0x30) + pen];
                }
            }
        }
    }

    private static int TwoPlanes(int data, int x)
    {
        int bit = 3 - (x & 3);
        return (((data >> bit) & 1) << 1) | ((data >> (bit + 4)) & 1);
    }

    private sealed class SoundBus : IZ80Bus
    {
        private readonly byte[] rom, ram = new byte[0x800];
        private readonly Ym2203[] chips = [new(), new()];
        private readonly Z80 cpu;
        private readonly Queue<(long Clock, int Port, byte Value)> writes = new();
        private long origin, audioClock;
        private bool reset;

        public byte Latch { get; set; }

        public SoundBus(byte[] rom)
        {
            this.rom = rom;
            cpu = new Z80(this);
        }

        public byte ReadMemory(ushort address) => address switch
        {
            < 0x4000 => rom[address],
            < 0x4800 => ram[address & 0x7ff],
            0x6000 => Latch,
            _ => 0xff
        };

        public void WriteMemory(ushort address, byte value)
        {
            if (address is >= 0x4000 and < 0x4800) ram[address & 0x7ff] = value;
            if (address is < 0x8000 or > 0x8003) return;
            writes.Enqueue((origin + cpu.TStates, address & 3, value));
        }

        public void SetReset(bool held, long clock)
        {
            if (reset == held) return;
            RunTo(clock);
            reset = held;
            if (held) cpu.Reset();
            else origin = clock;
        }

        public void Interrupt() => cpu.IntLine = true;

        public byte AcknowledgeInterrupt(ushort pc)
        {
            cpu.IntLine = false;
            return 0xff;
        }

        public void RunTo(long target)
        {
            if (reset) return;
            while (origin + cpu.TStates < target) cpu.Step();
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
            return (short)Math.Clamp(area * 3 / (duration * 20), short.MinValue, short.MaxValue);
        }
    }
}
