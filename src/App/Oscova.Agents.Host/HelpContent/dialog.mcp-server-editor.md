# Configure MCP server

Choose how to connect to this server's tools. HTTP connects to a service. STDIO starts a program.

- Enter **Name** and choose **Transport**.
- HTTP requires an **Endpoint**. Enter optional headers one `key=value` per line.
- STDIO requires a **Command**. Add an optional working directory and one argument per line. Keep paths with spaces on one line without shell quotes.
- Select **Device** for personal STDIO programs and install the program there. Regular users must choose an enrolled device.
- **Host process** uses the device's application permissions. **Docker sandbox** requires Docker on the execution device. Enable its container execution plugin as the only launcher, then restart. Without it, the connection stops without switching to native execution.
- Set **Network use** to reflect actual access.
- **Environment Variables** accepts saved `KEY=VALUE` entries. Host processes read bare `KEY` at launch and omit missing values.
- **Save server** applies your edits. **Cancel** discards them. A server installed by an agent with blank values stays off until you fill them and save.
- After saving, check the connection status. Correct errors and reconnect.

> Stored header and literal environment values are visible in server details. They lack the protection of Credentials entries.

## Related

- [MCP Servers](settings.mcp.md)
