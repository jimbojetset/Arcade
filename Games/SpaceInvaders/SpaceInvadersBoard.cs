using Arcade.CPU;

namespace Arcade.SpaceInvaders;

internal sealed partial class SpaceInvadersBoard : IGameBoard, IZ80Bus, IHighScoreBoard
{
    private const int Width = 256, Height = 224;
    private const int CpuClock = 1_996_800, LineClocks = 128, FrameClocks = 262 * LineClocks;
    private const int HighScoreOffset = 0xf4, HighScoreLength = 2;
    private const ushort DrawInitialStatus = 0x18dc, HighScoreUpdated = 0x1695;

    private readonly byte[] program;
    private readonly byte[] ram = new byte[0x2000];
    private readonly InvadersSound sound = new();
    private readonly short[] samples = new short[FrameClocks * InvadersSound.PcmRate / CpuClock + 1];
    private readonly Z80 z80;
    private int shiftData, shiftCount;
    private byte port1, port2, interruptVector;
    private long frameStart, frameEnd;
    private int audioLength, sampleRemainder;
    private byte[]? highScores;
    private bool highScoresReady;

    private uint dipSettings = Game.DefaultDips;

    public void SetDips(uint settings) => dipSettings = settings;

    public uint[] Pixels { get; } = new uint[Width * Height];
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, audioLength);
    public int HighScoreLayoutVersion => 1;

    private SpaceInvadersBoard(byte[] program)
    {
        this.program = program;
        z80 = new Z80(this);
    }

    public bool TryRestoreHighScores(ReadOnlySpan<byte> scores)
    {
        if (highScoresReady || scores.Length != HighScoreLength || !IsBcd(scores[0]) || !IsBcd(scores[1]))
            return false;

        highScores = scores.ToArray();
        return true;
    }

    public ReadOnlySpan<byte> ReadHighScores() => highScoresReady ? highScores : [];

    private static bool IsBcd(byte value) => (value & 15) <= 9 && (value >> 4) <= 9;

    public byte ReadMemory(ushort address)
    {
        int a = address & 0x7fff;
        if (a < 0x2000) return program[a];
        if ((a & 0x2000) != 0) return ram[a & 0x1fff];
        return 0xff;
    }

    public void WriteMemory(ushort address, byte value)
    {
        if ((address & 0x2000) != 0)
            ram[address & 0x1fff] = value;
    }

    public byte ReadPort(ushort address) => (address & 7) switch
    {
        0 or 4 => 0x0e,
        1 or 5 => port1,
        2 => (byte)(port2 | dipSettings),
        3 or 7 => (byte)(shiftData >> (8 - shiftCount)),
        _ => 0xff
    };

    public void WritePort(ushort address, byte value)
    {
        switch (address & 7)
        {
            case 2:
                shiftCount = value & 7;
                break;
            case 3 or 5:
                RenderSound(z80.TStates);
                sound.WritePort((byte)(address & 7), value);
                break;
            case 4:
                shiftData = (shiftData >> 8) | (value << 8);
                break;
        }
    }

    public byte AcknowledgeInterrupt(ushort pc)
    {
        z80.IntLine = false;
        return interruptVector;
    }

    public void RunFrame(Controls controls)
    {
        ReadControls(controls);
        frameStart = frameEnd;
        frameEnd += FrameClocks;
        audioLength = 0;
        RunUntil(frameStart + 96 * LineClocks);
        Interrupt(0xcf);
        RunUntil(frameStart + 224 * LineClocks);
        Interrupt(0xd7);
        RunUntil(frameEnd);
        RenderSound(frameEnd);
        sampleRemainder = (sampleRemainder + FrameClocks * InvadersSound.PcmRate) % CpuClock;
        DrawScreen();
    }

    private void ReadControls(Controls controls)
    {
        int player = 0;
        if ((controls & Controls.Fire) != 0) player |= 0x10;
        if ((controls & Controls.Left) != 0) player |= 0x20;
        if ((controls & Controls.Right) != 0) player |= 0x40;

        port1 = (byte)(0x08 | player);
        if ((controls & Controls.Coin) == 0) port1 |= 0x01;
        if ((controls & Controls.Start2) != 0) port1 |= 0x02;
        if ((controls & Controls.Start1) != 0) port1 |= 0x04;
        if ((controls & Controls.InvadersEgg1) != 0) port1 |= 0x72;
        if ((controls & Controls.InvadersEgg2) != 0) port1 |= 0x34;
        port2 = (byte)(player | ((controls & Controls.InvadersTilt) != 0 ? 0x04 : 0));
    }

    private void RunUntil(long cycle)
    {
        while (z80.TStates < cycle)
        {
            z80.Step();
            if (z80.PC == DrawInitialStatus)
            {
                var score = ram.AsSpan(HighScoreOffset, HighScoreLength);
                if (highScores is null)
                    highScores = score.ToArray();
                else
                    highScores.AsSpan().CopyTo(score);
                highScoresReady = true;
            }
            else if (z80.PC == HighScoreUpdated && highScoresReady)
            {
                ram.AsSpan(HighScoreOffset, HighScoreLength).CopyTo(highScores);
            }
        }
    }

    private void Interrupt(byte vector)
    {
        interruptVector = vector;
        z80.IntLine = z80.IFF1;
    }

    private void RenderSound(long cycle)
    {
        long clocks = Math.Clamp(cycle - frameStart, 0, FrameClocks);
        int end = (int)((clocks * InvadersSound.PcmRate + sampleRemainder) / CpuClock);
        sound.Render(samples.AsSpan(audioLength, end - audioLength));
        audioLength = end;
    }

    private void DrawScreen()
    {
        Array.Clear(Pixels, 0, Pixels.Length);
        for (int offset = 0; offset < 0x1c00; offset++)
        {
            int dots = ram[0x400 + offset];
            if (dots == 0) continue;
            int x = offset / 32, y = Width - (offset & 31) * 8;
            uint colour = Overlay(x, y);
            for (int bit = 0; dots != 0; bit++, dots >>= 1)
                if ((dots & 1) != 0)
                    Pixels[offset * 8 + bit] = colour;
        }
    }

    private static uint Overlay(int x, int y)
    {
        if (y is > 195 and < 239 || y is > 240 and < 256 && x is > 0 and < 127) return 0xc00fdf0f;
        if (y is > 240 and < 256) return 0xf0efefff;
        if (y is > 32 and < 64) return 0xc0ff0040;
        return 0xc0efefff;
    }
}
