namespace Arcade.Berzerk;

internal sealed class BerzerkSound(byte[] speech)
{
    private readonly int[] controls = new int[3], periods = new int[3], levels = new int[3];
    private readonly double[] phases = new double[3];
    private static readonly int[] DeltaSteps = [3, 3, 1, 1, 1, 1, 0, 0, 0, 0, 1, 1, 1, 1, 3, 3];
    private int timerHigh, wordAddress, speechFlags, speechLength, speechGroup, syllableBit, speechValue = 7, lastDelta;
    private int divider = 16, volume, noise = 1;
    private double speechClock, dc;
    private bool speaking;

    public byte Read(int register) => register == 4 ? (byte)(speaking ? 0 : 0x40) : (byte)0;

    public void Write(int register, int data)
    {
        switch (register)
        {
            case 0: controls[(controls[1] & 1) != 0 ? 0 : 2] = data; break;
            case 1: controls[1] = data; break;
            case 2:
                timerHigh = data;
                break;
            case 3 or 5 or 7:
                periods[(register - 3) / 2] = timerHigh << 8 | data;
                break;
            case 4 when data < 64:
                int index = data * 2;
                wordAddress = speech[index] << 4 | speech[index + 1] >> 4;
                LoadSyllable();
                speaking = true;
                speechValue = 7;
                break;
            case 4 when data < 128:
                divider = 16 - (data & 7);
                volume = data >> 3 & 7;
                break;
            case 6:
                int channel = (data >> 6) - 1;
                if (channel >= 0) levels[channel] = data & 7;
                break;
        }
    }

    private void LoadSyllable()
    {
        speechGroup = speech[wordAddress++ & 4095] << 1;
        speechFlags = speech[wordAddress++ & 4095];
        speechLength = (speechFlags & 31) << 2;
        syllableBit = 0;
    }

    private void SpeechTick()
    {
        int quarter = speechLength & 3;
        bool voiced = (speechFlags & 64) != 0;
        bool reverse = voiced && (quarter & 1) != 0;
        int bit = reverse ? syllableBit ^ 31 : syllableBit;
        int delta = speech[(speechGroup << 3 | bit >> 2) & 4095] >> (6 - (bit & 3) * 2) & 3;
        if (syllableBit == 0 && quarter == 0) lastDelta = speechValue = 7;
        int previous = lastDelta & 3;
        if (syllableBit == 0 && quarter == 0) previous = 2;
        int step = reverse ? DeltaSteps[previous * 4 + delta] : DeltaSteps[delta * 4 + previous];
        bool add = reverse ? previous < 2 : delta >= 2;
        lastDelta = delta;
        if ((speechFlags & 32) != 0 || (voiced && quarter >= 2)) speechValue = 7;
        else if (!reverse || syllableBit != 0) speechValue = Math.Clamp(speechValue + (add ? step : -step), 0, 15);
        if (++syllableBit < 32) return;
        syllableBit = 0;
        bool repeat = (speechLength & 15) == 15;
        if (!voiced || repeat) speechGroup++;
        if (++speechLength == 128)
        {
            if ((speechFlags & 128) != 0)
            {
                speaking = false;
                speechValue = 7;
            }
            else LoadSyllable();
        }
        else if (voiced && repeat) speechLength = speechLength & 0x70 | ((speechFlags & 3) << 2);
    }

    public short Sample()
    {
        if (speaking)
        {
            speechClock += 2500000.0 / (divider * 16 * 48000);
            if (speechClock >= 1) { speechClock--; SpeechTick(); }
        }
        double value = (speechValue - 7) * volume * 150;
        for (int i = 0; i < 3; i++)
        {
            if ((controls[i] & 0x80) == 0 || periods[i] == 0 || (controls[0] & 1) != 0) continue;
            double period = (controls[i] & 4) != 0 ? ((periods[i] >> 8) + 1) * ((periods[i] & 255) + 1) : periods[i] + 1;
            int clocks = (controls[i] & 2) == 0 ? 625000 : 894886;
            double next = phases[i] + clocks / (96000 * period);
            if (next >= 1) noise = (noise >> 1) | ((noise ^ (noise >> 2)) & 1) << 16;
            phases[i] = next % 1;
            bool high = (controls[i] & 2) != 0 ? phases[i] < 0.5 : (noise & 1) != 0;
            value += (high ? 1 : -1) * levels[i] * 240;
        }
        dc += (value - dc) * 0.002;
        return (short)Math.Clamp(value - dc, short.MinValue, short.MaxValue);
    }
}
