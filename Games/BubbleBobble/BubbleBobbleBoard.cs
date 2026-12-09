using Arcade.CPU;

namespace Arcade.BubbleBobble;

internal sealed partial class BubbleBobbleBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FrameClocks = 384 * 264;
    private readonly byte[] program, graphics, prom;
    private readonly byte[] video = new byte[0x2000], shared = new byte[0x1800];
    private readonly byte[] paletteRam = new byte[0x200], mcuRam = new byte[0x400];
    private readonly uint[] palette = new uint[256];
    private readonly short[] samples = new short[FrameClocks / 125];
    private readonly Z80 main, sub;
    private readonly Mc6801U4 mcu;
    private readonly SoundBoard sound;
    private readonly HighScoreRam scores;
    private byte boardControl, port1, port2, port3In, port3Out, port4;
    private uint dips = Game.DefaultDips;
    private long clocks, mcuClocks, subOrigin;
    private int watchdog;
    private Controls controls;
    private bool savedInitials;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;

    private BubbleBobbleBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        graphics = new byte[0x80000];
        roms["gfx1"].CopyTo(graphics, 0);
        prom = roms["proms"];
        Array.Fill(palette, 0xff000000);
        main = new Z80(this);
        sub = new Z80(new SubBus(this, roms["subcpu"]));
        mcu = new Mc6801U4(roms["mcu"], ReadMcuPort, WriteMcuPort);
        sound = new SoundBoard(roms["audiocpu"]);
        scores = new HighScoreRam(shared.AsMemory(0x654, 0x23), shared.AsMemory(0x67b, 3), shared.AsMemory(0x64c, 3));
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0x8000) return program[address];
        if (address < 0xc000)
        {
            int bank = (boardControl ^ 4) & 7;
            return bank < 4 ? program[0x10000 + bank * 0x4000 + (address & 0x3fff)] : (byte)0;
        }
        if (address < 0xe000) return video[address & 0x1fff];
        if (address < 0xf800) return shared[address - 0xe000];
        if (address < 0xfa00) return paletteRam[address & 0x1ff];
        if (address >= 0xfc00) return mcuRam[address & 0x3ff];
        if ((address & 0xff83) == 0xfa00) return sound.MainRead();
        if ((address & 0xff83) == 0xfa01) return sound.Semaphores;
        return 255;
    }

    public void WriteMemory(ushort address, byte data)
    {
        if (address < 0xc000) return;
        if (address < 0xe000) { video[address & 0x1fff] = data; return; }
        if (address < 0xf800) { shared[address - 0xe000] = data; return; }
        if (address < 0xfa00)
        {
            int index = address & 0x1ff, even = index & ~1;
            paletteRam[index] = data;
            int red = paletteRam[even] >> 4, green = paletteRam[even] & 15, blue = paletteRam[even + 1] >> 4;
            palette[index >> 1] = 0xff000000u | (uint)(red * 17 << 16 | green * 17 << 8 | blue * 17);
            return;
        }
        if (address >= 0xfc00) { mcuRam[address & 0x3ff] = data; return; }
        if ((address & 0xff83) == 0xfa00) { sound.MainWrite(data); return; }
        if ((address & 0xff83) == 0xfa03) { sound.Reset(data != 0); return; }
        if (address < 0xfb00 && address >= 0xfa80) { watchdog = 0; return; }
        if (address < 0xfb40 && address >= 0xfb00)
        {
            sub.NmiLine = true;
            sub.NmiLine = false;
            return;
        }
        if (address is >= 0xfb40 and < 0xfb80)
            BankSwitch(data);
    }

    private void BankSwitch(byte data)
    {
        if (((boardControl ^ data) & 0x10) != 0)
        {
            sub.IntLine = sub.NmiLine = false;
            sub.Reset();
            subOrigin = main.TStates;
        }
        mcu.Reset((data & 0x20) == 0);
        boardControl = data;
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        main.IntLine = false;
        return mcuRam[0];
    }

    private int On(Controls key, int bit) => (controls & key) != 0 ? bit : 0;

    private int ReadMcuPort(int port) => port switch
    {
        0 => 3 | ((port1 & 0x10) != 0 ? On(Controls.Coin, 4) : 0),
        2 => port3In,
        _ => 255
    };

    private byte ReadMcuInputs(int address) => (address & 3) switch
    {
        0 => (byte)dips,
        1 => (byte)(dips >> 8),
        2 => (byte)(255 ^ On(Controls.Left, 1) ^ On(Controls.Right, 2) ^ On(Controls.Fire2, 0x10)
            ^ On(Controls.Fire, 0x20) ^ On(Controls.Start1, 0x40)),
        _ => (byte)(255 ^ On(Controls.Player2Left, 1) ^ On(Controls.Player2Right, 2)
            ^ On(Controls.Player2Fire2, 0x10) ^ On(Controls.Player2Fire, 0x20) ^ On(Controls.Start2, 0x40))
    };

    private void WriteMcuPort(int port, int data)
    {
        switch (port)
        {
            case 0:
                if ((port1 & ~data & 0x40) != 0) main.IntLine = true;
                port1 = (byte)data;
                break;
            case 1:
                if ((data & ~port2 & 0x10) != 0)
                {
                    int address = port4 | (data & 15) << 8;
                    if ((port1 & 128) != 0)
                    {
                        if ((address & 0x800) == 0) port3In = ReadMcuInputs(address);
                        else if ((address & 0xc00) == 0xc00) port3In = mcuRam[address & 0x3ff];
                        mcu.LatchPort3();
                    }
                    else if ((address & 0xc00) == 0xc00)
                    {
                        mcuRam[address & 0x3ff] = port3Out;
                    }
                }
                port2 = (byte)data;
                break;
            case 2: port3Out = (byte)data; break;
            case 3: port4 = (byte)data; break;
        }
    }

    public void RunFrame(Controls input)
    {
        controls = input;
        if (++watchdog >= 128)
        {
            BankSwitch(0);
            main.IntLine = false;
            main.Reset();
            sound.Reset(true);
            sound.Reset(false);
            sound.ResetClock();
            scores.Reset();
            savedInitials = false;
            port1 = port2 = port3In = port3Out = port4 = 0;
            clocks = mcuClocks = subOrigin = 0;
            watchdog = 0;
        }

        for (int i = 0; i < samples.Length; i++)
        {
            int limit = (i + 1) * FrameClocks / samples.Length;
            if (limit >= 384 * 240 && !mcu.Irq)
            {
                mcu.Irq = true;
                if ((boardControl & 0x10) != 0) sub.IntLine = true;
            }
            if (limit < 384 * 240 && limit >= 384 * 16) mcu.Irq = false;

            long deadline = clocks + limit;
            while (main.TStates < deadline)
            {
                main.Step();
                if (main.PC == 0x347b)
                    scores.Initialize();
                else if (main.PC == 0x37d7)
                    savedInitials = true;
                else if (main.PC == 0x3639 && savedInitials)
                {
                    scores.Capture();
                    savedInitials = false;
                }

                if ((boardControl & 0x10) != 0)
                    while (sub.TStates + subOrigin < main.TStates)
                        sub.Step();
                while (mcuClocks < main.TStates)
                    mcuClocks += mcu.Step() * 6;
            }
            samples[i] = sound.RunTo(deadline / 2);
        }
        clocks += FrameClocks;
        Render();
    }

    private void Render()
    {
        Array.Fill(Pixels, palette[255]);
        if ((boardControl & 0x40) == 0) return;
        bool flip = (boardControl & 128) != 0;
        int left = 0;
        for (int i = 0x1d00; i < 0x2000; i += 4)
        {
            int y = -video[i], objectNumber = video[i + 1], x = video[i + 2], attributes = video[i + 3];
            if ((y | objectNumber | x | attributes) == 0) continue;
            int timing = 0x80 + ((objectNumber & 0xe0) >> 1);
            int data = (objectNumber & 31) * 128 | ((objectNumber & 0xa0) == 0xa0 ? 0x1000 : 0);

            for (int row = 0; row < 32; row++)
            {
                int line = prom[timing + row / 2];
                if ((line & 8) != 0) continue;
                if ((line & 4) == 0) left = x - ((attributes & 0x40) != 0 ? 256 : 0);
                for (int col = 0; col < 2; col++)
                {
                    int offset = data + col * 64 + (row & 7) * 2 + (line & 3) * 16;
                    int flags = video[offset + 1];
                    int tile = video[offset] | (flags & 3) << 8 | (attributes & 15) << 10;
                    int colour = (flags & 0x3c) << 2;
                    int sx = left + col * 8, sy = (y + row * 8) & 255;
                    if (flip) { sx = 248 - sx; sy = 248 - sy; }
                    int flipX = ((flags & 64) != 0) ^ flip ? 7 : 0;
                    int flipY = ((flags & 128) != 0) ^ flip ? 7 : 0;
                    for (int dy = 0; dy < 8; dy++)
                    {
                        if (sy + dy is < 16 or >= 240) continue;
                        int start = tile * 16 + (dy ^ flipY) * 2;
                        for (int dx = 0; dx < 8; dx++)
                        {
                            if ((uint)(sx + dx) >= Width) continue;
                            int px = dx ^ flipX, bit = px & 3;
                            int address = start + (px >> 2);
                            int lower = ~graphics[address] >> bit, upper = ~graphics[address + 0x40000] >> bit;
                            int pen = (lower >> 1 & 8) | (lower << 2 & 4) | (upper >> 3 & 2) | (upper & 1);
                            if (pen != 15)
                                Pixels[(sy + dy - 16) * Width + sx + dx] = palette[colour + pen];
                        }
                    }
                }
            }
            left += 16;
        }
    }

    private sealed class SubBus(BubbleBobbleBoard board, byte[] program) : IZ80Bus
    {
        public byte ReadMemory(ushort address) => address switch
        {
            < 0x8000 => program[address],
            >= 0xe000 and < 0xf800 => board.shared[address - 0xe000],
            _ => 255
        };

        public void WriteMemory(ushort address, byte data)
        {
            if (address is >= 0xe000 and < 0xf800)
                board.shared[address - 0xe000] = data;
        }

        public byte AcknowledgeInterrupt(ushort pc)
        {
            board.sub.IntLine = false;
            return 255;
        }
    }
}
