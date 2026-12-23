### Novo

- Seu agente pode ligar para você. Peça a ele ou inclua a ligação em uma tarefa e depois atenda ou recuse no cartão. As ligações exigem o plugin Live Voice. Em um agente que você já tem, primeiro ative `call__start` e `call__end` nas configurações dele.

  ![Um cartão informando que o assistente está ligando, com Recusar e Atender](whats-new-voice-call.webp)

- As tarefas podem verificar se há trabalho antes de executar. Adicione uma verificação **Executar somente se**, e uma tarefa agendada sem nada a fazer será ignorada antes de chamar seu modelo. Isso economiza tokens.

  ![Uma tarefa com uma verificação Executar somente se abaixo do agendamento](whats-new-run-only-if.webp)

- Oculte nomes e outros textos privados dos seus agentes. Adicione-os como **Palavras mascaradas** em **Configurações > Contas e Acesso > Privacidade**. Os agentes veem um substituto quando usam as ferramentas de arquivos do Oscova, e seus arquivos mantêm o texto real. Mensagens de chat, anexos e comandos de shell não são cobertos.
- Digite `/permissions` para ver ou alterar as aprovações de ferramentas de um chat, ou `/resume` para reabrir um chat recente. Ambos também funcionam no Discord, no Telegram, nas mensagens diretas do Slack, no Gmail e no Outlook.

  ![Os comandos /permissions e /resume na caixa de mensagem](whats-new-chat-commands.webp)

- Instale um plugin de agente uma única vez e escolha quais dos seus agentes o usam. Os operadores também podem compartilhar um plugin com outros usuários.
- Peça a um agente no chat para importar uma habilidade de uma pasta ou usar um plugin que você já instalou. Em um agente que você já tem, primeiro ative `skillauthoring__import` e `agentplugin__assign` nas configurações dele.
- Abra a barra lateral pela borda para ver um nome ao lado de cada ícone.

  ![A barra lateral com um nome ao lado de cada ícone](whats-new-sidebar-names.webp)

- Veja nesta janela o que mudou após cada atualização. Abra-a novamente quando quiser pelo menu da sua conta.

### Melhorado

- Comandos de shell e scripts agora acessam somente as habilidades atribuídas ao agente. Se um comando dependia de outra habilidade, atribua-a ao agente.
- Novos chats começam com o último modo de aprovação que você escolheu.
- Daily Memory, Dreaming e Night Shift ignoram uma execução quando não há nada novo.
- Links no chat, **Artefatos** e **Arquivos** abrem o mesmo documento no espaço de trabalho, com suas imagens e prévias de PDF.
- Seu histórico de notificações agora é criptografado quando você desbloqueia o cofre.
- A frase de ativação padrão do Live Voice agora é "Hey Agent". Uma frase que você salvou continua a mesma.

### Corrigido

- Você pode continuar um chat depois de mudar para outro provedor de modelos.
- As respostas continuam enquanto as ferramentas de arquivos atualizam o progresso.
- Uma gravação em silêncio não é mais enviada ao agente como mensagem.
- Textos e links longos quebram linha dentro do chat, e a página Tarefas cabe em janelas menores.
