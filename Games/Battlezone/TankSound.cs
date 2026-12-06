namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    private sealed class TankSound
    {
        private readonly Pokey pokey = new();
        private ushort noise = 1;
        private int noiseDivider, shellDivider, explosionDivider;
        private double enginePhase, engineRate = 36, engine, shell, blast, pokeyOutput;

        public byte Latch { get; set; }

        public void Reset()
        {
            Latch = 0;
            noise = 1;
            noiseDivider = shellDivider = explosionDivider = 0;
            enginePhase = engine = shell = blast = pokeyOutput = 0;
            engineRate = 36;
            pokey.Reset();
        }

        public void Advance(int clocks) => pokey.Advance(clocks);
        public byte ReadPokey(int register) => pokey.Read(register);
        public void WritePokey(int register, byte value) => pokey.Write(register, value);

        public short Sample()
        {
            if ((++noiseDivider & 7) == 0)
            {
                int previous = noise;
                noise = (ushort)((noise >> 1) | (((noise ^ (noise >> 1)) & 1) << 14));
                if ((previous & 1) == 0 && (noise & 1) != 0) shellDivider ^= 1;
                if ((previous & 0x7800) != 0x7800 && (noise & 0x7800) == 0x7800) explosionDivider ^= 1;
            }

            double shellTarget = (Latch & 4) != 0 ? (shellDivider * 2 - 1) * ((Latch & 8) != 0 ? 0.8 : 1) : 0;
            double blastTarget = (Latch & 1) != 0 ? (explosionDivider * 2 - 1) * ((Latch & 2) != 0 ? 1 : 0.6) : 0;
            shell += (shellTarget - shell) * 0.10;
            blast += (blastTarget - blast) * 0.045;

            engineRate += (((Latch & 0x10) != 0 ? 66 : 36) - engineRate) * 0.0007;
            enginePhase = (enginePhase + engineRate / 48_000) % 1;
            double pulse = (enginePhase < 0.64 ? 1 : -1) * 0.7 + (enginePhase < 0.11 ? 1 : -1) * 0.3;
            engine += (((Latch & 0x80) != 0 ? pulse : 0) - engine) * 0.008;
            pokeyOutput += (pokey.Level() - pokeyOutput) * 0.18;
            if ((Latch & 0x20) == 0) return 0;

            double mix = 4500 * engine + 7000 * shell + 9200 * blast + 7500 * pokeyOutput;
            return (short)Math.Clamp(mix, short.MinValue, short.MaxValue);
        }
    }
}
