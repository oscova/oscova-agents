### Nouveau

- Votre agent peut vous appeler. Demandez-le-lui ou inscrivez l'appel dans une tâche, puis répondez ou refusez sur la carte. Les appels nécessitent le plugin Live Voice. Pour un agent que vous avez déjà, activez d'abord `call__start` et `call__end` dans ses paramètres.

  ![Une carte indiquant que l'assistant appelle, avec Refuser et Répondre](whats-new-voice-call.webp)

- Les tâches peuvent vérifier s'il y a du travail avant de s'exécuter. Ajoutez une condition **Exécuter seulement si**, et une tâche planifiée qui n'a rien à faire est ignorée avant tout appel à votre modèle. Vous économisez ainsi des tokens.

  ![Une tâche avec une condition Exécuter seulement si sous sa planification](whats-new-run-only-if.webp)

- Cachez des noms et d'autres textes privés à vos agents. Ajoutez-les comme **Mots masqués** dans **Paramètres > Comptes et accès > Confidentialité**. Les agents voient un texte de remplacement lorsqu'ils utilisent les outils de fichiers d'Oscova, et vos fichiers conservent le texte réel. Les messages de chat, les pièces jointes et les commandes shell ne sont pas couverts.
- Saisissez `/permissions` pour voir ou modifier les approbations d'outils d'un chat, ou `/resume` pour rouvrir un chat récent. Les deux fonctionnent aussi dans Discord, Telegram, les messages directs Slack, Gmail et Outlook.

  ![Les commandes /permissions et /resume dans la zone de message](whats-new-chat-commands.webp)

- Installez un plugin d'agent une seule fois, puis choisissez lesquels de vos agents l'utilisent. Les opérateurs peuvent aussi partager un plugin avec d'autres utilisateurs.
- Demandez à un agent dans le chat d'importer une compétence depuis un dossier ou d'utiliser un plugin que vous avez installé. Pour un agent que vous avez déjà, activez d'abord `skillauthoring__import` et `agentplugin__assign` dans ses paramètres.
- Ouvrez la barre latérale depuis son bord pour voir un nom à côté de chaque icône.

  ![La barre latérale avec un nom à côté de chaque icône](whats-new-sidebar-names.webp)

- Consultez dans cette fenêtre ce qui a changé après chaque mise à jour. Rouvrez-la à tout moment depuis le menu de votre compte.

### Amélioré

- Les commandes shell et les scripts n'accèdent désormais qu'aux compétences attribuées à leur agent. Si une commande utilisait une autre compétence, attribuez-la à l'agent.
- Les nouveaux chats démarrent avec le dernier mode d'approbation que vous avez choisi.
- Daily Memory, Dreaming et Night Shift ignorent une exécution lorsqu'il n'y a rien de nouveau.
- Les liens du chat, **Artefacts** et **Fichiers** ouvrent le même document dans l'espace de travail, avec ses images et ses aperçus PDF.
- Votre historique de notifications est désormais chiffré lorsque vous déverrouillez votre coffre-fort.
- La phrase d'activation par défaut de Live Voice est désormais "Hey Agent". Une phrase que vous avez enregistrée ne change pas.

### Corrigé

- Vous pouvez poursuivre un chat après être passé à un autre fournisseur de modèles.
- Les réponses continuent pendant que les outils de fichiers mettent à jour leur progression.
- Un enregistrement silencieux n'est plus envoyé à votre agent comme message.
- Les textes et liens longs passent à la ligne dans le chat, et la page Tâches s'adapte aux fenêtres plus petites.
