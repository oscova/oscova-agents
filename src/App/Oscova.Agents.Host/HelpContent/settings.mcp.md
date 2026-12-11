# MCP Servers

Connect tools from external programs or services through MCP servers. Narrow screens use labelled groups.

## Add a server

- In **Settings**, **Agents & AI**, **MCP Servers**, select **Find online** for registry listings, **Import JSON** for common configurations or **Add server** for HTTP or STDIO.
- A listing cannot establish trust. Saving cannot confirm connectivity. Failed and incomplete entries remain editable.
- Select new tools under each agent's **Allowed Tools**. Air-gapped runs omit **Internet** tools. Other declarations remain eligible, but public HTTP requests stay blocked.

## Manage connections

- **Enabled** controls availability. The operator's **Share with users** offers everyone a central connection. Sharing does not install programs elsewhere.
- Select **Device** for personal STDIO and install the program there. Recheck an offline configuration after reconnection. HTTP connects from the server without a Device selector.
- Run `oscova avatar mcp start` and add its localhost HTTP endpoint for Avatar tools.
- Edit to reconnect one server or choose **Reconnect all**. Changes apply live. Conflicting tool names block connection.
- Containerized STDIO needs an enabled container execution plugin and Docker on the executing device. Enable exactly one launcher and restart. Missing capability blocks connection without native fallback.

## Related

- [Tools](settings.tools.md) - available tools.
- [Import MCP configuration](dialog.mcp-import.md)
- [Find MCP servers online](dialog.mcp-registry-browser.md)
- [Configure MCP server](dialog.mcp-server-editor.md)
- [MCP server details](dialog.mcp-server-details.md)
