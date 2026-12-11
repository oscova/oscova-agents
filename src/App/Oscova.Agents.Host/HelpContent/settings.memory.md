# Memory

Turn on **Automatic Knowledge recall** and select **Save** to use relevant Knowledge passages in private chats. Each agent needs **Enable Memory** and access to Knowledge.

- **Embedding Provider** identifies the service that receives your passages and questions. Configure it in **Model Providers**.
- Raise **Minimum similarity** to return fewer, closer matches. The saved cutoff applies to the selected embedding model.
- Under **Try a message**, choose an agent, enter a question and select **Preview**. The source, score and excerpt show what a new chat would receive without starting one.
- Open **JSON** in **Session Inspector** to see what reached the agent. Each source contributes at most once per chat.
- Turn recall off and save to pause indexing and delivery. When you re-enable it, Oscova checks for changed Knowledge files before using them.
