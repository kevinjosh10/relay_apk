using System.Speech.Synthesis;

namespace Relay.Engine.Speech;

/// <summary>
/// Offline speech through the Windows speech synthesizer (SAPI). Every utterance can be cut off
/// immediately with <see cref="StopAll"/> — interruption is a first-class UX requirement.
/// </summary>
public sealed class SpeechOutput : IDisposable
{
    private readonly SpeechSynthesizer _synth = new();
    private TaskCompletionSource<bool>? _current;

    public SpeechOutput()
    {
        _synth.SetOutputToDefaultAudioDevice();
        _synth.Rate = 1; // slightly faster than default; adjustable later per user
        _synth.SpeakCompleted += (_, e) => _current?.TrySetResult(!e.Cancelled);
    }

    public bool IsSpeaking => _synth.State == SynthesizerState.Speaking;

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

    public void StopAll()
    {
        _synth.SpeakAsyncCancelAll();
        _current?.TrySetResult(false);
    }

    public void Dispose()
    {
        StopAll();
        _synth.Dispose();
    }
}
