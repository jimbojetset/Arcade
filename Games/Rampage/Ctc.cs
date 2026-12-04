namespace Arcade.Rampage;

internal sealed class Ctc
{
    private readonly Channel[] channels = [new(), new(), new(), new()];
    private int vector;
    private int ActivePriority => Array.FindIndex(channels, channel => channel.InService);
    private int Pending
    {
        get
        {
            int active = ActivePriority;
            for (int i = 0; i < channels.Length && (active < 0 || i < active); i++)
                if (channels[i].Pending) return i;
            return -1;
        }
    }
    public bool Interrupt => Pending >= 0;

    public void Reset()
    {
        for (int i = 0; i < channels.Length; i++) channels[i] = new Channel();
        vector = 0;
    }

    public byte Read(int index) => (byte)channels[index].Count;

    public void Write(int index, int value)
    {
        Channel channel = channels[index];
        if (channel.Load)
        {
            channel.Constant = channel.Count = value == 0 ? 256 : value;
            channel.Load = false;
            channel.Ticks = 0;
            channel.Running = (channel.Control & 0x48) == 0;
        }
        else if ((value & 1) == 0)
        {
            if (index == 0) vector = value & 0xf8;
        }
        else
        {
            channel.Control = value;
            channel.Load = (value & 4) != 0;
            if ((value & 0x80) == 0) channel.Pending = false;
            if ((value & 2) != 0)
            {
                channel.Running = channel.Pending = false;
                channel.InService = false;
            }
        }
    }

    public void Trigger(int index)
    {
        Channel channel = channels[index];
        if (channel.Load || channel.Constant == 0) return;
        if ((channel.Control & 0x40) != 0) Count(index);
        else if ((channel.Control & 8) != 0) channel.Running = true;
    }

    public void Advance(int clocks)
    {
        for (int i = 0; i < channels.Length; i++)
        {
            Channel channel = channels[i];
            if (!channel.Running || (channel.Control & 0x40) != 0) continue;
            int scale = (channel.Control & 32) != 0 ? 256 : 16;
            channel.Ticks += clocks;
            while (channel.Ticks >= scale)
            {
                channel.Ticks -= scale;
                Count(i);
            }
        }
    }

    private void Count(int index)
    {
        Channel channel = channels[index];
        if (--channel.Count != 0) return;
        channel.Count = channel.Constant;
        if ((channel.Control & 128) != 0) channel.Pending = true;
        if (index == 0) Trigger(1);
    }

    public byte Acknowledge()
    {
        int index = Pending;
        if (index < 0) return 255;
        channels[index].Pending = false;
        channels[index].InService = true;
        return (byte)(vector | (index << 1));
    }

    public void Return()
    {
        int index = ActivePriority;
        if (index >= 0) channels[index].InService = false;
    }

    private sealed class Channel
    {
        public int Control, Ticks, Constant, Count;
        public bool Load, Running, Pending, InService;
    }
}
