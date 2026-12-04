namespace Arcade.Defender;

internal sealed class Saa1099
{
    private readonly byte[] registers = new byte[32];
    private readonly double[] tones = new double[6], noiseClocks = new double[2];
    private readonly int[] noise = [0x3ffff, 0x3ffff];
    private readonly int[] envelopes = new int[2];
    private int selected;
    private double dc;

    public void Select(int value)
    {
        selected = value & 31;
        if (selected is not (24 or 25)) return;
        for (int i = 0; i < 2; i++)
            if ((registers[24 + i] & 32) != 0) AdvanceEnvelope(i);
    }

    public void Write(byte value)
    {
        registers[selected] = value;
        if (selected is 24 or 25) envelopes[selected - 24] = 0;
        if (selected == 28 && (value & 2) != 0) Array.Clear(tones);
    }

    private double Frequency(int channel)
    {
        int octave = (registers[16 + channel / 2] >> (4 * (channel & 1))) & 7;
        return 8000000.0 * (1 << octave) / (512 * (511 - registers[8 + channel]));
    }

    private void AdvanceEnvelope(int index)
    {
        int next = (envelopes[index] + 1) & 63;
        envelopes[index] = next | (envelopes[index] & 32);
    }

    private int Envelope(int index)
    {
        int config = registers[24 + index];
        if ((config & 128) == 0) return 16;
        int step = envelopes[index];
        int volume = ((config >> 1) & 7) switch
        {
            0 => 0, 1 => 15,
            2 => step < 16 ? 15 - step : 0, 3 => 15 - (step & 15),
            4 => step < 16 ? step : step < 32 ? 31 - step : 0,
            5 => (step & 31) < 16 ? step & 15 : 15 - (step & 15),
            6 => step < 16 ? step : 0, _ => step & 15
        };
        return (config & 16) != 0 ? volume & ~1 : volume;
    }

    public short Sample(bool beeper)
    {
        double mix = beeper ? 900 : 0;
        if ((registers[28] & 1) != 0)
        {
            for (int i = 0; i < 2; i++)
            {
                int mode = (registers[22] >> (i * 4)) & 3;
                double frequency = mode < 3 ? 8000000.0 / (256 << mode) : Frequency(i * 3) * 2;
                noiseClocks[i] += frequency / 48000;
                while (noiseClocks[i] >= 1)
                {
                    noiseClocks[i]--;
                    int previous = noise[i];
                    noise[i] = ((previous << 1) & 0x3ffff) | (((previous >> 17) ^ (previous >> 10)) & 1);
                }
            }
            for (int channel = 0; channel < 6; channel++)
            {
                double prior = tones[channel], after = prior + Frequency(channel) / 48000;
                tones[channel] = after % 1;
                int group = channel / 3;
                if ((channel % 3) == 1 && (registers[24 + group] & 32) == 0 &&
                    ((prior < 0.5) != (tones[channel] < 0.5))) AdvanceEnvelope(group);
                int mask = 1 << channel;
                bool tone = (registers[20] & mask) != 0, hiss = (registers[21] & mask) != 0;
                if (!tone && !hiss) continue;
                double output = !tone || tones[channel] < 0.5 ? 1 : 0;
                if (hiss)
                {
                    bool noiseHigh = (noise[group] & 1) != 0;
                    output = tone ? output * (noiseHigh ? 0.5 : 1) : noiseHigh ? 1 : 0;
                }
                int left = Envelope(group);
                int right = (registers[24 + group] & 0x81) == 0x81 ? 15 - left : left;
                mix += output * ((registers[channel] & 15) * left + (registers[channel] >> 4) * right) * 5;
            }
        }
        dc += (mix - dc) * 0.002;
        return (short)Math.Clamp(mix - dc, short.MinValue, short.MaxValue);
    }
}
