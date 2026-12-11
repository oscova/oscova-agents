# Configure outbound hook

An outbound hook runs a command or calls an HTTP endpoint when an Oscova event occurs.

- Enter **Name**, choose **Handler type** and select **Events**. Use **Enable this hook** to turn it on.
- Set **Timeout seconds** between 1 and 300.
- For **Command**, enter the command, an optional working directory and one argument per line.
- For **HTTP**, enter the URL and any static or saved-secret headers.
- **Fail open** continues work after a transport or execution failure. An explicit denial still blocks a blocking event.
- Select **Save hook** to return your edits to the parent page, then **Save hooks** there to keep them.

> Command hooks require the operator. They run with the server's permissions. Check that you trust the command and destination.

## Related

- [Hooks](settings.hooks.md)
