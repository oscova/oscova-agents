# Local or cloud models

Choose a model provider before asking an agent a question. Local models run on your hardware and keep prompts there. Hosted models send prompts to a cloud service and usually answer faster on weak hardware.

A model provider is a saved connection to a local or hosted AI model. A chat provider answers messages. An embedding provider turns text into searchable vectors for memory.

## Provider choices

Choose a local provider to run a model on your hardware.

| Local provider | Setup |
| --- | --- |
| **Local** | Runs a downloaded GGUF model file through the optional LLamaSharp plugin, including on Intel macOS. Restart Oscova after installing or enabling the plugin. |
| **Foundry Local** | Discovers and downloads supported local models through its optional plugin. Its macOS native dependencies require Apple Silicon. |
| **Ollama** | Connects to an Ollama server by base URL and model name. The chat provider editor can download a model into that server's cache. |
| **LM Studio** | Is an OpenAI-compatible preset for a local server. |

Hosted connections use the following services.

| Hosted provider | Setup |
| --- | --- |
| **OpenAI** | Uses a saved OpenAI API key and hosted endpoint. |
| **DeepSeek** | Uses a saved DeepSeek API key and starts with `deepseek-flash`, with thinking and tool calls supported. Its endpoint is filled automatically. |
| **OpenRouter** | Uses an API key and an OpenAI-compatible gateway for many model families. |
| **NVIDIA NIM** | Connects to NVIDIA-hosted OpenAI-compatible chat models and starts with `nvidia/nemotron-3.5-lightning-30b-a3b`. For an existing provider using a retired model, select **Fetch models** and save an available replacement. |
| **Google**, **Anthropic** and **Groq** | Use their own hosted provider settings. |
| **OpenAI-compatible** | Connects to another service or proxy that follows OpenAI-style APIs. |

## Set up a provider during onboarding

Choose a model after the required profile-picture step, or skip it and finish later. Your vault is already unlocked, so you can test and save a hosted API key or environment-variable reference during onboarding.

The provider row lists Ollama, LM Studio, Local GGUF, Foundry Local, OpenAI, then the remaining hosted providers alphabetically. The generic OpenAI-compatible option is only available in Model Providers settings.

For a hosted provider:

1. Choose **Enter a value** to paste a key. The operator can instead choose **Use an environment variable** and enter its name. Regular users must store personal credential values.
2. Select **Fetch models**. This needs the variable's value to be visible to the Host process, so restart the Host if a newly added variable is not found.
3. Select **Continue**. Oscova saves either the pasted key or only the variable name.

## Share providers between users

You can use multiple chat providers. All users can select from the operator's catalog. The operator's credentials and private endpoint settings stay hidden. Regular users inherit the operator's default.

To add private providers, ask the operator for the **Manage personal model providers** permission. Your effective default is used unless a chat run, task or agent has an override.

## Add or edit a provider



1. Open **Model Providers** settings and select **Add custom provider**.
2. Choose the provider type first. Oscova fills common endpoint, model, capability and chat-option defaults for that type.
3. Set the name, model ID, optional base URL, credential reference, context window and capabilities. Optional input and output prices in USD per million tokens feed the dashboard cost estimate from reported token counts.
4. For hosted and OpenAI-compatible providers, select **Fetch models** to load model IDs. Choosing a fetched model also fills the context window, the capability checkboxes and the **Reasoning effort** list with what is known about it. These values stay editable.
5. Select **Test** to send one short message with these settings, then select **Save**.

With provider-management permission, you can view details, edit, duplicate, test or delete providers you own. Shared providers stay managed by the operator.

### Default and fallback

The **Default Provider** and **Fallback provider** dropdowns save immediately. The first provider you add becomes the default when no default exists.

A fallback protects runs that use the default, including when you explicitly select the same provider. Oscova tries it when the default cannot start or fails before response content appears.

Selecting a different provider for a chat, task or agent does not use the default's fallback.

### Local GGUF files

1. Choose an existing `.gguf` file or paste a direct HTTP or HTTPS download URL. Oscova normalizes Hugging Face `/blob/` links and downloads to its local models folder.
2. Keep the dialog open until the download finishes, or cancel it. Oscova selects the file after a successful download.

| LLamaSharp edition | Hardware and requirements |
| --- | --- |
| Base | CPU inference on Windows, Linux or Intel macOS. Metal on Apple Silicon. |
| CUDA | Windows or Linux x64 with a compatible NVIDIA GPU, driver and CUDA 13 runtime. |

Restart after replacing editions. Package advice distinguishes declared requirements and detected hardware from runtime verification.

On Linux, install the OpenMP runtime (`libgomp1` on Ubuntu). CUDA also needs the CUDA 13 runtime and cuBLAS libraries in the environment running Oscova. For containers, GPU access alone does not supply those libraries. Follow NVIDIA's Linux installation guide for CUDA runtime setup.

Review the estimate below **Context Window Size**. Missing metadata leaves it unavailable and still permits Save. CUDA **Advanced options** default to full offload, with a manual layer count when you need fewer layers.

Select **Test** in the editor or on the provider's row for a separate, bounded model load and short inference. It uses additional memory alongside already loaded models. See [model providers](references/user-guide-concepts-model-providers.md) for estimate limits and test outcomes.

### Ollama downloads

1. Start the Ollama server.
2. Enter its **Base URL** and the registry tag in **Model ID**.
3. Select **Download model**. You can download a model that is absent from the installed list without selecting **Fetch models** first.
4. Keep the dialog open until the download completes, then select **OK** to refresh the model list.
5. Save the provider separately.

A missing tag or unreachable server produces inline feedback in the editor. **Cancel** or the header close button cancels the attempt.

### Endpoint scope

Set **Endpoint scope** when Offline mode misclassifies a custom endpoint.

| Scope | Effect |
| --- | --- |
| **Auto-detect** | Checks the effective endpoint host. |
| **Treat as local** | Keeps a LAN gateway or local proxy available during local-only runs. |
| **Treat as cloud** | Blocks a proxy or remote endpoint during local-only runs. |

Force **Treat as local** only when you trust the endpoint. The override changes the egress decision even if the URL is public.

## Use credentials

Hosted providers usually need a saved API key credential. Create the credential in Credentials settings, then link it from the provider form.

OpenRouter model discovery can list public models without a key, but chat requests still need a valid credential.

For DeepSeek:

1. Create a key in the DeepSeek API platform.
2. Select DeepSeek in onboarding or the provider editor, then supply or link that credential.
3. Select **Fetch models**, choose a model and save. The selected model supplies its context and capability defaults. Flash accepts images, while `deepseek-v4-pro` is text-only.
4. Keep **Supports thinking outputs** selected to use thinking with tool calls, or clear it for non-thinking answers.

> **Important:**
> Do not paste API keys into prompts, system instructions, personal context or task instructions. Use saved credentials instead.

## Search with embeddings

Searching indexed conversation memory and semantic Library search need an embedding provider in addition to the chat provider. Explicit daily and long-term memory notes do not require embeddings.

| Embedding setup | Effect |
| --- | --- |
| Model output | The embedding provider has its own model ID and vector dimensions, which must match the embedding model output. |
| Changed identity | Changing the selected embedding provider, provider type, base URL, model ID or vector dimensions resets conversation-memory vectors and queues Library reconciliation. Source files remain in the Library and Oscova re-embeds them with the new identity. Until rebuilding finishes, semantic results can be incomplete. |
| Available providers | Embedding provider choices are filtered to provider types that support embeddings, and embedding entries never appear in chat-provider selectors. Local GGUF, Foundry Local, Google, Anthropic, DeepSeek, Groq and NVIDIA NIM are chat-only in Oscova. |

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Chat is disabled | Confirm at least one chat provider exists and a default is selected. |
| A provider test fails | Check the endpoint, model ID, credential and local service state. A passing connection test does not prove every prompt will succeed. |
| Local fails | Confirm the GGUF file exists and the process can read it. |
| Ollama fails | Confirm the server is running and the model name exists in Ollama. |
| Memory or Library search is unavailable | Configure a valid embedding provider and wait for indexing. Agent recall also requires memory enabled on the agent. |

## Related articles

- [Model providers](references/user-guide-concepts-model-providers.md)
- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
