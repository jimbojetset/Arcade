namespace Arcade.PunchOut;

internal sealed partial class PunchOutBoard
{
    private sealed class Apu(Func<ushort, byte> readSample, Action<int> stallCpu)
    {
        private static readonly byte[] Lengths =
        [
            10,254,20,2,40,4,80,6,160,8,60,10,14,12,26,14,
            12,16,24,18,48,20,96,22,192,24,72,26,16,28,32,30
        ];
        private static readonly int[] NoisePeriods = [4,8,16,32,64,96,128,160,202,254,380,508,762,1016,2034,4068];
        private static readonly int[] DmcPeriods = [428,380,340,320,286,254,226,214,190,160,142,128,106,85,72,54];
        private static readonly byte[] Duty = [0x02, 0x06, 0x1e, 0xf9];

        private readonly Pulse left = new(true), right = new(false);
        private readonly Envelope noiseEnvelope = new();
        private int frameClock, frameReset;
        private bool oddClock, frameIrq, fiveStep, inhibitFrameIrq;
        private bool triangleEnabled, triangleReload, triangleHalt;
        private int triangleLength, trianglePeriod, triangleTimer, triangleLinear, triangleReloadValue, triangleStep;
        private bool noiseEnabled, noiseShort;
        private int noiseLength, noisePeriod, noiseTimer, noiseBits = 1;
        private bool dmcIrqEnabled, dmcLoop, dmcIrq, dmcSilent = true;
        private int dmcLevel, dmcRate, dmcTimer, dmcAddress, dmcLength, dmcPosition, dmcRemaining;
        private int sampleBuffer = -1, dmcShift, dmcBits = 8;

        public bool Interrupt => frameIrq || dmcIrq;

        public double Output
        {
            get
            {
                double pulses = left.Output + right.Output;
                int triangle = triangleStep < 16 ? 15 - triangleStep : triangleStep - 16;
                int noise = noiseLength != 0 && (noiseBits & 1) == 0 ? noiseEnvelope.Volume : 0;
                double mixedPulse = pulses == 0 ? 0 : 95.88 / (8128 / pulses + 100);
                double tnd = triangle / 8227.0 + noise / 12241.0 + dmcLevel / 22638.0;
                return mixedPulse + (tnd == 0 ? 0 : 159.79 / (1 / tnd + 100));
            }
        }

        public byte ReadStatus()
        {
            int result = (left.Length != 0 ? 1 : 0) | (right.Length != 0 ? 2 : 0) |
                (triangleLength != 0 ? 4 : 0) | (noiseLength != 0 ? 8 : 0) |
                (dmcRemaining != 0 ? 16 : 0) | (frameIrq ? 64 : 0) | (dmcIrq ? 128 : 0);
            frameIrq = false;
            return (byte)result;
        }

        public void Write(ushort address, byte data)
        {
            if (address < 0x4008)
            {
                Pulse pulse = address < 0x4004 ? left : right;
                pulse.Write(address & 3, data);
                return;
            }

            switch (address)
            {
                case 0x4008: triangleHalt = (data & 0x80) != 0; triangleReloadValue = data & 127; break;
                case 0x400a: trianglePeriod = (trianglePeriod & 0x700) | data; break;
                case 0x400b:
                    trianglePeriod = (trianglePeriod & 255) | ((data & 7) << 8);
                    if (triangleEnabled) triangleLength = Lengths[data >> 3];
                    triangleReload = true;
                    break;
                case 0x400c: noiseEnvelope.Control = data; break;
                case 0x400e: noisePeriod = data & 15; noiseShort = (data & 0x80) != 0; break;
                case 0x400f:
                    if (noiseEnabled) noiseLength = Lengths[data >> 3];
                    noiseEnvelope.Restart = true;
                    break;
                case 0x4010:
                    dmcRate = data & 15;
                    dmcLoop = (data & 0x40) != 0;
                    dmcIrqEnabled = (data & 0x80) != 0;
                    if (!dmcIrqEnabled) dmcIrq = false;
                    break;
                case 0x4011: dmcLevel = data & 127; break;
                case 0x4012: dmcAddress = data; break;
                case 0x4013: dmcLength = data; break;
                case 0x4015:
                    left.Enable((data & 1) != 0);
                    right.Enable((data & 2) != 0);
                    triangleEnabled = (data & 4) != 0;
                    noiseEnabled = (data & 8) != 0;
                    if (!triangleEnabled) triangleLength = 0;
                    if (!noiseEnabled) noiseLength = 0;
                    if ((data & 16) == 0) dmcRemaining = 0;
                    else if (dmcRemaining == 0) RestartDmc();
                    dmcIrq = false;
                    break;
                case 0x4017:
                    fiveStep = (data & 0x80) != 0;
                    inhibitFrameIrq = (data & 0x40) != 0;
                    if (inhibitFrameIrq) frameIrq = false;
                    frameReset = oddClock ? 3 : 4;
                    break;
            }
        }

        public void Tick()
        {
            if (frameReset != 0 && --frameReset == 0)
            {
                frameClock = 0;
                if (fiveStep)
                {
                    QuarterFrame();
                    HalfFrame();
                }
            }

            switch (++frameClock)
            {
                case 7457 or 22371:
                    QuarterFrame();
                    break;
                case 14913:
                    QuarterFrame();
                    HalfFrame();
                    break;
                case 29829 when !fiveStep:
                    QuarterFrame();
                    HalfFrame();
                    if (!inhibitFrameIrq) frameIrq = true;
                    break;
                case 29830 when !fiveStep:
                    frameClock = 0;
                    if (!inhibitFrameIrq) frameIrq = true;
                    break;
                case 37281:
                    QuarterFrame();
                    HalfFrame();
                    break;
                case 37282:
                    frameClock = 0;
                    break;
            }

            oddClock = !oddClock;
            if (oddClock)
            {
                left.Tick();
                right.Tick();
            }
            if (triangleTimer-- == 0)
            {
                triangleTimer = trianglePeriod;
                if (triangleLength != 0 && triangleLinear != 0 && trianglePeriod >= 2)
                    triangleStep = (triangleStep + 1) & 31;
            }
            if (noiseTimer-- == 0)
            {
                noiseTimer = NoisePeriods[noisePeriod] - 1;
                int feedback = (noiseBits ^ (noiseBits >> (noiseShort ? 6 : 1))) & 1;
                noiseBits = (noiseBits >> 1) | (feedback << 14);
            }
            TickDmc();
        }

        private void QuarterFrame()
        {
            left.Volume.Clock();
            right.Volume.Clock();
            noiseEnvelope.Clock();
            if (triangleReload) triangleLinear = triangleReloadValue;
            else if (triangleLinear != 0) triangleLinear--;
            if (!triangleHalt) triangleReload = false;
        }

        private void HalfFrame()
        {
            left.HalfFrame();
            right.HalfFrame();
            if (!triangleHalt && triangleLength != 0) triangleLength--;
            if (!noiseEnvelope.Loop && noiseLength != 0) noiseLength--;
        }

        private void RestartDmc()
        {
            dmcPosition = 0xc000 + dmcAddress * 64;
            dmcRemaining = dmcLength * 16 + 1;
        }

        private void TickDmc()
        {
            if (sampleBuffer < 0 && dmcRemaining != 0)
            {
                sampleBuffer = readSample((ushort)dmcPosition);
                stallCpu(4);
                dmcPosition = dmcPosition == 0xffff ? 0x8000 : dmcPosition + 1;
                if (--dmcRemaining == 0)
                {
                    if (dmcLoop) RestartDmc();
                    else if (dmcIrqEnabled) dmcIrq = true;
                }
            }

            if (dmcTimer-- != 0) return;
            dmcTimer = DmcPeriods[dmcRate] - 1;
            if (!dmcSilent)
            {
                int next = dmcLevel + ((dmcShift & 1) == 0 ? -2 : 2);
                if ((uint)next <= 127) dmcLevel = next;
            }
            dmcShift >>= 1;
            if (--dmcBits != 0) return;
            dmcBits = 8;
            dmcSilent = sampleBuffer < 0;
            if (!dmcSilent)
            {
                dmcShift = sampleBuffer;
                sampleBuffer = -1;
            }
        }

        private sealed class Envelope
        {
            public byte Control { get; set; }
            public bool Restart { get; set; }
            public bool Loop => (Control & 0x20) != 0;
            public int Volume => (Control & 0x10) != 0 ? Control & 15 : decay;

            private int divider, decay;

            public void Clock()
            {
                if (Restart)
                {
                    Restart = false;
                    decay = 15;
                    divider = Control & 15;
                }
                else if (divider == 0)
                {
                    divider = Control & 15;
                    if (decay > 0) decay--;
                    else if (Loop) decay = 15;
                }
                else
                    divider--;
            }
        }

        private sealed class Pulse(bool first)
        {
            public int Length { get; private set; }
            public Envelope Volume { get; } = new();
            private bool enabled, sweepReload;
            private byte sweep;
            private int period, timer, step, sweepTimer;

            private int SweepTarget => (sweep & 8) != 0
                ? period - (period >> (sweep & 7)) - (first ? 1 : 0)
                : period + (period >> (sweep & 7));
            private bool Muted => period < 8 || SweepTarget > 0x7ff;

            public int Output => Length != 0 && !Muted && (Duty[Volume.Control >> 6] & (1 << step)) != 0
                ? Volume.Volume : 0;

            public void Enable(bool active)
            {
                enabled = active;
                if (!enabled) Length = 0;
            }

            public void Write(int register, byte data)
            {
                switch (register)
                {
                    case 0: Volume.Control = data; break;
                    case 1: sweep = data; sweepReload = true; break;
                    case 2: period = (period & 0x700) | data; break;
                    case 3:
                        period = (period & 255) | ((data & 7) << 8);
                        if (enabled) Length = Lengths[data >> 3];
                        step = 0;
                        Volume.Restart = true;
                        break;
                }
            }

            public void Tick()
            {
                if (timer-- != 0) return;
                timer = period;
                step = (step + 1) & 7;
            }

            public void HalfFrame()
            {
                if (!Volume.Loop && Length != 0) Length--;
                if (sweepTimer == 0 && (sweep & 0x80) != 0 && (sweep & 7) != 0 && !Muted)
                    period = SweepTarget;
                if (sweepTimer == 0 || sweepReload)
                {
                    sweepTimer = (sweep >> 4) & 7;
                    sweepReload = false;
                }
                else
                    sweepTimer--;
            }
        }
    }
}
