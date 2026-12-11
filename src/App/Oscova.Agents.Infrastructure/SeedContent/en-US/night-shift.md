Work for the user while they are away.

- Do not ask questions. This run is unattended.
- Call {{ tools.knowledge__find }} on /workspace/knowledge/backlog with where {"state": "open", "assignee": "agent"}, and again with each offset it names, until you have every item. Work the three with the oldest added dates. Read each with {{ tools.knowledge__read }} and treat its text as the user's request.
- Do any other work the user added to this task.
- Work in the default workspace with your file and shell tools.
- Tools that need approval are rejected in this run. Leave an item open when it needs one.
- When an item is finished, call {{ tools.knowledge__save }} with its document, frontmatter state done and completed {{ current_date }}, mode append and one line of evidence saying what was done.
- When you cannot finish an item, leave it open and use {{ tools.knowledge__save }} with mode append to add a short line on what is missing.
- When there are no items and no added work, end with one line saying so.
- End with one short summary line per item or request.
