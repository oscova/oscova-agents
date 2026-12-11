# Files

Use Files to organize your personal workspace and recover saved knowledge documents. Open a row’s actions menu to see what you can do with that item.

> **Note:**
> A workspace is a server-side folder area assigned to your account. Agents use workspace material only when their tools and allowed paths permit it.



## Browse folders

Use **Home** and the breadcrumb trail to move through folders. Folders appear before files, and entries are sorted by name.

Home holds system-managed files and folders. Open **workspace** to create a named workspace. Inside a workspace you can create and organize files and folders. Open the row menu for a workspace you created and choose **Rename** or **Delete**. If an agent or task used the old name, select the new workspace in its folder permissions. The built-in default, knowledge, library and tools workspaces are protected. If you have access to **Shared**, you can organize its contents there.

Recognized Oscova-managed folders show a short purpose description beneath the breadcrumb: agent definitions and data, workspaces, settings, prompts, skills, tasks, memory, conversations, logs, metrics, audit records, notifications and tool usage state, plus stable managed subfolders such as agent notes, daily memory, task runs and chat attachments.

Ordinary user-created subfolders show no description.

## Create folders and files

| Action | What it creates |
|---|---|
| **New Folder** | A folder in the current location. |
| **New File** | A blank editable file with extension `.md`, `.txt`, `.json`, `.yaml`, `.yml`, `.csv`, `.xml` or `.enc`. |

Names must be valid file names. Path traversal and unsafe names are rejected.

Memory, private-note and to-do concepts need a nonempty `type` in their YAML metadata. Ask an agent to create a concept, or upload a complete formatted document under its `.md.enc` filename. Empty or malformed concepts are rejected before storage.

## Upload files

1. Select **Upload** and choose up to 10 files of 10 MB or less each. If you select more, an error appears and you can choose a smaller batch.
2. Check the result. Uploads overwrite an existing file with the same name in the current folder.

For reference material agents read directly, prefer text formats over large binary files.

Uploads are staged through a temporary sibling file and promoted only after the size check succeeds, so a failed or oversized upload does not truncate the existing file.

### Add Library documents

For semantic discovery across reference documents, put supported files in the managed **library** workspace. Oscova indexes that folder separately so an authorized agent can use Library Search even when you do not remember a file name or exact wording.

Manage Library files on this screen: agents get read-only access, and these actions trigger indexing.

Direct disk changes are picked up during later reconciliation, including after a Host restart. **Watch My Files** does not monitor Library documents.

## Browse a coding project

Use **Add project** in chat to choose a connected device and name one existing folder there. The operator can also choose the server. Regular users need Projects permission.

A server project can use an allowed managed workspace or an external folder. Library, private application storage, filesystem roots and paths containing symbolic links cannot be project roots.

In a project chat, **Files** in Workspace browses the project and the agent's other authorized folders, with the agent's private folder labelled separately. Choosing another preview folder does not change the agent's working directory.

| Project view | Limits and controls |
|---|---|
| Folder listing | Up to 500 direct entries. |
| Text preview and editing | Up to 512 KiB and 5,000 lines. Writable files offer **Edit**, **Save** and **Cancel**. If another writer changes the file, Oscova handles the conflict. |
| **Changes** | Reviews staged, unstaged and untracked files with installed Git. You cannot stage, commit or restore here. |
| Workspace **History** | Provides restore points for eligible managed files. |

See [Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md) for project access, delegated approvals, supported Git layouts and encrypted or incognito behavior.

## Grant an agent access

The Files screen manages content. The agent editor controls which folders an agent can use.

1. Under **Workspace Folders**, select each managed workspace the agent may access. Selecting **Library** grants read-only access to its source files and adds the Library Search tools.
2. Under **Additional Folder Access**, choose **External** for an existing host folder or **Managed** for a path inside your user data.
3. Give each additional folder a unique **Label**, then choose **Read Only** or **Read & Write**. In sandbox mode the folder appears to the agent under `/mnt/<label>`.
4. Select **Save**. Changes are not saved automatically, and labels that resolve to the same mount name block saving until they are unique.

Oscova creates a **tools** workspace for reusable scripts and tool projects. Your main agent starts with read and write access. For a custom agent, select **tools** under **Workspace Folders**.

Each agent with access reuses the same files across chats.

Removing the selection removes its configured grant, though an explicitly selected project or a caller's delegated access can still make the folder available. Runtime instructions show the folders available to that run.

## Edit text files

Select an editable file name or choose **Edit** in its actions menu to open the built-in editor. It supports the same extensions as **New File** and content up to 512 KB. Use **Download** for larger files.

Markdown files get variable highlighting, and other formats open as plain text.

| File or action | Editor behavior |
|---|---|
| Create or save encrypted text | Keep the original extension and append `.enc`, as in `notes.md.enc`. Files marks it with a lock and encrypts it on create or save without prompting. |
| Open encrypted text | Unlock your vault to read the text. Existing plaintext `.enc` files open and become encrypted on their next Files save. Files protected by a different key, such as another account's file, cannot open. |
| Download | Downloading an encrypted file returns its ciphertext, not the plaintext shown in the editor. |
| Memory, private notes and to-dos | In the `memory`, agent `notes` and `backlog` folders, use YAML metadata with a nonempty `type`, followed by Markdown. Saving rebuilds the directory indexes. You can read derived `index.md.enc` files here. Edit the concept to update them. |
| Definitions and settings | Agent and task definitions, tool policies, personal context, system prompts and user settings are stored as encrypted files. Open them here to view and edit their decrypted content while your vault is unlocked. Saving a definition updates the app immediately. |
| Runtime prompts | Saving runtime prompt files such as compaction, memory, environment, tool-search and task-list prompts invalidates cached agents, so later runs use the updated content. A response already in progress keeps the prompt it started with. |

### File history

Personal Open Knowledge Format documents and their indexes keep up to 30 saved versions per file path. This includes agent memory and knowledge bundles you create. A first save records the committed contents. A changed save records the new contents and preserves the previous contents if needed. Saving identical text keeps the existing versions. Large binaries, ordinary workspace files and Shared files are outside this coverage.

Moving, renaming or deleting a file or folder leaves its saved versions at the path where Oscova captured them. For example, if you move `Reports/weekly.md.enc` into `Archive`, its earlier versions remain under `Reports`. A different file saved at the old path can add to the same history.

Only saved versions can be recovered. An older document that had no version when it was deleted has nothing to restore. Restoring a version changes the selected file. Related documents and indexes keep their own contents.

1. Open **File history** in the personal folder where the file used to live. Follow the breadcrumbs or open an archived folder, including one that has since been deleted.
2. Choose the file under **Missing files**, or select **All files with history** for an occupied path. Choose a timestamp to preview the saved text. **Latest available** marks the most recent capture.
3. Select **Restore** to write that version at its original path. Confirm the timestamp and path. Missing workspace folders are recreated. For an occupied path, review the current file and confirm **Replace existing file**, or choose **Restore as…** for another name or writable folder.

**Clear all file history…** permanently clears the saved versions in all your personal folders. Live files remain on disk. The next eligible changed save starts a new history.

## Organize files

| Action | Result |
|---|---|
| **Rename** | Enter a new name in the row menu’s dialog. An encrypted file keeps its encryption suffix. |
| **Copy to…** or **Move to…** | Choose a folder within the same root, then select **Copy here** or **Move here**. Use the checkboxes for a batch. File replacement requires confirmation. For a folder name collision, choose another location or rename the folder. |
| **Download** | Saves a copy to your computer. |
| **Delete** | Asks for confirmation, then removes the selected items. Deleting a folder removes its contents. There is no recycle bin. |

> **Important:**
> Export a backup before deleting large folders or reorganizing important reference material.

## If an agent cannot see a file

- Check that the file is in a workspace or external directory assigned to the agent.
- Look for a tool that can read files in the agent's selection.
- Check whether the allowed paths include the file location.
- After changing a grant, select **Save** in the agent editor.
- Check the file type and size against the tool you want to use.
- Manage Library files on this screen. **Watch My Files** does not trigger Library indexing.

Use a file or PDF tool when your prompt names a file. Use Library Search to find relevant passages across indexed Library files.

## Security behavior

The file API keeps operations inside your user directory and rejects paths that escape through traversal or symlinked segments.

> **Note:**
> A symlink is a filesystem shortcut that points somewhere else. Oscova rejects symlink escape paths so a workspace action cannot silently reach outside your user area.

## Related articles

- [Library search](references/user-guide-knowledge-and-files-library-search.md)
- [Workspaces](references/user-guide-concepts-workspaces.md)
- [Skills](references/user-guide-knowledge-and-files-skills.md)
- [Instructions](references/user-guide-knowledge-and-files-instructions.md)
