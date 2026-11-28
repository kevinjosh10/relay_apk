using System.Media;

namespace Relay.Engine.Platform;

/// <summary>
/// Short, distinct, locally generated sounds so the user hears state changes instantly
/// (target: under 150 ms from the hotkey). Generated in memory — no asset files, no network.
/// </summary>
public sealed class Earcons : IDisposable
{
    private const int SampleRate = 22050;
    private readonly SoundPlayer _listening = Player(Tone((660, 55), (880, 70)));
    private readonly SoundPlayer _stopped = Player(Tone((880, 55), (520, 80)));
    private readonly SoundPlayer _confirm = Player(Tone((740, 60), (0, 40), (740, 60)));
    private readonly SoundPlayer _error = Player(Tone((330, 90), (247, 120)));
    private readonly SoundPlayer _done = Player(Tone((988, 45)));

    public bool Enabled { get; set; } = true;

    public void Listening() => Play(_listening);
    public void Stopped() => Play(_stopped);
    public void NeedsConfirmation() => Play(_confirm);
    public void Error() => Play(_error);
    public void Done() => Play(_done);

    private void Play(SoundPlayer player)
    {
        if (Enabled)
        {
            player.Play(); // asynchronous; returns immediately
        }
    }

    private static SoundPlayer Player(byte[] wav)
    {
        var player = new SoundPlayer(new MemoryStream(wav));
        player.Load();
        return player;
    }

    /// <summary>16-bit mono PCM WAV of consecutive (frequencyHz, milliseconds) segments; 0 Hz is silence.</summary>
    internal static byte[] Tone(params (int Hz, int Ms)[] segments)
    {
        var samples = new List<short>();
        const double amplitude = 0.22 * short.MaxValue;
        foreach ((int hz, int durationMs) in segments)
        {
            int n = SampleRate * durationMs / 1000;
            int fade = Math.Min(n / 4, SampleRate * 6 / 1000);
            for (int i = 0; i < n; i++)
            {
                double envelope = Math.Min(1.0, Math.Min(i, n - 1 - i) / (double)Math.Max(1, fade));
                double value = hz == 0 ? 0 : Math.Sin(2 * Math.PI * hz * i / SampleRate) * amplitude * envelope;
                samples.Add((short)value);
            }
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int dataBytes = samples.Count * 2;
        w.Write("RIFF"u8);
        w.Write(36 + dataBytes);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(SampleRate);
        w.Write(SampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(dataBytes);
        foreach (short s in samples)
        {
            w.Write(s);
        }
        w.Flush();
        return ms.ToArray();
    }

    public void Dispose()
    {
        foreach (SoundPlayer p in new[] { _listening, _stopped, _confirm, _error, _done })
        {
            p.Stream?.Dispose();
            p.Dispose();
        }
    }
}
