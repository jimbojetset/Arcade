using Arcade.Hardware;

namespace Arcade.StarWars.Hardware;

// StarWarsAudio.Pokeys exposes this type to callers.
public sealed class AtariPokey(int clockHz = StarWarsHardware.CpuClockHz)
{
    private readonly SampledAtariPokey chip = new(clockHz);

    public int ClockHz => chip.ClockHz;
    public byte AudioControl => chip.AudioControl;
    public IReadOnlyList<byte> Registers => chip.Registers;

    public void Reset() => chip.Reset();
    public void Write(int register, byte value) => chip.Write(register, value);
    public float GenerateSample(int sampleRate) => chip.GenerateSample(sampleRate);
}
