# Create skill

Name the skill, describe when to use it and write its instructions in Markdown. The name becomes the folder for its `SKILL.md` file.

- **Additional properties (YAML)** accepts `license`, `compatibility`, `allowed-tools` and `metadata`.
- Put custom properties under `metadata`. Quote numbers or dates used as text.

```yaml
metadata:
  department: ops
  version: "1.0"
```

Select **Create**, then assign the skill in the agent editor under [Agents](settings.agents.md).

## Related

- [Skills](settings.skills.md)
