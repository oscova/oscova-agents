# Logs

Use application logs to investigate Oscova, agent, integration and background-task issues.

> **Note:**
> A log entry is a timestamped record written by the application. It can include severity, logger name, event name, message, metadata and exception details.

## Open and filter logs

Open **Application Logs** from the profile menu and select your filters.

| Control | What it does |
|---|---|
| **Scope** | Admins can choose **Mine** or **System**. The dialog never shows another user's logs. |
| **Level** | Choose **All Levels**, **Trace**, **Debug**, **Info**, **Warn**, **Error** or **Fatal**. |
| **Log file** | Choose the structured log archive to inspect. |
| **Search logs...** | Type a term and press **Enter**. |
| **Refresh** | Reload available files and entries from disk. |



Level filters include more severe entries. **Info** includes Info, Warn, Error and Fatal. **Warn** includes Warn, Error and Fatal.

## Read entries

The table shows time, level, logger and message. Warning rows are lightly highlighted, and error and fatal rows receive stronger highlighting.

Expand a row with metadata or exceptions. Metadata shows structured key-value details. Exceptions show the exception type, message and stack trace when available.

| Log limit | Behavior |
|---|---|
| Page | 100 entries by default. Use the page buttons for more matches. |
| Selected file | Oscova reads the newest 50,000 valid entries before filtering and paging. |
| Retention | Daily JSONL streams retain up to 14 archives per user or system stream. |

The dialog does not provide a copy action.

## Export logs

Choose a log file and select **Export**.

| Export format | Contents |
|---|---|
| **Original JSON Lines** | Downloads the complete selected file and ignores the active filters. |
| **Filtered text** | Exports all matches from the newest 50,000 valid entries in a readable format. |
| **Filtered CSV** | Exports the same matches with stable columns for spreadsheet tools. |

Filtered exports include matches for the active level and search across pages, including beyond the current 100-entry page.

## Clear a log file

Select **Clear** to erase the selected log file after confirmation.

The button is disabled while logs are loading or when no file is available.

> **Caution:**
> Clearing a log file cannot be undone. Use **Export > Original JSON Lines** before clearing a file you need to preserve.

## Privacy and sharing

Logs may include provider names, URLs, user IDs, file names, integration context, exception details and other sensitive values.

Review every log before sharing it outside your team.

The dialog shows each user only their own logs. To help someone troubleshoot, ask them to export their own log and review it before sending it.

## Troubleshooting

Check the logs after model provider test failures, failed tool-server reconnections or failed Telegram, Discord or Avatar Engine actions.

- For agent task failures, inspect the task run first, then use logs for lower-level errors.
- If no log files appear, perform the failing action again and select **Refresh**.
- If an older entry is missing from a very large log file, it may be outside the newest 50,000 valid entries read by the dialog.

## Related articles

- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [MCP servers](references/user-guide-connections-mcp-servers.md)
- [Network](references/user-guide-settings-and-admin-network.md)
