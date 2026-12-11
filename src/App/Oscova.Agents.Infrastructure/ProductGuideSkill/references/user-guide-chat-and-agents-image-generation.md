# Generate images in chat

Describe a picture and your agent can show it in its reply. Oscova sends your description to the OpenAI or Google Gemini account you choose, then saves and displays the returned file.

## Set up image generation

1. Save your OpenAI or Google Gemini API key in **Settings** > **Credentials** if you have not already.
2. Open **Settings** > **Preferences** > **Image generation** and choose **OpenAI** or **Google Gemini** as the **Provider**.
3. Select the saved key under **Credential**. Keep the **Model** shown below or replace it with any image model your account can use.
4. Click **Save image generation settings**.
5. Open the agent's tool picker and enable the **Image** tool. New agents do not have it until you enable it.

| Provider | Prefilled model |
|---|---|
| OpenAI | `gpt-image-2` |
| Google Gemini | `gemini-3.1-flash-image` |

Image generation uses only the key saved on this page, separate from your chat model providers. Choose **Off** to turn it off.

> **Note:**
> Your provider bills each image to your account. Image requests are not counted in Oscova's model spending limits.

## Ask for a picture

Ask in ordinary words, for example "Draw a red kite above a lighthouse in watercolor". The reply shows **Generating image** until the picture appears. Select the picture to open the viewer and choose **Download** to save the original file.

Image generation works for the agent you chat with directly in the browser. It is unavailable to delegated agents, scheduled tasks and messaging channels, and whenever Local-only mode applies to you, the agent or the run.

Stopping the response cancels a request that is still waiting.

## Where images are stored

Find the PNG, JPEG or WebP file in the chat's generated images folder. Its name starts with the first words of your description.

These files are unencrypted, so the agent and other tools can reuse them. Ask the agent to copy an image to a workspace folder to keep it elsewhere.

| Chat action | Effect on images |
|---|---|
| Reload or reopen | Shows the same image. |
| Branch | Copies images to the new branch. |
| Delete | Deletes the chat's images. Incognito chats keep them only in temporary storage. |

Each image request is recorded in the egress audit like other online tools.
