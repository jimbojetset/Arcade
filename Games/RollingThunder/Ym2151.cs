using System.Numerics;

namespace Arcade.RollingThunder;

internal sealed partial class RollingThunderBoard
{
    private sealed class Ym2151
    {
        private static ReadOnlySpan<int> OperatorOffset => [0, 16, 8, 24];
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

        private static ReadOnlySpan<ushort> Pitch =>
        [
            1299, 1300, 1301, 1302, 1303, 1304, 1305, 1306, 1308, 1309, 1310, 1311, 1313, 1314, 1315, 1316,
            1318, 1319, 1320, 1321, 1322, 1323, 1324, 1325, 1327, 1328, 1329, 1330, 1332, 1333, 1334, 1335,
            1337, 1338, 1339, 1340, 1341, 1342, 1343, 1344, 1346, 1347, 1348, 1349, 1351, 1352, 1353, 1354,
            1356, 1357, 1358, 1359, 1361, 1362, 1363, 1364, 1366, 1367, 1368, 1369, 1371, 1372, 1373, 1374,
            1376, 1377, 1378, 1379, 1381, 1382, 1383, 1384, 1386, 1387, 1388, 1389, 1391, 1392, 1393, 1394,
            1396, 1397, 1398, 1399, 1401, 1402, 1403, 1404, 1406, 1407, 1408, 1409, 1411, 1412, 1413, 1414,
            1416, 1417, 1418, 1419, 1421, 1422, 1423, 1424, 1426, 1427, 1429, 1430, 1431, 1432, 1434, 1435,
            1437, 1438, 1439, 1440, 1442, 1443, 1444, 1445, 1447, 1448, 1449, 1450, 1452, 1453, 1454, 1455,
            1458, 1459, 1460, 1461, 1463, 1464, 1465, 1466, 1468, 1469, 1471, 1472, 1473, 1474, 1476, 1477,
            1479, 1480, 1481, 1482, 1484, 1485, 1486, 1487, 1489, 1490, 1492, 1493, 1494, 1495, 1497, 1498,
            1501, 1502, 1503, 1504, 1506, 1507, 1509, 1510, 1512, 1513, 1514, 1515, 1517, 1518, 1520, 1521,
            1523, 1524, 1525, 1526, 1528, 1529, 1531, 1532, 1534, 1535, 1536, 1537, 1539, 1540, 1542, 1543,
            1545, 1546, 1547, 1548, 1550, 1551, 1553, 1554, 1556, 1557, 1558, 1559, 1561, 1562, 1564, 1565,
            1567, 1568, 1569, 1570, 1572, 1573, 1575, 1576, 1578, 1579, 1580, 1581, 1583, 1584, 1586, 1587,
            1590, 1591, 1592, 1593, 1595, 1596, 1598, 1599, 1601, 1602, 1604, 1605, 1607, 1608, 1609, 1610,
            1613, 1614, 1615, 1616, 1618, 1619, 1621, 1622, 1624, 1625, 1627, 1628, 1630, 1631, 1632, 1633,
            1637, 1638, 1639, 1640, 1642, 1643, 1645, 1646, 1648, 1649, 1651, 1652, 1654, 1655, 1656, 1657,
            1660, 1661, 1663, 1664, 1666, 1667, 1669, 1670, 1672, 1673, 1675, 1676, 1678, 1679, 1681, 1682,
            1685, 1686, 1688, 1689, 1691, 1692, 1694, 1695, 1697, 1698, 1700, 1701, 1703, 1704, 1706, 1707,
            1709, 1710, 1712, 1713, 1715, 1716, 1718, 1719, 1721, 1722, 1724, 1725, 1727, 1728, 1730, 1731,
            1734, 1735, 1737, 1738, 1740, 1741, 1743, 1744, 1746, 1748, 1749, 1751, 1752, 1754, 1755, 1757,
            1759, 1760, 1762, 1763, 1765, 1766, 1768, 1769, 1771, 1773, 1774, 1776, 1777, 1779, 1780, 1782,
            1785, 1786, 1788, 1789, 1791, 1793, 1794, 1796, 1798, 1799, 1801, 1802, 1804, 1806, 1807, 1809,
            1811, 1812, 1814, 1815, 1817, 1819, 1820, 1822, 1824, 1825, 1827, 1828, 1830, 1832, 1833, 1835,
            1837, 1838, 1840, 1841, 1843, 1845, 1846, 1848, 1850, 1851, 1853, 1854, 1856, 1858, 1859, 1861,
            1864, 1865, 1867, 1868, 1870, 1872, 1873, 1875, 1877, 1879, 1880, 1882, 1884, 1885, 1887, 1888,
            1891, 1892, 1894, 1895, 1897, 1899, 1900, 1902, 1904, 1906, 1907, 1909, 1911, 1912, 1914, 1915,
            1918, 1919, 1921, 1923, 1925, 1926, 1928, 1930, 1932, 1933, 1935, 1937, 1939, 1940, 1942, 1944,
            1946, 1947, 1949, 1951, 1953, 1954, 1956, 1958, 1960, 1961, 1963, 1965, 1967, 1968, 1970, 1972,
            1975, 1976, 1978, 1980, 1982, 1983, 1985, 1987, 1989, 1990, 1992, 1994, 1996, 1997, 1999, 2001,
            2003, 2004, 2006, 2008, 2010, 2011, 2013, 2015, 2017, 2019, 2021, 2022, 2024, 2026, 2028, 2029,
            2032, 2033, 2035, 2037, 2039, 2041, 2043, 2044, 2047, 2048, 2050, 2052, 2054, 2056, 2058, 2059,
            2062, 2063, 2065, 2067, 2069, 2071, 2073, 2074, 2077, 2078, 2080, 2082, 2084, 2086, 2088, 2089,
            2092, 2093, 2095, 2097, 2099, 2101, 2103, 2104, 2107, 2108, 2110, 2112, 2114, 2116, 2118, 2119,
            2122, 2123, 2125, 2127, 2129, 2131, 2133, 2134, 2137, 2139, 2141, 2142, 2145, 2146, 2148, 2150,
            2153, 2154, 2156, 2158, 2160, 2162, 2164, 2165, 2168, 2170, 2172, 2173, 2176, 2177, 2179, 2181,
            2185, 2186, 2188, 2190, 2192, 2194, 2196, 2197, 2200, 2202, 2204, 2205, 2208, 2209, 2211, 2213,
            2216, 2218, 2220, 2222, 2223, 2226, 2227, 2230, 2232, 2234, 2236, 2238, 2239, 2242, 2243, 2246,
            2249, 2251, 2253, 2255, 2256, 2259, 2260, 2263, 2265, 2267, 2269, 2271, 2272, 2275, 2276, 2279,
            2281, 2283, 2285, 2287, 2288, 2291, 2292, 2295, 2297, 2299, 2301, 2303, 2304, 2307, 2308, 2311,
            2315, 2317, 2319, 2321, 2322, 2325, 2326, 2329, 2331, 2333, 2335, 2337, 2338, 2341, 2342, 2345,
            2348, 2350, 2352, 2354, 2355, 2358, 2359, 2362, 2364, 2366, 2368, 2370, 2371, 2374, 2375, 2378,
            2382, 2384, 2386, 2388, 2389, 2392, 2393, 2396, 2398, 2400, 2402, 2404, 2407, 2410, 2411, 2414,
            2417, 2419, 2421, 2423, 2424, 2427, 2428, 2431, 2433, 2435, 2437, 2439, 2442, 2445, 2446, 2449,
            2452, 2454, 2456, 2458, 2459, 2462, 2463, 2466, 2468, 2470, 2472, 2474, 2477, 2480, 2481, 2484,
            2488, 2490, 2492, 2494, 2495, 2498, 2499, 2502, 2504, 2506, 2508, 2510, 2513, 2516, 2517, 2520,
            2524, 2526, 2528, 2530, 2531, 2534, 2535, 2538, 2540, 2542, 2544, 2546, 2549, 2552, 2553, 2556,
            2561, 2563, 2565, 2567, 2568, 2571, 2572, 2575, 2577, 2579, 2581, 2583, 2586, 2589, 2590, 2593,
        ];

        private readonly byte[] registers = new byte[256], keys = new byte[8], lfoNoise = new byte[256];
        private readonly Operator[] operators = new Operator[32];
        private readonly int[] lastFeedback = new int[8], prevFeedback = new int[8];
        private readonly long[] timers = [long.MaxValue, long.MaxValue];
        private long clock, nextTick = 64, busyUntil;
        private uint envelopeCounter, lfoCounter, noiseShift = 1;
        private int noiseCounter, amDepth, pmDepth, status;
        private bool dirty = true, noiseHigh;

        public byte Address { get; set; }
        public int Level { get; private set; }
        public byte Status => (byte)(status | (clock < busyUntil ? 0x80 : 0));

        public void Write(byte value)
        {
            busyUntil = clock + 64;
            registers[Address] = value;
            switch (Address)
            {
                case 8:
                    keys[value & 7] = (byte)(value >> 3);
                    UpdateKeys(value & 7);
                    break;
                case 0x14:
                    status &= ~((value >> 4) & 3);
                    for (int which = 0; which < timers.Length; which++)
                    {
                        if ((value & (1 << which)) == 0) timers[which] = long.MaxValue;
                        else if (timers[which] == long.MaxValue) timers[which] = clock + TimerPeriod(which);
                    }
                    break;
                case 0x19:
                    if ((value & 0x80) != 0) pmDepth = value & 127;
                    else amDepth = value & 127;
                    break;
                case >= 0x28: dirty = true; break;
            }
        }

        private int TimerPeriod(int which) => which == 0
            ? (1024 - (registers[0x10] * 4 + (registers[0x11] & 3))) * 64 : (256 - registers[0x12]) * 1024;

        public void Advance(long now)
        {
            for (int which = 0; which < timers.Length; which++)
            {
                while (timers[which] <= now)
                {
                    if ((registers[0x14] & (4 << which)) != 0) status |= 1 << which;
                    timers[which] += TimerPeriod(which);
                }
            }
            while (nextTick <= now)
            {
                Level = Tick();
                nextTick += 64;
            }
            clock = now;
        }

        private void UpdateKeys(int channel)
        {
            if (dirty) LoadOperators();
            for (int slot = 0; slot < 4; slot++)
                operators[channel * 4 + slot].SetKey((keys[channel] & (1 << slot)) != 0);
        }

        private int Tick()
        {
            if (dirty) LoadOperators();
            envelopeCounter++;
            if ((envelopeCounter & 3) == 3) envelopeCounter++;
            bool clockEnvelope = (envelopeCounter & 3) == 0;
            ClockLfo(out int am, out int pm);
            int mix = 0;
            for (int channel = 0; channel < 8; channel++)
            {
                int sensitivity = registers[0x38 + channel];
                int pmShift = (sensitivity >> 4) & 7, amShift = sensitivity & 3;
                int delta = pmShift == 0 ? 0 : pmShift < 6 ? pm >> (6 - pmShift) : pm << (pmShift - 5);
                for (int slot = 0; slot < 4; slot++)
                {
                    ref var op = ref operators[channel * 4 + slot];
                    if (clockEnvelope) op.ClockEnvelope(envelopeCounter >> 2);
                    op.Phase += delta == 0 ? op.Step : PhaseStep(ref op, delta);
                }
                mix += MixChannel(channel, amShift == 0 ? 0 : am << (amShift - 1));
            }
            mix = Math.Clamp(mix, short.MinValue, short.MaxValue);
            uint magnitude = (uint)(mix ^ (mix >> 31));
            int discardedBits = Math.Max(0, BitOperations.Log2(magnitude) - 8);
            return (mix >> discardedBits) << discardedBits;
        }

        private void ClockLfo(out int am, out int pm)
        {
            int noiseRate = (registers[0x0f] & 31) ^ 31;
            for (int i = 0; i < 2; i++)
            {
                noiseShift <<= 1;
                noiseShift |= ((noiseShift >> 17) ^ (noiseShift >> 14) ^ 1) & 1;
                if (noiseCounter++ < noiseRate) continue;
                noiseCounter = 0;
                noiseHigh = (noiseShift & 0x20000) != 0;
            }
            int rate = registers[0x18];
            lfoCounter += (uint)((16 | (rate & 15)) << (rate >> 4));
            if ((registers[1] & 2) != 0) lfoCounter = 0;
            int step = (int)((lfoCounter >> 22) & 255);
            lfoNoise[(step + 1) & 255] = (byte)(noiseShift >> 17);
            switch (registers[0x1b] & 3)
            {
                case 0: am = step ^ 255; pm = step; break;
                case 1: am = step < 128 ? 255 : 0; pm = am ^ 128; break;
                case 2:
                    am = (step < 128 ? (step ^ 255) : step) * 2 & 255;
                    pm = (step & 64) != 0 ? am : ~am;
                    break;
                default: am = pm = lfoNoise[step]; break;
            }
            am = am * amDepth >> 7;
            pm = (sbyte)pm * pmDepth >> 7;
        }

        private void LoadOperators()
        {
            dirty = false;
            ReadOnlySpan<int> coarseDetune = [0, 384, 500, 608];
            for (int channel = 0; channel < 8; channel++)
            for (int slot = 0; slot < 4; slot++)
            {
                ref var op = ref operators[channel * 4 + slot];
                int index = channel + OperatorOffset[slot];
                int note = registers[0x28 + channel] & 127;
                int octave = note >> 4;
                int semitone = (note & 15) - ((note & 15) >> 2);
                op.Frequency = (octave * 12 + semitone) * 64 + (registers[0x30 + channel] >> 2);
                int fine = (registers[0x40 + index] >> 4) & 7, keyCode = note >> 2;
                op.Detune = (fine & 3) == 0 ? 0 : Detune[keyCode * 3 + (fine & 3) - 1];
                if ((fine & 4) != 0) op.Detune = -op.Detune;
                op.PitchOffset = coarseDetune[registers[0xc0 + index] >> 6];
                op.Multiple = Math.Max((registers[0x40 + index] & 15) * 2, 1);
                op.Step = PhaseStep(ref op, 0);
                op.TotalLevel = (registers[0x60 + index] & 127) << 3;
                int attack = registers[0x80 + index], release = registers[0xe0 + index];
                int keyScale = keyCode >> (3 - (attack >> 6));
                op.AttackRate = Rate((attack & 31) * 2, keyScale);
                op.DecayRate = Rate((registers[0xa0 + index] & 31) * 2, keyScale);
                op.SustainRate = Rate((registers[0xc0 + index] & 31) * 2, keyScale);
                op.ReleaseRate = Rate((release & 15) * 4 + 2, keyScale);
                int sustain = release >> 4;
                op.SustainLevel = (sustain == 15 ? 31 : sustain) << 5;
                op.AmEnabled = (registers[0xa0 + index] & 128) != 0;
            }
        }

        private static int PhaseStep(ref Operator op, int delta)
        {
            int pitch = Math.Clamp(op.Frequency + op.PitchOffset + delta, 0, 8 * 768 - 1);
            int step = ((Pitch[pitch % 768] << 5) >> (7 - pitch / 768)) + op.Detune;
            return (step * op.Multiple) >> 1;
        }

        static Ym2151()
        {
            for (int i = 0; i < 256; i++)
            {
                SineLoss[i] = (int)Math.Round(-256 * Math.Log2(Math.Sin((i + 0.5) * Math.PI / 512)));
                Exponential[i] = (int)Math.Round(1024 * Math.Pow(2, (255 - i) / 256.0)) << 2;
            }
        }

        public Ym2151()
        {
            Array.Fill(registers, (byte)0xc0, 0x20, 8);
            foreach (ref var op in operators.AsSpan())
                op.Envelope = 0x3ff;
        }

        private static int Rate(int rate, int keyScale) => rate == 0 ? 0 : Math.Min(rate + keyScale, 63);

        private int MixChannel(int channel, int am)
        {
            int index = channel * 4;
            int connection = registers[0x20 + channel], algorithm = connection & 7, feedback = (connection >> 3) & 7;
            int modulation = feedback == 0 ? 0 : (lastFeedback[channel] + prevFeedback[channel]) >> (10 - feedback);
            int a = operators[index].Output(modulation, am);
            prevFeedback[channel] = lastFeedback[channel];
            lastFeedback[channel] = a;

            int b = operators[index + 1].Output(algorithm is 1 or 2 or 7 ? 0 : a >> 1, am);
            int c = operators[index + 2].Output(algorithm switch
            {
                0 or 2 => b >> 1,
                1 => (a + b) >> 1,
                5 => a >> 1,
                _ => 0
            }, am);
            if ((connection & 0x80) == 0) return 0;

            int d = channel == 7 && (registers[0x0f] & 0x80) != 0
                ? operators[index + 3].Noise(noiseHigh, am) : operators[index + 3].Output(algorithm switch
            {
                0 or 1 or 4 => c >> 1,
                2 => (a + c) >> 1,
                3 => (b + c) >> 1,
                5 => a >> 1,
                _ => 0
            }, am);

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
            public int Phase, Step, Envelope, TotalLevel, Frequency, Detune, Multiple, PitchOffset;
            public bool AmEnabled;
            public int AttackRate, DecayRate, SustainRate, ReleaseRate, SustainLevel;
            private bool key;
            private EnvelopeStage stage;

            public void SetKey(bool down)
            {
                if (key == down) return;
                key = down;
                if (down)
                {
                    if (stage == EnvelopeStage.Attack) return;
                    Phase = 0;
                    StartAttack();
                }
                else
                {
                    stage = EnvelopeStage.Release;
                }
            }

            private void StartAttack()
            {
                stage = EnvelopeStage.Attack;
                if (AttackRate >= 62) Envelope = 0;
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
                else Envelope = Math.Min(0x3ff, Envelope + step);
            }

            private readonly int EffectiveEnvelope(int am) => Math.Min(Envelope + TotalLevel + (AmEnabled ? am : 0), 0x3ff);

            public readonly int Noise(bool high, int am)
            {
                int amplitude = (EffectiveEnvelope(am) ^ 0x3ff) << 1;
                return high ? -amplitude : amplitude;
            }

            public readonly int Output(int modulation, int am)
            {
                if (Envelope > 0x380) return 0;
                int phase = (Phase >> 10) + modulation;
                int index = ((phase & 0x100) == 0 ? phase : ~phase) & 255;
                int attenuation = SineLoss[index] + (EffectiveEnvelope(am) << 2);
                int amplitude = Exponential[attenuation & 255] >> (attenuation >> 8);
                return (phase & 0x200) == 0 ? amplitude : -amplitude;
            }
        }
    }
}
