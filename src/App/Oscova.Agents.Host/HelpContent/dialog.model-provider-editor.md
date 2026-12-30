# Configure chat provider

Connect a chat model and choose the defaults for its later runs.

## Connect a model

- Choose **Provider Type**, **Provider Name** and **Model ID**. Override endpoints with a valid **Base URL**. Authenticate with a **Saved API Key**.
- Where available, **Fetch models** lists IDs. DeepSeek supplies its hosted endpoint and `deepseek-flash`. Link a DeepSeek key to choose another model and apply its capabilities.
- Ollama **Download model** requires a running server and existing registry tag. Choose a local GGUF file or direct HTTP or HTTPS download.
- Foundry Local requires its enabled plugin and a downloaded model.

## Choose defaults

- Match image and thinking capabilities to the model. Choosing a fetched model fills them.
- With **Supports thinking outputs** on, **Reasoning effort** lists the levels of the fetched model. **Default** leaves the choice to the provider. Changing the model returns to **Default**.
- Zero **Context Window Size** means unknown capacity.
- Select **Enable Google Search** (Gemini) or **Enable web search** (OpenAI, DeepSeek). Charges may apply.
- LLamaSharp CUDA **Advanced options** offer full offload or 1–2147483647 GPU layers. CPU estimates exclude GPU memory.
- Ollama **Keep alive** accepts durations, `-1` for indefinite loading or `0` to unload after responding.
- **Treat as local** requires a trusted endpoint. Prices accept non-negative USD/million tokens (blank if unknown).
- **Chat Options** controls sampling, penalties, seed, output length and tool calls. **Clear** keeps provider defaults. **Reset to defaults** changes the draft.
- **Test** sends one short message with the settings on screen, which your provider bills. LLamaSharp runs a short local check. A dialog shows the result, and **Cancel** there stops the test.
- **Save** applies changes. **Cancel** discards them.

## Related

- [Model Providers](settings.model-providers.md)
- [Download provider model](dialog.provider-model-download.md)
