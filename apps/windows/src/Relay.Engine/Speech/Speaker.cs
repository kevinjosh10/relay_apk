namespace Relay.Engine.Speech;

/// <summary>Speaks with the voice the user chose, falling back to the Windows voice so Relay is never silent.</summary>
public static class Speaker
{
    /// <summary>Completes true when finished, false when interrupted.</summary>
    public static async Task<bool> SpeakAsync(SpeechService speech, SpeechOutput voice, string text, Action<string>? log, CancellationToken ct)
    {
        if (speech.IsCloud(SpeechKind.Tts) && !string.IsNullOrWhiteSpace(text))
        {
            try
            {
                SpeechResult r = await speech.SynthesizeAsync(text, ct);
                if (r.Ok)
                {
                    return await voice.PlayAsync(r.Audio!);
                }
                log?.Invoke($"cloud voice: {r.Message} Using the Windows voice.");
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException)
            {
                log?.Invoke($"cloud voice couldn't play ({e.Message}). Using the Windows voice.");
            }
            if (ct.IsCancellationRequested)
            {
                return false;
            }
        }
        return await voice.SpeakAsync(text);
    }
}
