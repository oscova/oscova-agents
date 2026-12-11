# Plugin details

Check an installed plugin's identity and find out why it could not load. This view leaves activation settings unchanged.

- Review **Name**, **Plugin ID**, **Version**, **Assembly** and **Entry Type**.
- **Current Status** describes the running installation. **Load On Next Restart** shows the saved activation choice.
- Read **Diagnostic** for a loading failure.
- Model-plugin advice distinguishes declared requirements, detected hardware and runtime verification. Detecting an NVIDIA GPU does not establish that CUDA libraries load. Test a saved model provider to verify inference.

Enabled plugins run trusted code inside Oscova.

## Related

- [Plugins](settings.plugins.md)
