namespace Arcade.Sound;

internal sealed class Ay8910(int clock)
{
    private const int SampleRate = 48_000, ToneDivider = 8;
    private static readonly int[] Volume = [0, 24, 34, 51, 73, 111, 158, 246, 348, 557, 789, 1245, 1768, 2777, 3920, 6144];
    private readonly byte[] registers = new byte[16];
    private readonly int[] toneCounter = new int[3];
    private readonly bool[] tone = new bool[3];
    private int selected, divider, noiseCounter, envelopeCounter;
    private int noise = 1, envelopeStep, envelopeShape, attack;
    private bool envelopeHolding = true;
    private OutputLowPass? lowPass;

    public int Selected => selected;
    public void Select(byte value) => selected = value & 15;

    public byte Read(byte portA, byte portB) => selected switch
    {
        14 when (registers[7] & 0x40) == 0 => portA,
        15 when (registers[7] & 0x80) == 0 => portB,
        _ => registers[selected]
    };

    public void Write(byte value)
    {
        int mask = selected switch
        {
            1 or 3 or 5 or 13 => 15,
            6 or 8 or 9 or 10 => 31,
            _ => 255
        };
        registers[selected] = (byte)(value & mask);
        if (selected != 13) return;

        envelopeShape = value & 15;
        attack = (envelopeShape & 4) != 0 ? 15 : 0;
        envelopeHolding = false;
        envelopeStep = 15;
        envelopeCounter = 0;
    }

    public int Sample()
    {
        AdvanceSample();
        return MixChannels();
    }

    public int SampleBandLimited()
    {
        const int TickLength = SampleRate * ToneDivider;
        var filter = lowPass ??= new OutputLowPass(clock / (double)ToneDivider);
        int remaining = clock;
        int untilTick = TickLength - divider;
        double sum = 0;
        while (remaining >= untilTick)
        {
            sum += filter.Level * untilTick;
            remaining -= untilTick;
            Tick();
            filter.Clock(MixChannels());
            untilTick = TickLength;
        }
        divider = TickLength - untilTick + remaining;
        return (int)Math.Round((sum + filter.Level * remaining) / clock);
    }

    public void SampleChannels(Span<int> channels)
    {
        AdvanceSample();
        for (int channel = 0; channel < 3; channel++)
            channels[channel] = Output(channel);
    }

    private void AdvanceSample()
    {
        divider += clock;
        while (divider >= SampleRate * ToneDivider)
        {
            divider -= SampleRate * ToneDivider;
            Tick();
        }
    }

    private int MixChannels() => Output(0) + Output(1) + Output(2);

    private int Output(int channel)
    {
        bool toneGate = tone[channel] || (registers[7] & (1 << channel)) != 0;
        bool noiseGate = (noise & 1) != 0 || (registers[7] & (8 << channel)) != 0;
        int level = registers[8 + channel];
        int amplitude = Volume[(level & 16) == 0 ? level : envelopeStep ^ attack];
        return toneGate && noiseGate ? amplitude : -amplitude;
    }

    private void Tick()
    {
        for (int channel = 0; channel < 3; channel++)
        {
            int period = registers[channel * 2] | (registers[channel * 2 + 1] << 8);
            if (++toneCounter[channel] < Math.Max(period, 1)) continue;
            toneCounter[channel] = 0;
            tone[channel] = !tone[channel];
        }
        if (++noiseCounter >= Math.Max((int)registers[6], 1) * 2)
        {
            noiseCounter = 0;
            noise = (noise >> 1) | (((noise ^ (noise >> 3)) & 1) << 16);
        }

        int envelopePeriod = registers[11] | (registers[12] << 8);
        if (envelopeHolding || ++envelopeCounter < Math.Max(envelopePeriod, 1) * 2) return;
        envelopeCounter = 0;
        if (--envelopeStep >= 0) return;

        if ((envelopeShape & 8) == 0)
        {
            envelopeHolding = true;
            envelopeStep = attack;
        }
        else if ((envelopeShape & 1) != 0)
        {
            if ((envelopeShape & 2) != 0) attack ^= 15;
            envelopeHolding = true;
            envelopeStep = 0;
        }
        else
        {
            if ((envelopeShape & 2) != 0) attack ^= 15;
            envelopeStep = 15;
        }
    }

    private sealed class OutputLowPass(double tickRate)
    {
        private const int TapCount = 47;
        private readonly double[] taps = MakeTaps(tickRate);
        private readonly int[] history = new int[TapCount];
        private int newest;
        public double Level { get; private set; }

        public void Clock(int level)
        {
            newest = newest == 0 ? TapCount - 1 : newest - 1;
            history[newest] = level;
            double sum = 0;
            for (int i = 0, at = newest; i < TapCount; i++, at++)
            {
                if (at == TapCount) at = 0;
                sum += taps[i] * history[at];
            }
            Level = sum;
        }

        private static double[] MakeTaps(double tickRate)
        {
            // Filter at the AY tick rate so ultrasonic tones cannot fold into the 48 kHz mix.
            double cutoff = Math.Min(0.4 * SampleRate / tickRate, 0.45);
            double[] taps = new double[TapCount];
            double sum = 0;
            for (int i = 0; i < taps.Length; i++)
            {
                int distance = i - TapCount / 2;
                double angle = Math.Tau * i / (TapCount - 1);
                double window = 0.42 - 0.5 * Math.Cos(angle) + 0.08 * Math.Cos(2 * angle);
                double sinc = distance == 0 ? 2 * cutoff : Math.Sin(Math.Tau * cutoff * distance) / (Math.PI * distance);
                taps[i] = sinc * window;
                sum += taps[i];
            }
            for (int i = 0; i < taps.Length; i++)
                taps[i] /= sum;
            return taps;
        }
    }
}
