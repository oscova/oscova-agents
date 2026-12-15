# Speech

Choose recognition (audio to text) and synthesis (text to speech) separately. Hosted speech sends recordings or reply text to the configured endpoint.

## Configure and test

- Install local plugins or **Oscova OpenAI**, **Oscova DeepSeek** or **Oscova ElevenLabs**, then restart. Recognition detects the spoken language automatically.
- Download local Whisper or Kokoro models until **Ready**. Switching CPU or CUDA editions requires restart and keeps providers, models and voice selection.
- Choose saved credentials for hosted providers. For failed voice discovery, check the credential and its voice permissions, then reselect it. Choose an accessible ElevenLabs voice.
- Enable an unavailable provider's plugin and restart, or choose an installed provider. Your saved configuration remains.
- Either **Save speech settings** button saves all drafts. Save before **Test Voice**, which uses the saved provider and voice. Hosted transcription and **Test Voice** consume provider credits.
- Allow browser microphone access for dictation and Live Voice. Install the optional Live Voice plugin to set a wake phrase and conversation wait under **Preferences** in **Live Voice**.

## Output destination

Admins choose browser, avatar or both (**Browser only** by default). The choice saves immediately. Non-admins hear browser audio. **Avatar only** has no browser fallback. Live Voice needs an output that includes the browser.

## Related

- [Voice in chat](voice-in-chat.md) for dictation and spoken replies.
- [Plugins](settings.plugins.md) - install a speech edition.
- [Avatar Engine](settings.avatar.md)
