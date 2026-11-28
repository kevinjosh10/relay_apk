# ADR-0009: Reasoning is cloud-only. Speech is Windows by default, small local models allowed, cloud speech opt-in

- Status: accepted (owner decision, 2026-11-28)
- Amends: ADR-0002 (standalone and offline-first) where it planned local language models.
- Context: two owner directives conflicted. The hardware-independence directive says no local models. The later universal directive asks for local inference (Ollama, llama.cpp, GGUF, distributed local AI). The owner chose: "Cloud only, no models. Piper and Whisper are fine, small ones, not our own downloaded LLMs. Make sure it works with Whisper and Sarvam keys."

## Decision

1. **Reasoning** (questions, open-ended requests, planning) uses only providers the user brings a key for (OpenAI, Anthropic, Gemini, Groq, OpenRouter, DeepSeek, Cerebras, Sarvam, custom OpenAI-compatible gateways). Relay does not bundle, download or host any language model. Ollama, llama.cpp and GGUF support are removed. Directive features 35 (distributed local AI inference) and 40 (personal AI host) are dropped.
2. **Speech** has three tiers:
   - Platform speech (Windows SAPI recognizer and voices) is the default. It works offline and with no keys.
   - Cloud speech is opt-in, using the same keys. Speech to text: OpenAI-compatible `/audio/transcriptions` (Whisper family) or Sarvam `/speech-to-text` (Saaras). Voice: OpenAI-compatible `/audio/speech` or Sarvam `/text-to-speech` (Bulbul).
   - Small local speech models (Whisper small/base, Piper voices) are allowed later as an offline upgrade. They are not LLMs. Downloading one needs the owner's approval for size and source.
3. **One privacy switch.** "Allow cloud providers" gates every non-loopback call, reasoning and speech alike. With it off, Relay never touches the network (offline-first is unchanged). The API setup screen states plainly what is sent, to whom, and when.
4. **Never silent.** If a cloud voice fails, Relay speaks with the Windows voice. If cloud transcription fails, Relay uses what the Windows recognizer heard, if anything. Fallback only goes from cloud to local, never from local to a cloud the user didn't choose.

## How speech to text works with a cloud provider

The Windows recognizer stays on as the endpointer: it decides when an utterance starts and ends. Relay sends only that utterance's audio (WAV, at least 400 ms long) to the chosen provider, never a continuous stream. While Relay itself is speaking, nothing is captured.

## Consequences

- Offline, Relay handles commands through the deterministic local parser and catalog (open/switch/close apps, sites, typing, volume, media, time). Open-ended questions need a cloud reasoning provider. Relay says so when none is configured.
- One OpenAI or Sarvam key covers chat, transcription and voice (stored once in Credential Manager).
- Sarvam has no documented model-list endpoint. Its connection test is a real one-token chat call, and the model list comes from its API reference.
- Indian languages: Sarvam speech covers 11 TTS and 23 STT language codes (per its API reference). Until a key is supplied, Relay's offline recognition is SAPI en-US only.
