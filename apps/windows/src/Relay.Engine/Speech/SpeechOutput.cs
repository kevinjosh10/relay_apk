using System.Media;
using System.Speech.Synthesis;

namespace Relay.Engine.Speech;

/// <summary>
/// Offline speech through the Windows speech synthesizer (SAPI), plus playback of WAV clips from
/// a cloud voice. Everything can be cut off immediately with <see cref="StopAll"/> — interruption
/// is a first-class UX requirement.
/// </summary>
public sealed class SpeechOutput : IDisposable
{
    private readonly SpeechSynthesizer _synth = new();
    private readonly object _gate = new();
    private TaskCompletionSource<bool>? _current;
    private SoundPlayer? _player;
    private CancellationTokenSource? _playStop;

    public SpeechOutput()
    {
        _synth.SetOutputToDefaultAudioDevice();
        _synth.Rate = 1; // slightly faster than default; adjustable later per user
        _synth.SpeakCompleted += (_, e) => _current?.TrySetResult(!e.Cancelled);
    }

    public bool IsSpeaking => _synth.State == SynthesizerState.Speaking;

    /// <summary>Speed (0.5–2.0, mapped to the Windows voice rate) and which installed voice to use.</summary>
    public void Configure(float rate, string? voice)
    {
        _synth.Rate = Math.Clamp((int)Math.Round((rate - 1f) * 10f), -10, 10);
        if (voice is not null && _synth.GetInstalledVoices().Any(v => v.Enabled && v.VoiceInfo.Name == voice))
        {
            _synth.SelectVoice(voice);
        }
    }

    public IReadOnlyList<string> Voices =>
        _synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToList();

    /// <summary>Speaks and completes when finished (true) or interrupted (false).</summary>
    public Task<bool> SpeakAsync(string text)
    {
        StopAll();
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _current = tcs;
        if (string.IsNullOrWhiteSpace(text))
        {
            tcs.TrySetResult(true);
            return tcs.Task;
        }
        _synth.SpeakAsync(text);
        return tcs.Task;
    }

    /// <summary>
    /// Plays PCM WAV clips in order; completes when finished (true) or interrupted (false), and
    /// faults when a clip can't be played so the caller can fall back to the Windows voice.
    /// Playback is asynchronous (the only mode <see cref="SoundPlayer.Stop"/> can cut off) and the
    /// wait is the clip's real length from its WAV header.
    /// </summary>
    public Task<bool> PlayAsync(IReadOnlyList<byte[]> clips)
    {
        StopAll();
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new CancellationTokenSource();
        lock (_gate)
        {
            _current = tcs;
            _playStop = stop;
        }
        _ = PlayClipsAsync(clips, tcs, stop.Token);
        return tcs.Task;
    }

    private async Task PlayClipsAsync(IReadOnlyList<byte[]> clips, TaskCompletionSource<bool> tcs, CancellationToken stop)
    {
        try
        {
            foreach (byte[] clip in clips)
            {
                TimeSpan length = WavDuration(clip) ?? throw new InvalidOperationException("The voice sent audio that isn't PCM WAV.");
                var player = new SoundPlayer(new MemoryStream(clip, writable: false));
                player.Load();
                lock (_gate)
                {
                    if (stop.IsCancellationRequested)
                    {
                        player.Dispose();
                        break;
                    }
                    _player = player;
                    player.Play();
                }
                try
                {
                    await Task.Delay(length + TimeSpan.FromMilliseconds(80), stop);
                }
                catch (OperationCanceledException)
                {
                    // StopAll already stopped the sound
                }
                finally
                {
                    lock (_gate)
                    {
                        if (_player == player)
                        {
                            _player = null;
                        }
                    }
                    player.Dispose();
                }
                if (stop.IsCancellationRequested)
                {
                    break;
                }
            }
            tcs.TrySetResult(!stop.IsCancellationRequested);
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException)
        {
            tcs.TrySetException(e);
        }
    }

    /// <summary>Length of a PCM WAV clip from its fmt and data chunks; null if it isn't one.</summary>
    internal static TimeSpan? WavDuration(byte[] wav)
    {
        if (wav.Length < 44 || !wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !wav.AsSpan(8, 4).SequenceEqual("WAVE"u8))
        {
            return null;
        }
        int byteRate = 0;
        int pos = 12;
        while (pos + 8 <= wav.Length)
        {
            ReadOnlySpan<byte> id = wav.AsSpan(pos, 4);
            uint size = BitConverter.ToUInt32(wav, pos + 4);
            int body = pos + 8;
            if (id.SequenceEqual("fmt "u8) && body + 12 <= wav.Length)
            {
                if (BitConverter.ToInt16(wav, body) != 1)
                {
                    return null; // only PCM is playable by the Windows sound player
                }
                byteRate = BitConverter.ToInt32(wav, body + 8);
            }
            else if (id.SequenceEqual("data"u8))
            {
                // Streamed WAVs may carry a placeholder size (0 or 0xFFFFFFFF): use what is there.
                long available = wav.Length - body;
                long data = size == 0 || size > available ? available : size;
                return byteRate > 0 ? TimeSpan.FromSeconds((double)data / byteRate) : null;
            }
            if (size > int.MaxValue - body)
            {
                return null;
            }
            pos = body + (int)size + (int)(size & 1);
        }
        return null;
    }

    public void StopAll()
    {
        _synth.SpeakAsyncCancelAll();
        lock (_gate)
        {
            _playStop?.Cancel();
            _playStop = null;
            _player?.Stop();
            _player = null;
        }
        _current?.TrySetResult(false);
    }

    public void Dispose()
    {
        StopAll();
        _synth.Dispose();
    }
}
