# Model Providers

Connect local or cloud chat and embedding models. Chat needs a configured default provider. Rows show credentials under names and test results above actions, in labelled groups on narrow screens.

## Configure providers

- Add, edit, duplicate, test or delete chat providers. DeepSeek supports thinking and tool calls in hosted chat.
- Downloading and saving are separate. The first provider becomes default. Later default and fallback choices save immediately. Changes apply to later runs even if outdated agent/task reference cleanup fails.

## Embeddings and failures

- Embeddings support conversation recall and semantic Library search. Choose Ollama, OpenAI, OpenRouter or an OpenAI-compatible endpoint. Other types are chat-only.
- Fallback protects only the default before output. Its saved options and any stricter run limit apply.
- Only the shared provider's owner can change its budget or select **Continue anyway** for one interactive turn.
- For a failed **Test**, check endpoint, model, credential and local service. LLamaSharp tests one-token inference with extra memory. For unconfirmed cleanup, check server logs before retrying.
- Restart after provider plugin installation or activation.

## Related

- [Chat Memory Store](chat-memory.md) - stored memories.
- [Main Agent](settings.main-agent.md) - agent provider defaults.
- [Set model budget](dialog.edit-model-budget.md)
- [Model budget reached](dialog.model-budget-warning.md)
- [Download provider model](dialog.provider-model-download.md)
- [Download GGUF model](dialog.local-model-download.md)
- [Configure chat provider](dialog.model-provider-editor.md)
- [Configure embedding provider](dialog.embedding-provider-editor.md)
- [Chat provider details](dialog.model-provider-details.md)
