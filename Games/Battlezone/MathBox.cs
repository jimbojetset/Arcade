namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    private sealed class MathBox
    {
        private readonly short[] r = new short[16];
        public short Result { get; private set; }

        public void Reset()
        {
            Array.Clear(r);
            Result = 0;
        }

        public void Write(int command, byte data)
        {
            switch (command)
            {
                case <= 9: Result = WriteByte(command >> 1, (command & 1) != 0, data); break;
                case 0xa: Result = WriteByte(5, false, data); break;
                case 0xc: Result = r[6] = data; break;
                case 0xd: case 0xe: Result = WriteByte(10, command == 0xe, data); break;
                case 0xf: case 0x10: Result = WriteByte(11, command == 0x10, data); break;
                case 0x15: case 0x16: Result = WriteByte(7, command == 0x16, data); break;
                case 0x1a: case 0x1b: Result = WriteByte(8, command == 0x1b, data); break;
                case 0x17: Result = r[7]; break;
                case 0x18: Result = r[9]; break;
                case 0x19: Result = r[8]; break;
                case 0xb:
                case 0x11:
                    WriteByte(5, true, data);
                    r[15] = (short)(command == 0xb ? -1 : 0);
                    if (command == 0xb)
                    {
                        r[4] -= r[2];
                        r[5] -= r[3];
                    }
                    Result = r[7] = MultiplySum(r[0] * r[4], -r[1] * r[5], out r[14], out r[12]);
                    if (r[15] < 0) break;
                    r[7] += r[2];
                    goto case 0x12;
                case 0x12:
                    Result = r[8] = MultiplySum(r[1] * r[4], r[0] * r[5], out r[9], out r[12]);
                    r[9] = (short)((r[9] + r[12]) << 1);
                    if (r[15] < 0) break;
                    r[8] += r[3];
                    r[9] = (short)(r[9] & 0xff00);
                    goto case 0x13;
                case 0x13: Divide(r[8], r[9]); break;
                case 0x14: Divide(r[11], r[10]); break;
                case 0x1c:
                    WriteByte(5, true, data);
                    do
                    {
                        r[14] = (short)((r[4] + r[7]) >> 1);
                        r[15] = (short)((r[5] + r[8]) >> 1);
                        if (r[11] < r[14] && r[15] < r[14] && r[14] + r[15] >= 0)
                            (r[7], r[8]) = (r[14], r[15]);
                        else
                            (r[4], r[5]) = (r[14], r[15]);
                    } while (--r[6] >= 0);
                    Result = r[8];
                    break;
                case 0x1d:
                    WriteByte(3, true, data);
                    r[2] = (short)Math.Abs((int)(short)(r[2] - r[0]));
                    r[3] = (short)Math.Abs((int)(short)(r[3] - r[1]));
                    goto case 0x1e;
                case 0x1e:
                    r[12] = (short)(Math.Min(r[2], r[3]) >> 2);
                    r[13] = (short)(Math.Max(r[2], r[3]) + r[12]);
                    r[12] >>= 1;
                    Result = r[13] += r[12];
                    break;
            }
        }

        private short WriteByte(int register, bool high, byte data)
            => r[register] = high
                ? (short)((r[register] & 0xff) | data << 8)
                : (short)((r[register] & 0xff00) | data);

        private static short MultiplySum(int first, int second, out short low, out short rounding)
        {
            low = (short)((first & 0xffff) >> 1);
            rounding = (short)((second & 0xffff) >> 1);
            return (short)((first >> 16) + (second >> 16) + ((short)(low + rounding) < 0 ? 1 : 0));
        }

        private void Divide(short dividendHigh, short dividendLow)
        {
            r[14] = (short)(r[7] ^ dividendHigh);
            r[13] = dividendHigh;
            short quotient = dividendLow;
            if (dividendHigh < 0)
            {
                r[13] = (short)~dividendHigh;
                quotient = (short)~dividendLow;
                if (quotient < 0 && quotient + 1 < 0) r[13]++;
                quotient++;
            }

            r[12] = (short)Math.Abs((int)r[7]);
            r[15] = r[6];
            do
            {
                r[13] -= r[12];
                int carry = (quotient >> 15) & 1;
                quotient <<= 1;
                if (r[13] >= 0) quotient++;
                else r[13] += r[12];
                r[13] = (short)((r[13] << 1) + carry);
            } while (--r[15] >= 0);

            Result = r[14] < 0 ? (short)-quotient : quotient;
        }
    }
}
