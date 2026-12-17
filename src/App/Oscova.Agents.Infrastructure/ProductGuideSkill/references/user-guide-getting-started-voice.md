# Voice

Dictate a message, hear a reply or carry on a hands-free conversation. Choose speech models on your own hardware or hosted speech from OpenAI, DeepSeek or ElevenLabs.



Automatic speech recognition (ASR) turns microphone audio into text. Text-to-speech (TTS) turns an agent's text into spoken audio.

## Choose speech providers

1. Install a speech plugin. Interactive `oscova start` includes DeepSeek and OpenAI in its optional-plugin checklist. Select the plugin you want, or install it later through [Plugins](references/user-guide-settings-and-admin-plugins.md), enable it and restart.
2. Open **Speech** settings and pick a provider for recognition and another for synthesis. The selectors are per user and available to every role.
3. Select **Save speech settings**. Either save button saves all current speech drafts.

Save before using **Test Voice**, because the test uses the saved synthesis provider and voice. Changing the synthesis draft previews that provider's voice list without saving it.

| Provider state | What you see or do |
| --- | --- |
| No enabled plugin | If no speech plugin is enabled, Speech settings shows installation guidance. |
| Disabled provider | A disabled provider keeps your saved choices and reports unavailability until its plugin is enabled again or you choose another installed provider. |
| Model setup | Local providers show download cards for the required models. Hosted OpenAI providers show credential and model fields, and OpenAI synthesis also shows a voice selector. |
| Shared OpenAI key | To reuse one OpenAI key, select the same saved credential for recognition, synthesis and your OpenAI model configuration. Each selection is independent, and OpenAI model support works without the speech plugin. |

## Download local models

Download local models to run recognition or synthesis on your hardware.

| Local capability | Model and behavior |
| --- | --- |
| Recognition | Whisper detects the spoken language automatically. |
| Synthesis | Kokoro provides spoken replies and voice preview. |

On Linux, install the OpenMP runtime (`libgomp1` on Ubuntu) for local recognition. Without it, Whisper cannot load and transcription fails. Local synthesis does not need it.

Use the download cards to follow progress or cancel an active download. Each card shows **Ready** after installation.

The model files are not bundled, so downloading them makes an outbound network request from the host. The voice selector and **Test Voice** stay disabled until the saved synthesis provider is ready.

### NVIDIA local speech

Local recognition and synthesis are separate optional plugins:

| Plugin | Model | Platform |
| --- | --- | --- |
| `Oscova.Agents.Plugins.LocalSpeechRecognition` | Whisper | Windows x64, Linux x64, Intel Mac and Apple Silicon. |
| `Oscova.Agents.Plugins.LocalSpeechSynthesis` | Kokoro | Apple Silicon required on macOS. |

Install the capabilities you need through [Plugins](references/user-guide-settings-and-admin-plugins.md), enable them, then restart before selecting their local providers.

At startup, each selected local speech capability offers one **CPU / NVIDIA CUDA** choice on Windows x64 and Linux x64. CPU is selected first, recognition and synthesis can use different editions, and macOS uses CPU without this question.

NVIDIA acceleration uses `Oscova.Agents.Plugins.LocalSpeechRecognition.Cuda` and `Oscova.Agents.Plugins.LocalSpeechSynthesis.Cuda` on Windows x64 or Linux x64. Each is a separate edition of its own capability and keeps its models and settings. Prepare these prerequisites for the Oscova host process:

- A compatible NVIDIA driver and NVIDIA GPU.
- For recognition, CUDA 13 compatible with Whisper's 13.0.1 requirement.
- For synthesis, CUDA 13 and cuDNN 9 for ONNX Runtime 1.31.

Oscova does not install the driver, toolkit or cuDNN. Installing a package checks its structure and platform assets. **Active** means the plugin loaded and speech **Ready** means its model file exists, but neither confirms that CUDA can initialize.

Initialization failures leave details in application logs. Install the CPU edition and restart to recover.

The package uses GPU device zero, and individual unsupported ONNX operators may run on CPU. Kokoro keeps separate sessions per user, so GPU memory use grows with active speech sessions.

AMD or Intel GPU acceleration, accelerated macOS synthesis, GPU selection, automatic runtime rollback and switching without restart are not available.

## Configure DeepSeek speech

1. Install the optional **Oscova DeepSeek** plugin and restart.
2. In **Settings > Speech**, select **DeepSeek** separately for recognition and synthesis. Both can use the built-in DeepSeek chat provider's saved credential.

| Capability | Configuration |
| --- | --- |
| Dictation | Detects the language automatically. Keep each recording within 120 seconds and 8 MiB. |
| Synthesis | Choose **Stella** (default) or **Tide**. Select **Test Voice** to hear the voice. |

## Configure OpenAI speech

| OpenAI capability | Default model |
| --- | --- |
| Recognition | `gpt-4o-mini-transcribe` |
| Synthesis | `gpt-4o-mini-tts` |

If your account or deployment uses different model IDs, edit the model fields before saving.

OpenAI speech counts as available when the linked credential has a stored value. Transcription or synthesis can still fail if the key, model, account access or endpoint is invalid.

OpenAI recognition sends recorded audio to the configured endpoint. OpenAI synthesis sends reply text. Local Whisper and Kokoro process those inputs on the Oscova host.

## Configure ElevenLabs

1. Install and enable **Oscova ElevenLabs** in [Plugins](references/user-guide-settings-and-admin-plugins.md), then restart.
2. Add its API-key credential in Credentials as a saved secret. The operator can also use an environment reference such as `ELEVENLABS_API_KEY`.
3. Select ElevenLabs and that credential independently for recognition and synthesis.
4. Choose a voice from the list loaded for the synthesis credential, then select **Save speech settings**.

Recognition defaults to `scribe_v2`, with `scribe_v1` also supported. Synthesis defaults to `eleven_flash_v2_5`.

An empty voice list means no voices were returned. If discovery fails, check the selected credential and its voice permissions, then select the credential again.

A populated credential does not verify account permissions or available credits. **Test Voice** consumes synthesis credits, and recognition sends the recorded audio to ElevenLabs and consumes transcription credits.

## Choose and test a voice

1. Pick a voice. For local synthesis the dropdown is disabled until synthesis is ready and voices have loaded. Each local choice shows the voice name, gender and language, while Oscova saves its provider voice ID. OpenAI synthesis offers the built-in OpenAI voice list.
2. Enter **Sample text** and select **Test Voice**. The button activates only when synthesis is ready and the sample text is not empty.
3. Select **Save speech settings** to make the voice the saved voice for future replies.

## Use voice in chat

Choose a control beside the dashboard input.

| Control | Purpose | Requirements |
| --- | --- | --- |
| Microphone | Dictates one message. | Speech recognition. |
| Speaker | Reads replies aloud. | Speech synthesis. |
| **Start Live Voice** | Starts a hands-free chat. [Set up Live Voice](references/user-guide-getting-started-live-voice.md) | Appears with the optional Live Voice plugin enabled. Uses recognition, synthesis and browser playback. |

> **Important:**
> If these controls are greyed out, return to Speech settings and confirm recognition and synthesis are ready.

Your browser must grant microphone access. A single push-to-talk recording is limited to 20 MB when it is transferred from the browser.

## Speak selected words

Enable the **Speech** tool for your agent and save a working synthesis provider and voice in Speech settings.

You can then ask for a detailed written answer and a separate spoken sentence, for example: "Explain this fully, then speak just the main takeaway."

- The tool speaks the text the directly selected chat agent supplies. Delegated agents cannot deliver speech to your chat.
- It works even with **Read aloud** off and leaves that button unchanged. If **Read aloud** is on, the written reply can also be read automatically.
- Explicit speech uses your saved Speech voice and output destination. Avatar controls use the operator's saved Speech provider and voice.
- The Speech tool requires an active web chat and follows local-only restrictions.
- Synthesis runs on the Oscova host or configured provider, so a phone browser can play the prepared audio too. If the browser blocks playback, tap the page to resume the queued clip. A prepared clip does not confirm audible playback, and reopening a conversation does not replay earlier speech.

## Transcribe recordings

With the **Speech** tool enabled and a working recognition provider saved in Speech settings, attach a WAV recording and ask what it says. The agent can also transcribe a WAV file in an allowed workspace folder, including from scheduled tasks and channel chats.

| Transcription detail | What to expect |
| --- | --- |
| File format | The file must be a mono or stereo uncompressed PCM or float WAV of up to 20 MB, recorded at 8 kHz or higher. Other audio formats are not supported. |
| Provider and privacy | The recording goes to your selected recognition provider, so a cloud provider such as OpenAI or ElevenLabs receives the audio. Local-only restrictions block cloud providers, and cloud transcriptions appear in the run's Egress Audit. |
| Long transcript | Long transcripts show their start in the reply and save the full text for the agent to read. |
| OpenAI output limit | The default OpenAI model may cut a long transcript short at 2,000 output tokens. That's roughly 10 minutes of speech, depending on the speaker and language. |

## Avatar speech output

Only admins see the output selector. It saves immediately. Non-admin users always hear speech in the browser. For avatar output, configure the separate Oscova Avatar Engine and check that it is reachable.

| Output | Playback |
| --- | --- |
| **Browser only** | Browser playback (default). |
| **Browser and avatar** | Plays in both destinations and keeps browser audio if avatar delivery becomes unavailable. |
| **Avatar only** | Sends audio to the Engine. This mode has no browser fallback, so check the Engine before selecting it. |

## Troubleshooting

| Symptom or selection | What to do |
| --- | --- |
| The microphone button is disabled | Confirm the selected recognition provider is available. |
| Spoken replies or **Test Voice** are disabled | Confirm the selected synthesis provider is available. |
| Local speech is selected | Download the corresponding model and wait for the card to show **Ready**. |
| OpenAI speech fails | Confirm the saved credential has a value and the model ID is valid. |
| Recording will not start | Allow microphone access in the browser and retry. Browsers block the microphone on a plain HTTP network address, so on another device open Oscova over [HTTPS](references/user-guide-settings-and-admin-network.md). |
| A draft sounds unchanged | Save it before testing. **Test Voice** uses the saved provider. |
| Avatar-only output is silent | Confirm the Engine is running and reachable from Avatar settings. |
| Each reply plays twice | With **Browser and avatar** on one computer, set the avatar's **Speech Volume** to `1%`. Lip sync keeps working at that level. |

## Related articles

- [Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
- [Connect the Engine](references/avatar-engine-connecting.md)
