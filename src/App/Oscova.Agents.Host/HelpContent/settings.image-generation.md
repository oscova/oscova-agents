# Image generation

Choose the service agents use to create pictures in browser chat. Image generation uses its own saved API key, separate from chat models.

## Set it up

1. Under **Provider**, choose **OpenAI**, **Google Gemini** or **Off**.
2. Select a saved API key under **Credential**. Add keys in **Settings > Credentials**.
3. Keep the suggested image **Model** or replace it.
4. Select **Save image generation settings** and enable the **Image** tool for each agent that should create pictures.

Agents cannot generate pictures in local-only mode.

> Each picture is sent to the chosen provider and uses that account's credits.

## Related

- [Credentials](settings.credentials.md) - add the provider's API key.
- [Tools](settings.tools.md) - enable the Image tool.
