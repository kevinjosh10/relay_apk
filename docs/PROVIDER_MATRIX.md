# Provider matrix

Intended provider coverage per capability (`PRODUCT_SPEC.md` §9–12). **Nothing here is verified yet.** Phase 2 verifies each provider against its *official* documentation (auth, endpoints, audio formats, streaming protocol, limits, language support) and with a real key before its status changes. Model identifiers are user-configurable data, never hard-coded assumptions.

**Status** — `planned` · `docs-verified` (official docs read, adapter written) · `live-verified` (exercised with a real key; date + evidence in PROGRESS.md) · `blocked (reason)`.

## Speech recognition

| Provider | Kind | Streaming | Indic focus | Status |
|---|---|---|---|---|
| Wispr Flow (Voice Interface API) | cloud — preferred hackathon STT | verify | verify | planned |
| Sarvam (Saaras / speech-to-text) | cloud — preferred Indic | verify | yes (verify per language) | planned |
| ElevenLabs Scribe | cloud | verify | verify | planned |
| OpenAI transcription (Whisper family) | cloud | verify | partial | planned |
| Groq-hosted Whisper | cloud | verify | partial | planned |
| Deepgram | cloud | yes (verify) | verify | planned |
| Google Cloud Speech-to-Text | cloud | yes (verify) | verify | planned |
| Azure Speech | cloud | yes (verify) | verify | planned |
| whisper.cpp | local | chunked | multilingual (model-dependent) | planned |
| Sherpa-ONNX ASR | local | yes | model-dependent | planned |
| Vosk | local | yes | limited | planned |
| Platform on-device recognizers | local (verify offline) | yes | OS/language-pack dependent | planned |

## Speech synthesis

| Provider | Kind | Streaming | Indic focus | Status |
|---|---|---|---|---|
| Sarvam Bulbul | cloud — preferred Indic | verify | yes (verify per language) | planned |
| ElevenLabs | cloud | yes (verify) | verify | planned |
| OpenAI speech | cloud | verify | partial | planned |
| Azure Speech | cloud | yes (verify) | verify | planned |
| Google Cloud Text-to-Speech | cloud | verify | verify | planned |
| Cartesia | cloud | yes (verify) | verify | planned |
| Sherpa-ONNX TTS (Piper / VITS / Kokoro voices) | local | yes | voice-dependent | planned |
| Platform TTS (TextToSpeech / SAPI+WinRT / AVSpeechSynthesizer) | local (verify offline) | yes | installed-voice dependent | planned |

## Reasoning and vision

| Provider | Kind | Vision | Tool calling / structured output | Status |
|---|---|---|---|---|
| Sarvam | cloud — preferred Indic | verify | verify | planned |
| Anthropic | cloud | yes (verify model) | verify | planned |
| OpenAI | cloud | yes (verify model) | verify | planned |
| Google Gemini | cloud | yes (verify model) | verify | planned |
| Groq | cloud | verify | verify | planned |
| DeepSeek | cloud | verify | verify | planned |
| OpenRouter | cloud (aggregator) | model-dependent | model-dependent | planned |
| Cerebras | cloud | verify | verify | planned |
| Custom OpenAI-compatible base URL | cloud or LAN | endpoint-dependent | endpoint-dependent | planned |
| Ollama | local / LAN | model-dependent | model-dependent | planned |
| llama.cpp server / embedded GGUF | local | model-dependent | grammar-constrained output | planned |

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
