# Run only if

Set a check that a scheduled or chained start must pass. When the check is false the run is skipped, and the agent makes no model request.

## Write the condition

- Enter one true or false expression without braces, such as `file_exists("/workspace/default/ready.txt")`.
- Click a shortcut under the editor to insert it at the cursor. **Insert variable…** searches every check this task may use, with what it does, where it comes from and a ready example.
- Join checks with `&&` and `||`, reverse one with `!`, and group them with brackets.
- The choices follow the task's agent, or its custom task settings when the task has them. A check that needs a tool the task lacks is not offered.

## Save

- **Save** checks the text. A wrong name, a wrong argument or an unavailable check shows the correction under the editor and keeps your draft.
- Save with no text to remove the condition.
- The condition is stored when you save the task. **Cancel** discards this edit.
- Run now and webhook starts bypass the check.

## Related

- [Create or edit task](dialog.agent-task-editor.md)
- [Insert variable](dialog.prompt-variables.md)
