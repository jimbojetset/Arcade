using Arcade.CPU;
using Arcade.Sound;

namespace Arcade.Arkanoid;

internal sealed partial class ArkanoidBoard : IGameBoard, IZ80Bus
{
    private const int Width = 256, Height = 224, FrameClocks = 384 * 264;
    private readonly byte[] program, graphics;
    private readonly byte[] work = new byte[0x800], display = new byte[0x1000];
    private readonly uint[] palette = new uint[512];
    private readonly short[] samples = new short[FrameClocks / 125];
    private readonly Ay8910 sound = new(1500000);
    private readonly Z80 z80;
    private readonly Mc68705 mcu;
    private readonly HighScoreRam scores;
    private long clock, mcuClock, lastScoreWrite;
    private uint dips = Game.DefaultDips;
    private int watchdog, dial;
    private float dialFraction;
    private byte videoControl;
    private byte mcuCommand = 255, mcuReply = 255, mcuPortC = 255;
    private bool mcuReplyPending;
    private bool scoresReady, enteringName, coin, coinPressed;
    private Controls controls;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples;
    public IHighScoreBoard HighScores => scores;

    private ArkanoidBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["maincpu"];
        graphics = roms["gfx1"];
        byte[] colours = roms["proms"];
        for (int i = 0; i < palette.Length; i++)
            palette[i] = 0xff000000u | (uint)((colours[i] & 15) * 17 << 16 |
                (colours[i + 0x200] & 15) * 17 << 8 | (colours[i + 0x400] & 15) * 17);
        z80 = new Z80(this);
        mcu = new Mc68705(roms["mcu:mcu"], ReadMcuPort, WriteMcuPort);
        scores = new HighScoreRam(display.AsMemory(0xf79, 0x23), work.AsMemory(0x4df, 3));
    }

    public void SetDips(uint settings) => dips = settings;

    public byte ReadMemory(ushort address)
    {
        if (address < 0xc000) return program[address];
        if (address < 0xd000) return work[address & 0x7ff];
        if (address >= 0xe000) return address < 0xf000 ? display[address & 0xfff] : (byte)255;
        return (address & 0xd01d) switch
        {
            0xd001 or 0xd005 => sound.Read(255, (byte)dips),
            0xd00c or 0xd00d => (byte)((15 ^ Input(Controls.Start1, 1) ^ Input(Controls.Start2, 2)) |
                (coin ? 0x10 : 0) | (mcu.IrqLine ? 0 : 0x40) | (mcuReplyPending ? 0 : 0x80)),
            0xd010 or 0xd011 or 0xd014 or 0xd015 => (byte)(255 ^ Input(Controls.Fire, 5)),
            0xd018 or 0xd019 or 0xd01c or 0xd01d => ReadMcuReply(),
            _ => 255
        };
    }

    public void WriteMemory(ushort address, byte data)
    {
        if (address is >= 0xc000 and < 0xd000)
        {
            work[address & 0x7ff] = data;
            if ((address & 0x7ff) is >= 0x4df and <= 0x4e1) lastScoreWrite = clock;
        }
        else if (address is >= 0xe000 and < 0xf000)
        {
            display[address & 0xfff] = data;
            if (address is >= 0xef79 and <= 0xef9b) lastScoreWrite = clock;
        }
        else if (address is >= 0xd000 and < 0xe000)
        {
            int port = address & 0xd019;
            switch (port)
            {
                case 0xd000: sound.Select(data); break;
                case 0xd001: sound.Write(data); break;
                case 0xd008 or 0xd009:
                    videoControl = data;
                    ResetMcu((data & 0x80) == 0);
                    break;
                case 0xd010 or 0xd011: watchdog = 0; break;
                case 0xd018 or 0xd019:
                    mcuCommand = data;
                    if (!mcu.ResetHeld) mcu.IrqLine = true;
                    break;
            }
        }
    }

    private byte ReadMcuReply()
    {
        mcuReplyPending = false;
        return mcuReply;
    }

    private byte ReadMcuPort(int port) => port switch
    {
        0 => (mcuPortC & 4) == 0 ? mcuCommand : (byte)255,
        1 => (byte)dial,
        _ => (byte)(0xfc | (mcu.IrqLine ? 1 : 0) | (mcuReplyPending ? 0 : 2))
    };

    private void WriteMcuPort(int port, byte pins)
    {
        if (port != 2) return;

        // PC2 acknowledges the host command on its rising edge. PC3 latches the reply on its falling edge.
        if ((pins & 4) != 0 && (mcuPortC & 4) == 0)
            mcu.IrqLine = false;
        if ((pins & 8) == 0)
        {
            if ((mcuPortC & 8) != 0) mcuReply = mcu.ReadPort(0);
            mcuReplyPending = true;
        }
        mcuPortC = pins;
    }

    private void ResetMcu(bool held)
    {
        if (held && !mcu.ResetHeld)
        {
            mcu.IrqLine = false;
            mcuReplyPending = false;
            mcuPortC = 255;
        }
        mcu.Reset(held);
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        z80.IntLine = false;
        return 255;
    }

    private int Input(Controls control, int value) => (controls & control) != 0 ? value : 0;

    public void RunFrame(Controls input) => RunFrame(input, default);

    public void RunFrame(Controls input, StickInput stick)
    {
        controls = input;
        bool coinInput = (input & Controls.Coin) != 0;
        coin = coinInput && !coinPressed && (videoControl & 8) != 0;
        coinPressed = coinInput;
        Controls turn = input & (Controls.Left | Controls.Right);
        int movement;
        if (turn == Controls.None)
        {
            dialFraction += stick.Horizontal * 4;
            movement = (int)dialFraction;
            dialFraction -= movement;
        }
        else
        {
            dialFraction = 0;
            movement = Input(Controls.Right, 4) - Input(Controls.Left, 4);
        }
        dial = (dial + movement) & 255;

        if (++watchdog >= 128)
        {
            z80.IntLine = false;
            z80.Reset();
            ResetMcu(true);
            scores.Reset();
            scoresReady = enteringName = false;
            watchdog = videoControl = 0;
            clock = mcuClock = lastScoreWrite = 0;
        }

        bool vblank = false;
        for (int i = 0; i < samples.Length; i++)
        {
            int step = (i + 1) * FrameClocks / samples.Length;
            if (!vblank && step >= 384 * 240)
            {
                vblank = true;
                z80.IntLine = true;
            }
            long deadline = clock + step;
            while (z80.TStates < deadline)
            {
                z80.Step();
                if (z80.PC == 0xa12b)
                    enteringName = true;
                else if (z80.PC == 0xa396 && enteringName)
                {
                    enteringName = false;
                    scores.Capture();
                }
                while (mcuClock < z80.TStates)
                    mcuClock += mcu.Step() * 8;
            }
            samples[i] = (short)sound.Sample();
        }
        clock += FrameClocks;
        if (!scoresReady && display[0xf79] == 0 && display[0xf9b] == 0x52 && work[0x4df] == 0 && work[0x4e1] == 0)
        {
            scores.Initialize();
            scoresReady = true;
        }
        if (scoresReady && !enteringName && clock - lastScoreWrite >= 60 * FrameClocks)
            scores.Capture();
        Render();
    }

    private int Pixel(int code, int x, int y)
    {
        int offset = code * 8 + y;
        int bit = 7 - x;
        return (graphics[offset + 0x10000] >> bit & 1) * 4 |
            (graphics[offset + 0x8000] >> bit & 1) * 2 | (graphics[offset] >> bit & 1);
    }

    private void Render()
    {
        bool flipX = (videoControl & 1) != 0, flipY = (videoControl & 2) != 0;
        int tileBank = (videoControl & 0x20) << 6, paletteBank = (videoControl & 0x40) << 2;
        for (int y = 16; y < 240; y++)
        for (int x = 0; x < Width; x++)
        {
            int sx = x ^ (flipX ? 255 : 0), sy = y ^ (flipY ? 255 : 0);
            int index = ((sy >> 3) * 32 + (sx >> 3)) * 2;
            int attr = display[index];
            int code = tileBank | (attr & 7) << 8 | display[index + 1];
            Pixels[(y - 16) * Width + x] = palette[paletteBank | (attr & 0xf8) | Pixel(code, sx & 7, sy & 7)];
        }

        for (int i = 0x800; i < 0x840; i += 4)
        {
            int left = display[i], top = 240 - display[i + 1], attr = display[i + 2];
            int code = tileBank | ((attr & 3) << 8 | display[i + 3]) * 2;
            if (flipX) left = 248 - left;
            if (flipY) top = 240 - top;
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 8; x++)
            {
                if (left + x >= Width || top + y is < 16 or >= 240) continue;
                int py = y ^ (flipY ? 15 : 0);
                int pen = Pixel(code + (py >> 3), x ^ (flipX ? 7 : 0), py & 7);
                if (pen != 0)
                    Pixels[(top + y - 16) * Width + left + x] = palette[paletteBank | (attr & 0xf8) | pen];
            }
        }
    }
}
