using System.Buffers.Binary;

namespace Arcade.Zaxxon;

internal sealed partial class ZaxxonBoard
{
    private sealed class Sound8255
    {
        public static readonly string[] Names = ["03", "02", "01", "00", "11", "10", "08", "23", "21", "20", "05", "04"];
        private static readonly int[] Ports = [0, 0, 0, 0, 1, 1, 1, 2, 2, 2, 0, 0];
        private static readonly int[] Masks = [16, 32, 64, 128, 16, 32, 128, 1, 4, 8, 4, 8];
        private const int LoopChannels = 0xc0d;
        private readonly short[][] wave = new short[Names.Length][];
        private readonly int[] position = new int[Names.Length];
        private readonly byte[] ports = [255, 255, 255];
        private readonly DiscreteSound discrete;
        private byte circuitPortA = 255;
        private int control = 0x9b;

        public Sound8255(IReadOnlyDictionary<string, byte[]> roms)
        {
            int missingSamples = 0;
            for (int i = 0; i < Names.Length; i++)
            {
                wave[i] = roms.TryGetValue("sound:" + Names[i], out byte[]? bytes) ? DecodeWave(bytes) : [];
                if (wave[i].Length == 0) missingSamples |= 1 << i;
                position[i] = -1;
            }
            discrete = new DiscreteSound(missingSamples);
        }

        public byte Read(int port) => port < 3 ? ports[port] : (byte)control;

        public void Write(int register, byte value)
        {
            if (register == 3)
            {
                if ((value & 0x80) != 0)
                {
                    control = value;
                    Array.Fill(position, -1);
                    Array.Fill(ports, (byte)0);
                    circuitPortA = 255;
                    return;
                }

                int bit = 1 << (value >> 1 & 7);
                value = (byte)((value & 1) != 0 ? ports[2] | bit : ports[2] & ~bit);
                register = 2;
            }

            int changed = ports[register] ^ value;
            ports[register] = value;
            if (register == 0) circuitPortA = value;
            for (int i = 0; i < wave.Length; i++)
            {
                if (Ports[i] != register || (changed & Masks[i]) == 0) continue;
                if ((value & Masks[i]) == 0)
                {
                    if (wave[i].Length == 0) discrete.Trigger(i);
                    else if (i is not (5 or 9) || position[i] < 0)
                        position[i] = 0;
                }
                else if ((LoopChannels & (1 << i)) != 0)
                {
                    position[i] = -1;
                }
            }
        }

        public short Sample()
        {
            int mix = discrete.Sample(circuitPortA);
            for (int i = 0; i < wave.Length; i++)
            {
                if (position[i] < 0) continue;
                int value = wave[i][position[i]++];
                mix += i < 10 ? value : value * (50 + (ports[0] & 3) * 16) / 100;
                if (position[i] == wave[i].Length)
                    position[i] = (LoopChannels & (1 << i)) != 0 ? 0 : -1;
            }
            return (short)Math.Clamp(mix / 4, short.MinValue, short.MaxValue);
        }

        private static short[] DecodeWave(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..12].SequenceEqual("WAVE"u8))
                return [];
            int rate = 0, channels = 0, bits = 0;
            ReadOnlySpan<byte> samples = [];
            for (int offset = 12; offset <= bytes.Length - 8;)
            {
                ReadOnlySpan<byte> kind = bytes.Slice(offset, 4);
                int length = BinaryPrimitives.ReadInt32LittleEndian(bytes[(offset + 4)..]);
                offset += 8;
                if (length < 0 || length > bytes.Length - offset) return [];
                var chunk = bytes.Slice(offset, length);
                if (kind.SequenceEqual("fmt "u8) && length >= 16 && BinaryPrimitives.ReadUInt16LittleEndian(chunk) == 1)
                {
                    channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                    rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
                    bits = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
                }
                if (kind.SequenceEqual("data"u8)) samples = chunk;
                offset += length + (length & 1);
            }
            if (rate is < 4000 or > 192000 || channels is < 1 or > 2 || bits is not (8 or 16)) return [];
            int stride = channels * bits / 8;
            int count = samples.Length / stride;
            if (count > rate * 60) return [];
            var resampled = new short[(int)((long)count * 48000 / rate)];
            for (int i = 0; i < resampled.Length; i++)
            {
                int offset = (int)((long)i * rate / 48000) * stride;
                int first = bits == 8 ? (samples[offset] - 128) << 8 : BinaryPrimitives.ReadInt16LittleEndian(samples[offset..]);
                if (channels == 2)
                {
                    int next = offset + bits / 8;
                    int second = bits == 8 ? (samples[next] - 128) << 8 : BinaryPrimitives.ReadInt16LittleEndian(samples[next..]);
                    first = (first + second) / 2;
                }
                resampled[i] = (short)first;
            }
            return resampled;
        }
    }

    internal static void ReadSoundSamples(string folder, Dictionary<string, byte[]> roms)
    {
        foreach (string name in Sound8255.Names)
        {
            string path = Path.Combine(folder, "samples", name + ".wav");
            if (File.Exists(path) && new FileInfo(path).Length <= 8 * 1024 * 1024)
                roms.Add("sound:" + name, File.ReadAllBytes(path));
        }
    }
}
