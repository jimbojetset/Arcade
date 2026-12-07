using Arcade.CPU;

namespace Arcade.VsSuperMario;

internal sealed partial class VsSuperMarioBoard : IGameBoard, IRp2a03Bus
{
    private const int MasterClock = 21_477_272, SampleRate = 48_000;
    private const int FrameClocks = 4 * Ppu.Dots * Ppu.Lines;
    private const double FrameRate = (double)MasterClock / FrameClocks;

    private readonly byte[] program;
    private readonly byte[] ram = new byte[0x800], scoreRam = new byte[0x800];
    private readonly Rp2a03 cpu;
    private readonly Rp2a03Apu apu;
    private readonly Ppu ppu;
    private readonly HighScoreRam scores;
    private readonly Queue<short> audio = new(800);
    private readonly short[] samples = new short[(int)(SampleRate / FrameRate) + 1];
    private long samplesPlayed;
    private int samplePhase, sampleCount, coinFrames, dmaPage = -1;
    private double previousMix, filteredMix;
    private byte port1, port2, shift1, shift2, coinCounter, openBus;
    private bool coinHeld, strobe, scoresReady;
    private uint dips = Game.DefaultDips;

    private VsSuperMarioBoard(IReadOnlyDictionary<string, byte[]> roms)
    {
        program = roms["prg"];
        cpu = new Rp2a03(this);
        apu = new Rp2a03Apu(Read, cpu.Stall);
        ppu = new Ppu(roms["chr"], roms["palette"], cpu.RequestNmi);
        scores = new HighScoreRam(scoreRam.AsMemory(0x675, 0x8b), ram.AsMemory(0x7d7, 6));
        cpu.Reset();
    }

    public uint[] Pixels => ppu.Pixels;
    public ReadOnlySpan<short> Audio => samples.AsSpan(0, sampleCount);
    public IHighScoreBoard HighScores => scores;
    public void SetDips(uint settings) => dips = settings & 0xff;

    public void RunFrame(Controls input)
    {
        port1 = (byte)(Buttons(input) | Pin(input, Controls.Start1, 4));
        port2 = (byte)(Buttons(input) | Pin(input, Controls.Start2, 4) |
            Pin(input, Controls.Player2Fire, 1) | Pin(input, Controls.Player2Fire2, 2) |
            Pin(input, Controls.Player2Up, 16) | Pin(input, Controls.Player2Down, 32) |
            Pin(input, Controls.Player2Left, 64) | Pin(input, Controls.Player2Right, 128));

        bool coin = (input & Controls.Coin) != 0;
        if (coin && !coinHeld) coinFrames = 3;
        coinHeld = coin;

        long target = ppu.Frame + 1;
        while (ppu.Frame < target)
        {
            if (dmaPage >= 0)
                TransferSprites();
            else
                cpu.Step(apu.Interrupt);
        }
        if (coinFrames > 0) coinFrames--;

        long end = target * FrameClocks * SampleRate / MasterClock;
        sampleCount = (int)(end - samplesPlayed);
        for (int i = 0; i < sampleCount; i++)
            samples[i] = audio.Dequeue();
        samplesPlayed = end;

        if (!scoresReady && scoreRam[0x675] == 5 && scoreRam[0x6ff] == 0 &&
            ram[0x7d7] == 0 && ram[0x7dc] == 0)
        {
            scores.Initialize();
            scoresReady = true;
        }
        scores.Capture();
    }

    private static int Buttons(Controls input) => Pin(input, Controls.Fire, 1) | Pin(input, Controls.Fire2, 2) |
        Pin(input, Controls.Up, 16) | Pin(input, Controls.Down, 32) |
        Pin(input, Controls.Left, 64) | Pin(input, Controls.Right, 128);

    private static int Pin(Controls input, Controls control, int mask) => (input & control) != 0 ? mask : 0;

    public byte Read(ushort address)
    {
        openBus = address switch
        {
            < 0x2000 => ram[address & 0x7ff],
            < 0x4000 => ppu.Read(address & 7),
            0x4015 => (byte)(apu.ReadStatus() | (openBus & 0x20)),
            0x4016 => (byte)(ReadController(port1, ref shift1) | ((dips & 3) << 3) | (coinFrames > 0 ? 0x20u : 0)),
            0x4017 => (byte)(ReadController(port2, ref shift2) | (dips & 0xfc)),
            >= 0x4020 and < 0x6000 => coinCounter,
            >= 0x6000 and < 0x8000 => scoreRam[address & 0x7ff],
            >= 0x8000 => program[address & 0x7fff],
            _ => openBus
        };
        return openBus;
    }

    private uint ReadController(byte port, ref byte shift)
    {
        if (strobe) return (uint)(port & 1);
        uint bit = (uint)(shift & 1);
        shift >>= 1;
        return bit;
    }

    public void Write(ushort address, byte data)
    {
        openBus = data;
        switch (address)
        {
            case < 0x2000:
                ram[address & 0x7ff] = data;
                break;
            case < 0x4000:
                ppu.Write(address & 7, data);
                break;
            case <= 0x4013 or 0x4015 or 0x4017:
                apu.Write(address, data);
                break;
            case 0x4014:
                dmaPage = data;
                break;
            case 0x4016:
                bool nextStrobe = (data & 1) != 0;
                if (strobe && !nextStrobe)
                {
                    shift1 = port1;
                    shift2 = port2;
                }
                strobe = nextStrobe;
                ppu.SelectChrBank(data);
                break;
            case >= 0x4020 and < 0x6000:
                coinCounter = data;
                break;
            case >= 0x6000 and < 0x8000:
                scoreRam[address & 0x7ff] = data;
                break;
        }
    }

    private void TransferSprites()
    {
        int address = dmaPage << 8;
        dmaPage = -1;
        cpu.Idle(1 + (int)(cpu.Cycles & 1));
        for (int i = 0; i < 256; i++)
        {
            byte data = Read((ushort)(address + i));
            cpu.Idle(1);
            ppu.WriteOam(data);
            cpu.Idle(1);
        }
    }

    public void Clock()
    {
        apu.Tick();
        ppu.Tick();
        ppu.Tick();
        ppu.Tick();

        samplePhase += SampleRate * 12;
        if (samplePhase < MasterClock) return;

        samplePhase -= MasterClock;
        double mix = apu.Output;
        filteredMix = mix - previousMix + 0.988 * filteredMix;
        previousMix = mix;
        audio.Enqueue((short)Math.Clamp(filteredMix * 30_000, short.MinValue, short.MaxValue));
    }
}
