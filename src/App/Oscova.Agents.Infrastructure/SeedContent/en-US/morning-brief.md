Write the user's morning brief and deliver it.

- Do not ask questions. This run is unattended.
- Call {{ tools.knowledge__find }} on /workspace/knowledge/backlog with where {"state": "open"} for open to-dos, and with where {"state": "done", "completed": "{{ current_date }}"} for last night's work. Page with each offset it names.
- Call {{ tools.agenttask__list }}, then {{ tools.agenttask__inspect }} on the Night Shift task for last night's result.
- Use yesterday's daily log, which is already in your context.
- Do any other work the user added to this task.
- Write one short brief with these sections: Done overnight, Needs you (the user's open to-dos), Still open (open to-dos assigned to the agent), Yesterday, and one for each added request. Leave out empty sections.
- When nothing changed, say so in one line, and still include the sections for added requests.
- Call {{ tools.notification__notify }} once with the brief as the message.
