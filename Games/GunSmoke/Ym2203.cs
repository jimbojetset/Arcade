using System.Numerics;

namespace Arcade.GunSmoke;

internal sealed partial class GunSmokeBoard
{
    private sealed class Ym2203
    {
        private static readonly int[] OperatorOffset = [0, 8, 4, 12];
        private static readonly int[] Channel3Frequency = [1, 0, 2];
        private static readonly int[] SineLoss = new int[256], Exponential = new int[256];
        private static readonly uint[] EnvelopeSteps =
        [
            0, 0, 0x10101010, 0x10101010, 0x10101010, 0x10101010, 0x11101110, 0x11101110,
            0x10101010, 0x10111010, 0x11101110, 0x11111110, 0x10101010, 0x10111010, 0x11101110, 0x11111110,
            0x10101010, 0x10111010, 0x11101110, 0x11111110, 0x10101010, 0x10111010, 0x11101110, 0x11111110,
            0x10101010, 0x10111010, 0x11101110, 0x11111110, 0x10101010, 0x10111010, 0x11101110, 0x11111110,
            0x10101010, 0x10111010, 0x11101110, 0x11111110, 0x10101010, 0x10111010, 0x11101110, 0x11111110,
            0x10101010, 0x10111010, 0x11101110, 0x11111110, 0x10101010, 0x10111010, 0x11101110, 0x11111110,
            0x11111111, 0x21112111, 0x21212121, 0x22212221, 0x22222222, 0x42224222, 0x42424242, 0x44424442,
            0x44444444, 0x84448444, 0x84848484, 0x88848884, 0x88888888, 0x88888888, 0x88888888, 0x88888888
        ];
        private static readonly byte[] Detune =
        [
            0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2,
            1, 2, 2, 1, 2, 3, 1, 2, 3, 1, 2, 3,
            1, 2, 4, 1, 3, 4, 1, 3, 4, 1, 3, 5,
            2, 4, 5, 2, 4, 6, 2, 4, 6, 2, 5, 7,
            2, 5, 8, 3, 6, 8, 3, 6, 9, 3, 7, 10,
            4, 8, 11, 4, 8, 12, 4, 9, 13, 5, 10, 14,
            5, 11, 16, 6, 12, 17, 6, 13, 19, 7, 14, 20,
            8, 16, 22, 8, 16, 22, 8, 16, 22, 8, 16, 22
        ];

        private readonly byte[] registers = new byte[256];
        private readonly byte[] keys = new byte[3];
        private readonly Operator[] operators = new Operator[12];
        private readonly int[] lastFeedback = new int[3], prevFeedback = new int[3];
        private readonly Ym2149 ssg = new();
        private long clock, nextFm, nextSsg;
        private uint envelopeCounter;
        private int address, normalFrequencyLatch, channel3FrequencyLatch;
        private int prescale = 6, fmLevel, ssgLevel;
        private bool updateOperators;

        static Ym2203()
        {
            for (int i = 0; i < 256; i++)
            {
                SineLoss[i] = (int)Math.Round(-256 * Math.Log2(Math.Sin((i + 0.5) * Math.PI / 512)));
                Exponential[i] = (int)Math.Round(1024 * Math.Pow(2, (255 - i) / 256.0)) << 2;
            }
        }

        public Ym2203()
        {
            foreach (ref var op in operators.AsSpan())
                op.Envelope = 0x3ff;
        }

        private int FmPeriod => prescale * 24;
        private int SsgPeriod => prescale switch { 6 => 32, 3 => 16, _ => 8 };

        public void Select(byte value)
        {
            address = value;
            int newPrescale = value switch
            {
                0x2d => 6,
                0x2e when prescale == 6 => 3,
                0x2f => 2,
                _ => prescale
            };

            if (newPrescale == prescale) return;
            prescale = newPrescale;
            nextFm = (clock + FmPeriod - 1) / FmPeriod * FmPeriod;
            nextSsg = (clock + SsgPeriod - 1) / SsgPeriod * SsgPeriod;
        }

        public void Write(byte value)
        {
            if (address < 0x10)
            {
                ssg.Write(address, value);
                return;
            }

            if (address is >= 0xa0 and <= 0xaf)
            {
                if ((address & 3) == 3) return;
                if ((address & 4) != 0)
                {
                    if ((address & 8) == 0) normalFrequencyLatch = value & 63;
                    else channel3FrequencyLatch = value & 63;
                    return;
                }

                registers[address | 4] = (byte)((address & 8) == 0 ? normalFrequencyLatch : channel3FrequencyLatch);
            }

            if (address == 0x28 && (value & 3) != 3)
                keys[value & 3] = (byte)(value >> 4);

            registers[address] = value;
            updateOperators = true;
        }

        public long IntegrateTo(long target)
        {
            long area = 0;
            while (clock < target)
            {
                if (clock == nextFm)
                {
                    fmLevel = ClockFm();
                    nextFm += FmPeriod;
                }
                if (clock == nextSsg)
                {
                    ssgLevel = ssg.Clock();
                    nextSsg += SsgPeriod;
                }

                long end = Math.Min(target, Math.Min(nextFm, nextSsg));
                area += (end - clock) * (7 * fmLevel + 11 * ssgLevel);
                clock = end;
            }
            return area;
        }

        private int ClockFm()
        {
            if (updateOperators)
            {
                for (int channel = 0; channel < 3; channel++)
                for (int slot = 0; slot < 4; slot++)
                    LoadOperator(channel, slot);
                updateOperators = false;
            }

            envelopeCounter++;
            if ((envelopeCounter & 3) == 3) envelopeCounter++;
            foreach (ref var op in operators.AsSpan())
            {
                if ((op.EnvelopeShape & 8) != 0) op.ClockEnvelopeShape();
                else op.Inverted = false;
                if ((envelopeCounter & 3) == 0) op.ClockEnvelope(envelopeCounter >> 2);
                op.Phase += op.Step;
            }

            int mix = 0;
            for (int channel = 0; channel < 3; channel++)
                mix += MixChannel(channel);

            mix = Math.Clamp(mix, short.MinValue, short.MaxValue);
            uint magnitude = (uint)(mix ^ (mix >> 31));
            int discardedBits = Math.Max(0, BitOperations.Log2(magnitude) - 8);
            return (mix >> discardedBits) << discardedBits;
        }

        private void LoadOperator(int channel, int slot)
        {
            ref var op = ref operators[channel * 4 + slot];
            int index = channel + OperatorOffset[slot];
            int frequency = channel + 0xa0;
            if (channel == 2 && slot < 3 && (registers[0x27] & 0xc0) != 0)
                frequency = 0xa8 + Channel3Frequency[slot];

            int blockFrequency = registers[frequency] | (registers[frequency + 4] << 8);
            int keyCode = (((blockFrequency >> 10) & 15) << 1) | ((0xfe80 >> ((blockFrequency >> 7) & 15)) & 1);
            int detune = (registers[0x30 + index] >> 4) & 7;
            int offset = (detune & 3) == 0 ? 0 : Detune[keyCode * 3 + (detune & 3) - 1];
            if ((detune & 4) != 0) offset = -offset;

            int multiple = (registers[0x30 + index] & 15) * 2;
            int step = (((blockFrequency & 0x7ff) << (blockFrequency >> 11)) >> 1) + offset;
            op.Step = ((step & 0x1ffff) * Math.Max(multiple, 1)) >> 1;
            op.TotalLevel = (registers[0x40 + index] & 127) << 3;

            int attack = registers[0x50 + index], release = registers[0x80 + index];
            int keyScale = keyCode >> (3 - (attack >> 6));
            op.AttackRate = Rate((attack & 31) * 2, keyScale);
            op.DecayRate = Rate((registers[0x60 + index] & 31) * 2, keyScale);
            op.SustainRate = Rate((registers[0x70 + index] & 31) * 2, keyScale);
            op.ReleaseRate = Rate((release & 15) * 4 + 2, keyScale);
            int sustain = release >> 4;
            op.SustainLevel = (sustain == 15 ? 31 : sustain) << 5;
            op.EnvelopeShape = registers[0x90 + index] & 15;
            op.SetKey((keys[channel] & (1 << slot)) != 0);
        }

        private static int Rate(int rate, int keyScale) => rate == 0 ? 0 : Math.Min(rate + keyScale, 63);

        private int MixChannel(int channel)
        {
            int index = channel * 4;
            int connection = registers[0xb0 + channel], algorithm = connection & 7, feedback = (connection >> 3) & 7;
            int modulation = feedback == 0 ? 0 : (lastFeedback[channel] + prevFeedback[channel]) >> (10 - feedback);
            int a = operators[index].Output(modulation);
            prevFeedback[channel] = lastFeedback[channel];
            lastFeedback[channel] = a;

            int b = operators[index + 1].Output(algorithm is 1 or 2 or 7 ? 0 : a >> 1);
            int c = operators[index + 2].Output(algorithm switch
            {
                0 or 2 => b >> 1,
                1 => (a + b) >> 1,
                5 => a >> 1,
                _ => 0
            });
            int d = operators[index + 3].Output(algorithm switch
            {
                0 or 1 or 4 => c >> 1,
                2 => (a + c) >> 1,
                3 => (b + c) >> 1,
                5 => a >> 1,
                _ => 0
            });

            return algorithm switch
            {
                4 => b + d,
                5 or 6 => b + c + d,
                7 => a + b + c + d,
                _ => d
            };
        }

        private enum EnvelopeStage { Release, Attack, Decay, Sustain }

        private struct Operator
        {
            public int Phase, Step, Envelope, TotalLevel, EnvelopeShape;
            public int AttackRate, DecayRate, SustainRate, ReleaseRate, SustainLevel;
            public bool Inverted;
            private bool key;
            private EnvelopeStage stage;

            public void SetKey(bool down)
            {
                if (key == down) return;
                key = down;
                if (down)
                {
                    if (stage == EnvelopeStage.Attack) return;
                    Inverted = (EnvelopeShape & 12) == 12;
                    Phase = 0;
                    StartAttack();
                }
                else
                {
                    stage = EnvelopeStage.Release;
                    if (Inverted) Envelope = (0x200 - Envelope) & 0x3ff;
                    Inverted = false;
                }
            }

            private void StartAttack()
            {
                stage = EnvelopeStage.Attack;
                if (AttackRate >= 62) Envelope = 0;
            }

            public void ClockEnvelopeShape()
            {
                if ((Envelope & 0x200) == 0) return;
                bool alternate = (EnvelopeShape & 2) != 0;
                if ((EnvelopeShape & 1) != 0)
                {
                    Inverted = ((EnvelopeShape & 4) != 0) ^ alternate;
                    if (stage != EnvelopeStage.Attack) Envelope = Inverted ? 0x200 : 0x3ff;
                }
                else
                {
                    Inverted ^= alternate;
                    if (stage is EnvelopeStage.Decay or EnvelopeStage.Sustain) StartAttack();
                    if (!alternate) Phase = 0;
                }
                if (stage == EnvelopeStage.Release) Envelope = 0x3ff;
            }

            public void ClockEnvelope(uint counter)
            {
                if (stage == EnvelopeStage.Attack && Envelope == 0) stage = EnvelopeStage.Decay;
                if (stage == EnvelopeStage.Decay && Envelope >= SustainLevel) stage = EnvelopeStage.Sustain;
                int rate = stage switch
                {
                    EnvelopeStage.Attack => AttackRate,
                    EnvelopeStage.Decay => DecayRate,
                    EnvelopeStage.Sustain => SustainRate,
                    _ => ReleaseRate
                };
                int shift = rate >> 2;
                counter <<= shift;
                if ((counter & 0x7ff) != 0) return;
                int stepIndex = (int)(counter >> Math.Max(11, shift)) & 7;
                int step = (int)(EnvelopeSteps[rate] >> (stepIndex * 4)) & 15;

                if (stage == EnvelopeStage.Attack)
                {
                    if (rate < 62) Envelope += (~Envelope * step) >> 4;
                }
                else if ((EnvelopeShape & 8) == 0)
                    Envelope = Math.Min(0x3ff, Envelope + step);
                else if (Envelope < 0x200)
                    Envelope = Math.Min(0x3ff, Envelope + 4 * step);
            }

            public readonly int Output(int modulation)
            {
                if (Envelope > 0x380) return 0;
                int phase = (Phase >> 10) + modulation;
                int index = ((phase & 0x100) == 0 ? phase : ~phase) & 255;
                int envelope = Inverted ? (0x200 - Envelope) & 0x3ff : Envelope;
                int attenuation = SineLoss[index] + (Math.Min(envelope + TotalLevel, 0x3ff) << 2);
                int amplitude = Exponential[attenuation & 255] >> (attenuation >> 8);
                return (phase & 0x200) == 0 ? amplitude : -amplitude;
            }
        }
    }
}
