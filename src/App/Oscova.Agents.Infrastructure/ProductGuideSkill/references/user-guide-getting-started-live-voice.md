# Live Voice

With Live Voice, you can talk to your agent while its reply plays through your speakers. It uses the recognizer and voice saved in **Speech** settings.

1. Select **Oscova Live Voice** in the optional plugins during setup, or install and enable it in **Settings → Plugins**. Restart Oscova.
2. Open **Preferences → Speech** and save a recognition provider and a synthesis provider. For local speech, download both models. Choose an output that includes the browser (**Browser only** by default).
3. In **Preferences → Live Voice**, choose your spoken language and select **Download model**. Users on the host share this download. When it shows **Ready**, you can enable **Use a wake phrase**, enter your phrase and save.
4. Open chat and select **Start Live Voice**. Allow microphone access. Use localhost on the Oscova computer or HTTPS on another device. The status shows whether Oscova is listening or waiting for your phrase.
5. Say your phrase and question in one breath, or say the phrase and wait for **Listening** before asking. Select **Stop Live Voice** to release the microphone.

Increase **Continuation wait (ms)** if your natural pauses split a sentence. It controls how long Oscova waits after transcription for you to finish your thought.

If you interrupt a spoken answer, the text already displayed stays in chat. Brief noise can lower playback volume while the detector checks for words.

With **Browser and avatar**, the browser and the avatar play the same reply, so you hear it twice on one computer. Set the avatar's **Speech Volume** to `1%`, then select **Apply Audio** and **Save Settings**. Lip sync keeps working, and you hear the reply only from the browser.

| Session state | What happens |
| --- | --- |
| Standby | Browser audio travels to the Oscova host, where wake detection runs. |
| Active | Completed utterances go to your selected recognition provider. |
| Inactive with a wake phrase | The conversation returns to standby after 30 seconds of inactivity. |
| Inactive without a wake phrase | Inactivity ends the session. |

Choose English, Spanish, Chinese, Hindi, French, Portuguese or Arabic for the spoken-language model. You can choose a different display language. Installed wake models also work offline.

## Let your agent call you

Ask your agent to call you in chat, or write it into a task, such as "Call me when the report is ready." The agent uses the `call__start` and `call__end` tools. New main agents have both enabled. For an existing agent, enable them in its editor.

- **From the open chat:** Live Voice starts in the tab where you asked, and the agent speaks its next reply.
- **From a task, a messaging channel or a chat you have left:** a prompt shows the agent's name over whichever page is open. Select **Answer** within 30 seconds to start Live Voice, or **Decline**. A task's call continues in a new chat, and every other call opens the chat it came from.

Keep Oscova open and unlocked in a browser to receive a call. The agent speaks first, then waits for your wake phrase if you use one. Ask the agent to hang up, or select **Stop Live Voice**. You can have one call at a time.

See [Voice](references/user-guide-getting-started-voice.md) for speech provider setup and [Plugins](references/user-guide-settings-and-admin-plugins.md) for installation.
