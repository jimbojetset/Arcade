using Arcade.Sound;

namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard
{
    private sealed class Sound(byte[] shared, byte[] pcmRom)
    {
        private const int FmClock = 3_579_545;
        private readonly Ym2151 fm = new();
        private readonly PcmVoice[] pcm = new PcmVoice[2];
        private readonly WaveVoice[] wave = new WaveVoice[8];
        private long clock, nextWave = 8, nextPcm = 256;
        private int waveLevel, pcmLevel;

        public void Advance(long time)
        {
            if (time <= clock) return;
            while (nextWave <= time)
            {
                waveLevel = ClockWaves();
                nextWave += 8;
            }
            while (nextPcm <= time)
            {
                pcmLevel = ClockPcm(0) + ClockPcm(1);
                nextPcm += 256;
            }
            fm.Advance(time * FmClock / Clock);
            clock = time;
        }

        public short Sample(long time)
        {
            Advance(time);
            return (short)Math.Clamp(fm.Level * 0.60 + waveLevel * 18 + pcmLevel, short.MinValue, short.MaxValue);
        }

        public byte ReadFm(int port, long time)
        {
            Advance(time);
            return port == 1 ? fm.Status : (byte)0xff;
        }

        public void WriteFm(int port, byte value, long time)
        {
            Advance(time);
            if (port == 0) fm.Address = value;
            else fm.Write(value);
        }

        public byte WavePosition(int index) => (byte)((wave[index].Position >> 18) & 31);

        private int ClockWaves()
        {
            int mix = 0;
            for (int channel = 0; channel < wave.Length; channel++)
            {
                int register = 0x100 + channel * 8;
                int volume = shared[register] & 15;
                if (volume == 0) continue;
                ref var voice = ref wave[channel];
                if ((shared[0x104 + ((channel + 7) & 7) * 8] & 0x80) != 0)
                {
                    mix += ClockNoise(ref voice, shared[register + 3]) * (volume >> 1);
                    continue;
                }

                int select = shared[register + 1];
                int frequency = ((select & 15) << 16) | (shared[register + 2] << 8) | shared[register + 3];
                if (frequency == 0) continue;
                int pos = (voice.Position >> 18) & 31;
                int sample = shared[(select & 0xf0) | (pos >> 1)];
                mix += (((sample >> ((1 - (pos & 1)) * 4)) & 15) - 8) * volume;
                voice.Position += frequency;
            }
            return mix;
        }

        private static int ClockNoise(ref WaveVoice voice, int rate)
        {
            if (voice.NoiseSeed == 0) voice.NoiseSeed = 1;
            if (voice.NoiseHold-- <= 0)
            {
                voice.NoiseHold = 4;
                voice.NoiseCounter += rate << 4;
                while (voice.NoiseCounter >= 4096)
                {
                    voice.NoiseCounter -= 4096;
                    if (((voice.NoiseSeed + 1) & 2) != 0) voice.NoiseHigh = !voice.NoiseHigh;
                    if ((voice.NoiseSeed & 1) != 0) voice.NoiseSeed ^= 0x28000;
                    voice.NoiseSeed >>= 1;
                }
            }
            return voice.NoiseHigh ? 7 : -7;
        }

        public void WritePcm(int register, byte value, long time)
        {
            ref var voice = ref pcm[register >> 1];
            if ((register & 1) != 0)
            {
                voice.Selected = value;
                return;
            }
            int sample = voice.Selected & 31;
            if (sample == 0) return;
            Advance(time);
            int bank = (voice.Selected >> 5) << 16;
            if (bank >= pcmRom.Length || bank == 0x10000) return;
            voice.Bank = bank;
            int offset = bank + (sample - 1) * 2;
            voice.Position = (pcmRom[offset] << 8) | pcmRom[offset + 1];
            voice.Volume = value >> 6;
            voice.Playing = true;
            voice.Silence = 0;
        }

        private int ClockPcm(int channel)
        {
            ref var voice = ref pcm[channel];
            if (!voice.Playing) return 0;
            if (voice.Silence > 0)
            {
                voice.Silence--;
                return 0;
            }

            int value = pcmRom[voice.Bank | (voice.Position++ & 0xffff)];
            if (value == 255)
            {
                voice.Playing = false;
                return 0;
            }
            if (value == 0)
            {
                voice.Silence = pcmRom[voice.Bank | (voice.Position++ & 0xffff)];
                return 0;
            }
            ReadOnlySpan<int> levels = [26, 84, 200, 258];
            return (value - 128) * levels[voice.Volume];
        }

        private struct PcmVoice
        {
            public int Selected, Bank, Position, Volume, Silence;
            public bool Playing;
        }

        private struct WaveVoice
        {
            public int Position, NoiseHold, NoiseCounter, NoiseSeed;
            public bool NoiseHigh;
        }
    }
}
