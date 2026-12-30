# Model providers

Save a provider connection for chat responses, scheduled tasks, conversation memory or semantic Library search. You can use both local models on your hardware and hosted services.

A model produces text or embeddings. A provider holds the connection details Oscova Agents uses to reach that model.

Your role determines which connections you can manage.

| Access | How it works |
| --- | --- |
| Operator's providers | The operator's providers are available to regular users, who choose among them without seeing credentials or private endpoint settings. |
| Personal providers | The operator can grant **Manage personal model providers** in **Edit user** so a user can create private connections with their own credentials and budgets. Revoking the permission keeps the definitions but prevents their use. |
| Provider selections | Chat and embedding selections are personal. Speech uses its own provider settings. |

## Chat providers

A chat provider answers messages. Oscova supports local GGUF models, Ollama, OpenAI, DeepSeek, Groq, OpenRouter, NVIDIA NIM, Google Gemini, Anthropic and generic OpenAI-compatible endpoints. LM Studio is available as an OpenAI-compatible preset.

Local GGUF requires the installed and enabled Oscova LLamaSharp provider plugin. Foundry Local has its own plugin for Windows x64, Linux x64 and Apple Silicon macOS. It needs no API key. Restart Oscova after you install or enable either plugin.

| DeepSeek setting | Behavior |
| --- | --- |
| Model | Starts with `deepseek-flash` and thinking enabled. Link a DeepSeek API key and select **Fetch models** to choose a model. |
| Images | Flash accepts images. `deepseek-v4-pro` accepts text only. |
| Thinking | Clear **Supports thinking outputs** to turn thinking off. |
| Embeddings | DeepSeek supports chat only. Semantic memory and Library search need a separate embedding provider. |

Each provider row shows the selected model, endpoint, credential state, prices for input and output, capability badges and last test result. It identifies the default and fallback providers. Row actions edit, duplicate, test or delete the provider. If no default exists, the first provider added becomes the default.

## Add or edit a provider



1. Choose **Provider Type** first so Oscova applies the known defaults.
2. Enter a **Provider Name**, the label shown in selectors and tables.
3. Choose a GGUF file for a local provider. For a hosted or compatible endpoint that needs an override, set **Base URL**. Select or download a model ID.
4. Link a **Saved API Key** when the provider needs one. **Manage credentials** creates or updates the secret first.
5. Set the capability flags, **Reasoning effort**, **Context Window Size** and any **Advanced options**.
6. Select **Test** to check the settings on screen, then select **Save**.

The provider tab has these controls.

| Control or provider | Configuration |
| --- | --- |
| Local model file | Choose a GGUF file from the local models folder, or download one from a direct HTTP or HTTPS GGUF URL. |
| Model catalog | **Fetch models** asks supported providers for available model IDs. Choosing a fetched model fills the context window, the capability flags and the **Reasoning effort** list with what is known about it. You can still change them. |
| Ollama downloads | Ollama and download-capable plugins offer **Download model** in the **Model ID** section. For Ollama, type a registry tag and download it without fetching first, including a model that was removed or never installed. The Ollama server at the configured Base URL stores it. |
| Downloads and licenses | Download-capable providers show license details and installation state when their catalog supplies them. Review a Foundry Local model's license before downloading. Installed catalog selections disable download. Foundry Local uses its own model cache instead of the GGUF models folder. |
| Offline classification | **Endpoint scope** stays on auto-detect or forces **Treat as local** or **Treat as cloud** for Offline mode. |
| Image input | **Supports images** makes an image analysis tool available for supported image attachments and local image paths in chat runs on that provider. |
| Thinking | **Supports thinking outputs** passes the model's reasoning-style outputs through supported runtime paths, including Ollama and OpenAI-compatible providers. Thinking works with tool calls and continues through saved history. |
| Draft size warning | **Context Window Size** also powers web-chat warnings when a draft is estimated to exceed the model's usable input window. |
| Usage estimates | **Input price** and **Output price** are standard USD rates per million tokens for dashboard estimates. Leave an unknown rate blank and enter zero when the rate is free. |
| Ollama model lifetime | Ollama providers can set **Keep alive**, sent as `keep_alive` with chat requests. Blank uses the server default. `5m` and `1h` keep the model loaded for that time, `-1` keeps it loaded indefinitely and `0` unloads it after the response. |

For Local GGUF with complete metadata, **Context Window Size** shows estimated fit for model weights and an F16 context cache. It excludes runtime buffers and other loaded models.

| Hardware | Capacity used for the estimate |
| --- | --- |
| CPU | 75% of the smaller known physical RAM or process-memory budget. The process budget is approximate. |
| Full CUDA offload | 90% of the total dedicated memory of one unambiguously identified NVIDIA adapter. |
| Apple Silicon | Counts unified memory once. |

These figures describe capacity. They do not measure free memory or guarantee successful inference.

The LLamaSharp CUDA edition defaults to **Full GPU offload**. Choose **Custom GPU layers** under **Advanced options** to request fewer layers. Partial placement shows the total footprint but leaves per-device fit unknown.

Save commits options only to this provider, Cancel discards the draft, and Duplicate makes an independent copy.

The CPU edition preserves saved CUDA options but ignores them. Changing provider type clears those options.

Ollama and Foundry Local manage their own placement, so host RAM or VRAM cannot establish their suitability. Unknown hardware or metadata still permits Save.

For LLamaSharp, **Test** loads the model and performs one short inference in a separate process. It can pass, fail, skip when another check is busy, time out or be cancelled.

The check has a 60-second deadline and up to five seconds for cleanup. It needs additional memory while other models remain loaded.

A pass reports observed backend, device and offloaded layers when native evidence is available. Tests of other providers do not prove acceleration. A previous result does not establish current spare memory.

If cleanup is unconfirmed, use the server log's process details before trying again.

On the **Chat Options** tab, tune request defaults such as temperature and sampling limits. Leave provider defaults unless you know the model needs a different style.

### Reasoning effort

Reasoning effort sets how much a model thinks before it answers. Higher levels usually take longer and use more tokens.

1. Select **Supports thinking outputs**.
2. Select **Fetch models** and choose your model. Oscova shows the levels that model has, under the provider's own names.
3. Choose a level in **Reasoning effort**, or keep **Default** to leave the choice to the provider. On **Default**, some models do not think.

The list disappears when the model has no levels. When its levels are unknown, it offers only **Default** and the level you saved. Changing the model, or its provider type, returns the level to **Default**.

Oscova uses the details each provider reports. For OpenAI, Google Gemini, Groq and NVIDIA NIM, it fills the gaps from the public models.dev catalog. Offline mode skips that download.

### Web search

For Google Gemini, open the Google chat provider and select **Enable Google Search** under **Model Configuration**. Save the entry. Gemini decides when to search with the provider's Google credential. Google Search charges may apply. To turn search off for this entry, clear the checkbox and save.

For an OpenAI or DeepSeek chat provider, select **Enable web search** under **Model Configuration** and save. Search starts off. The model decides when to search using that entry's saved credential.

DeepSeek Flash can search alongside agent tools when thinking is enabled. With thinking off, Flash can search on turns where no client functions are offered.

Web search charges may apply. To have only a delegated agent search, enable it on the delegated agent's provider entry.

### Download a model

1. Keep the progress dialog open. Ollama shows a percentage for the current layer. Preparation stages may have no percentage.
2. To cancel the attempt, select **Cancel** or the header close button.
3. After completion, select **OK** to refresh the model list and keep the typed ID. The download does not save the provider configuration.

If downloading fails, the editor shows the requested model and error in the **Model ID** section. Check that the tag exists in the registry and the server is reachable, then retry **Download model**.

## Which provider a run uses

When a chat or task runs, Oscova resolves the provider in this order:

1. A provider selected for that single chat run or task.
2. The selected agent's saved provider override.
3. Your default chat provider.

The fallback provider applies when the effective provider is your default, including an explicit selection of that same provider. Oscova tries it when the default cannot initialize or fails before any response content is emitted.

Fallback uses its own saved chat options and keeps any stricter output limit for the run. A different provider chosen for one run, task or agent gets no fallback.

Saved provider changes apply to later runs.

## Embedding provider

An embedding provider converts text into vectors for searching memory by meaning. You can choose a separate model for this search because the best chat model may differ.

Without one, agents cannot search past chats or Library files by meaning. Daily memory, Dreaming and saved memory notes keep working.

To add one:

1. Open **Settings** > **Agents & AI** > **Model Providers**.
2. In the **Embedding Provider** card, select **Add embedding provider**.
3. Choose a type that supports embeddings, such as Ollama or OpenAI, fill in the fields below, then save. The new provider becomes your selected embedding provider.

An embedding is a numeric representation of text. Similar text produces similar vectors, which makes memory search possible.

| Configuration | What to check |
| --- | --- |
| Fields | The editor asks for provider type, name, optional base URL, model ID, vector dimensions, endpoint scope and a saved credential. The vector dimensions must match the embedding model output. |
| Provider types | Ollama, OpenAI, OpenRouter and OpenAI-compatible endpoints support embeddings. Local GGUF, Foundry Local, Google, Anthropic, DeepSeek, Groq and NVIDIA NIM are chat-only, so the selector excludes them. |
| Identity changes | Saving a changed embedding identity (provider, type, base URL, model ID or dimensions) resets conversation-memory vectors and queues Library reconciliation. Library source files are kept and re-embedded. Semantic results can be incomplete while rebuilding. |

> **Important:**
> Searching indexed conversation memory needs both an embedding provider and **Enable Memory** on the agent. Chat and explicit daily or long-term memory notes work without embeddings. See [Chat memory](references/user-guide-chat-and-agents-chat-memory.md).

## Test a provider and estimate costs

Select **Test** in the provider editor to check your settings before you save, or on the provider's row to check the saved ones. The editor opens a dialog that shows the test running and then its result. Select **Cancel** there to stop it. For a chat provider you own, the test sends one short message with the model, reasoning effort and chat options you set. Your provider bills it like any other message.

| Test result | What to do |
| --- | --- |
| The provider accepted this model and these settings. | The setup works. A later prompt can still fail for its own reasons, such as its length. |
| The model provider rejected this request. | Choose another model or **Reasoning effort**. The log has the provider's reason. |
| Any other message | Check the endpoint, the credential and the connection. |

Tests of an embedding provider, or of a provider the operator shares with you, check only the connection. LLamaSharp always runs its own short check.

The metrics dashboard estimates costs from reported input and output tokens using the two rates saved when it recorded usage. Cached input uses the standard input rate. Estimates exclude other charges.

| Dashboard result | Meaning |
| --- | --- |
| Partial estimate | Some recorded usage could not be fully priced. |
| Amount unavailable | No recorded usage could be priced. |

Keep your rates current if you rely on cost summaries.

## Spending limits

1. Choose **Set budget** or **Edit budget** beside a provider you own.
2. Enter a daily limit, a calendar-month limit or both in USD. Leave a period blank to disable its limit.
3. Select **Save**.

Periods reset in the owner's configured time zone. Chat and embedding configurations use the same controls.

| Budget behavior | What happens |
| --- | --- |
| Shared allowance | An operator-owned provider has one combined allowance across everyone using it. A USD 20 limit allows USD 20 of combined estimated spending. A user's personal providers have separate budgets. |
| Chat and task limits | When a limit is reached, new chat turns and task attempts stop before model work begins. The provider owner can choose **Continue anyway** for one interactive operation. Messaging channels ask through their confirmation flow. The `oscova` command line stops and shows when the budget resets. Another user on the operator's provider must contact the operator or pick an alternative. Background tasks skip the attempt and keep their schedules. Already started operations finish, so concurrent work can exceed a cap. |
| Embedding limits | An exhausted embedding budget pauses new indexing and semantic searches with an explanation. Stored content, vectors and committed indexing progress stay intact, and scheduled indexing and later searches recheck availability. Saving a changed limit also queues Library reconciliation. |
| Status and notifications | Your row and the metrics Dashboard show your estimated spending and limits. A short status above the composer shows the reset time when a limit is reached. Other consumers see only the budget-reached notice, reset time and recovery guidance. Optional 80% notifications are sent once per provider and period. |
| Accounting | Recorded prices preserve historical costs after later edits. Local inference records zero cost. Incognito usage counts anonymously without conversation, agent or task identity. Missing token reports, missing prices or unavailable accounting show as incomplete estimates. Speech and separately billed tool services are outside these budgets, and the limits are not guaranteed invoice ceilings. |

## Offline mode and endpoint scope

Offline mode blocks public internet providers and egress tools during agent runs. Oscova classifies each provider by its effective URL:

| Provider or address | Offline classification |
| --- | --- |
| Local providers | Local GGUF and Foundry Local providers are local. |
| Local addresses | Local for loopback, private LAN, link-local and unique-local IPv6 addresses. |
| Public hosted endpoints | Cloud. |
| Custom proxy or gateway | **Endpoint scope** overrides auto-detection when a custom proxy or gateway would be classified incorrectly. Forcing **Treat as local** also removes protection for a public URL, so use it only for a trusted endpoint. |

Agent-level **Local only** follows the same blocking rules even when Offline mode is off, including for embedding search and indexing.

## Change providers safely

- Add and test a replacement provider before deleting an old one.
- Keep at least one default chat provider selected.
- Link saved credentials for hosted providers that require API keys.
- Deleting a provider clears default or fallback selection when necessary and removes matching agent and task overrides.
- Revisit embedding settings before changing dimensions after memories already exist.
- Use **Endpoint scope** sparingly. It changes how local-only enforcement treats the provider.

## Related articles

- [Local or cloud models](references/user-guide-getting-started-local-or-cloud-models.md)
- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Agent tasks](references/user-guide-automation-agent-tasks.md)
