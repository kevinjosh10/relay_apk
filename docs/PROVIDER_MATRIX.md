# Provider matrix

Intended provider coverage per capability (`PRODUCT_SPEC.md` §9–12). **Nothing here is verified yet.** Phase 2 verifies each provider against its *official* documentation (auth, endpoints, audio formats, streaming protocol, limits, language support) and with a real key before its status changes. Model identifiers are user-configurable data, never hard-coded assumptions.

**Status** — `planned` · `docs-verified` (official docs read, adapter written) · `live-verified` (exercised with a real key; date + evidence in PROGRESS.md) · `blocked (reason)`.

## Speech recognition

| Provider | Kind | Streaming | Indic focus | Status |
|---|---|---|---|---|
| Wispr Flow (Voice Interface API) | cloud — preferred hackathon STT | verify | verify | planned |
| Sarvam (Saaras / speech-to-text) | cloud — preferred Indic | REST per utterance (< 30 s) | 23 language codes incl. `unknown` auto-detect | docs-verified (Windows adapter; awaiting owner key) |
| ElevenLabs Scribe | cloud | verify | verify | planned |
| OpenAI transcription (Whisper family) | cloud | REST per utterance | partial | docs-verified; OpenAI-compatible path live-verified via owner's gateway 2026-11-28 (real api.openai.com key pending) |
| Groq-hosted Whisper | cloud | verify | partial | planned |
| Deepgram | cloud | yes (verify) | verify | planned |
| Google Cloud Speech-to-Text | cloud | yes (verify) | verify | planned |
| Azure Speech | cloud | yes (verify) | verify | planned |
| whisper.cpp (small/base model) | local | chunked | multilingual (model-dependent) | allowed later (ADR-0009); model download needs owner approval |
| Sherpa-ONNX ASR | local | yes | model-dependent | planned |
| Vosk | local | yes | limited | planned |
| Platform on-device recognizers | local (verify offline) | yes | OS/language-pack dependent | Windows SAPI en-US live-verified (default; endpointer for cloud STT) |

## Speech synthesis

| Provider | Kind | Streaming | Indic focus | Status |
|---|---|---|---|---|
| Sarvam Bulbul | cloud — preferred Indic | no (REST, base64 WAV, 2,500 chars/request) | 11 language codes | docs-verified (Windows adapter; awaiting owner key) |
| ElevenLabs | cloud | yes (verify) | verify | planned |
| OpenAI speech | cloud | REST, WAV | partial | docs-verified; OpenAI-compatible path live-verified via owner's gateway 2026-11-28 |
| Azure Speech | cloud | yes (verify) | verify | planned |
| Google Cloud Text-to-Speech | cloud | verify | verify | planned |
| Cartesia | cloud | yes (verify) | verify | planned |
| Piper voices (via Sherpa-ONNX) | local | yes | voice-dependent | allowed later (ADR-0009); voice download needs owner approval |
| Platform TTS (TextToSpeech / SAPI+WinRT / AVSpeechSynthesizer) | local (verify offline) | yes | installed-voice dependent | Windows SAPI live-verified (default and fallback) |

## Reasoning and vision

| Provider | Kind | Vision | Tool calling / structured output | Status |
|---|---|---|---|---|
| Sarvam (chat completions v2: sarvam-105b, glm5.3, gemma4…) | cloud — preferred Indic | verify | verify | docs-verified (Windows adapter; awaiting owner key) |
| Anthropic | cloud | yes (verify model) | verify | planned |
| OpenAI | cloud | yes (verify model) | verify | planned |
| Google Gemini | cloud | yes (verify model) | verify | planned |
| Groq | cloud | verify | verify | planned |
| DeepSeek | cloud | verify | verify | planned |
| OpenRouter | cloud (aggregator) | model-dependent | model-dependent | planned |
| Cerebras | cloud | verify | verify | planned |
| Custom OpenAI-compatible base URL | cloud gateway | endpoint-dependent | endpoint-dependent | live-verified via owner's gateway (chat, transcription, speech) |
| Ollama / llama.cpp / GGUF | local LLM | — | — | removed (ADR-0009: reasoning is cloud-only) |

Text-only models receive structured semantic + OCR observations, never image payloads they cannot accept.

## Translation and embeddings

| Provider | Capability | Status |
|---|---|---|
| Sarvam translation | translation (Indic) | planned |
| Google Cloud Translation | translation | planned |
| Azure Translator | translation | planned |
| Local embedding model (ONNX Runtime) | embeddings for memory retrieval | planned (Phase 9) |

## Capability registry fields (Phase 2)

modalities · languages · streaming protocol · context capacity · tool calling · structured output · auth scheme · timeouts · concurrency limits · privacy class (local / LAN / cloud) · fallback compatibility · health.
