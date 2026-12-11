# Download provider model

Track a model download on the configured provider. Keep the dialog open until it finishes. **Cancel** or the header close button cancels the attempt.

- Ollama shows each layer's percentage and preparation status. A layer at 100% can still be part of an unfinished download.
- Select **OK** after the provider confirms completion. Closing the dialog refreshes the calling screen's model list. The model is available in the editor. Save the provider separately.
- A failure closes the dialog and shows the model and error on the calling screen. Correct the model ID or endpoint there and select **Download model** to retry.

Ollama stores the model on the configured Ollama server. Foundry Local uses its own model cache.

## Related

- [Model Providers](settings.model-providers.md)
