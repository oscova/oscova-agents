### Nuevo

- Tu agente puede llamarte. Pídeselo o incluye la llamada en una tarea y luego contesta o rechaza en la tarjeta. Las llamadas requieren el plugin Live Voice. En un agente que ya tengas, activa antes `call__start` y `call__end` en su configuración.

  ![Una tarjeta que indica que el asistente está llamando, con Rechazar y Contestar](whats-new-voice-call.webp)

- Las tareas pueden comprobar si hay trabajo antes de ejecutarse. Añade una comprobación **Ejecutar solo si** y una tarea programada sin nada que hacer se omitirá antes de llamar a tu modelo. Así ahorras tokens.

  ![Una tarea con una comprobación Ejecutar solo si debajo de su programación](whats-new-run-only-if.webp)

- Oculta nombres y otros textos privados a tus agentes. Añádelos como **Palabras enmascaradas** en **Configuración > Cuentas y acceso > Privacidad**. Los agentes ven un sustituto cuando usan las herramientas de archivos de Oscova, y tus archivos conservan el texto real. Los mensajes de chat, los adjuntos y los comandos de shell no están cubiertos.
- Escribe `/permissions` para ver o cambiar las aprobaciones de herramientas de un chat, o `/resume` para volver a abrir un chat reciente. Ambos funcionan también en Discord, Telegram, los mensajes directos de Slack, Gmail y Outlook.

  ![Los comandos /permissions y /resume en el cuadro de mensaje](whats-new-chat-commands.webp)

- Instala un complemento de agente una sola vez y elige cuáles de tus agentes lo usan. Los operadores también pueden compartir un complemento con otros usuarios.
- Pide a un agente en el chat que importe una habilidad desde una carpeta o que use un complemento que ya tengas instalado. En un agente que ya tengas, activa antes `skillauthoring__import` y `agentplugin__assign` en su configuración.
- Abre la barra lateral desde su borde para ver un nombre junto a cada icono.

  ![La barra lateral con un nombre junto a cada icono](whats-new-sidebar-names.webp)

- Consulta en esta ventana qué ha cambiado después de cada actualización. Puedes volver a abrirla cuando quieras desde el menú de tu cuenta.

### Mejorado

- Los comandos de shell y los scripts ahora solo acceden a las habilidades asignadas a su agente. Si un comando dependía de otra habilidad, asígnala al agente.
- Los chats nuevos empiezan con el modo de aprobación que elegiste por última vez.
- Daily Memory, Dreaming y Night Shift omiten una ejecución cuando no hay nada nuevo.
- Los enlaces del chat, **Artefactos** y **Archivos** abren el mismo documento en el espacio de trabajo, con sus imágenes y vistas previas de PDF.
- Tu historial de notificaciones ahora se cifra cuando desbloqueas tu bóveda.
- La frase de activación predeterminada de Live Voice ahora es "Hey Agent". Si guardaste otra frase, no cambia.

### Corregido

- Puedes continuar un chat después de cambiar a otro proveedor de modelos.
- Las respuestas continúan mientras las herramientas de archivos actualizan su progreso.
- Una grabación en silencio ya no se envía a tu agente como mensaje.
- Los textos y enlaces largos se ajustan dentro del chat, y la página Tareas cabe en ventanas más pequeñas.
