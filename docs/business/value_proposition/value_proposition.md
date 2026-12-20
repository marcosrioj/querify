# Proposta de valor

O Querify reúne o conhecimento de um espaço de trabalho e a agenda de cada pessoa. A equipe mantém as respostas no QnA. Cada usuário organiza tarefas e compromissos no Planning e escolhe se quer conectar seu e-mail.

## Responsabilidades dos módulos

| Módulo | Dados e decisões |
|---|---|
| Tenant | Identidade, usuários, vínculo com o espaço, permissões, planos, cobrança, notificações do sistema e roteamento de dados. |
| QnA | Espaços de conhecimento, perguntas, respostas, fontes, tags, publicação, busca e sinais de utilidade. |
| Planning | Listas, tarefas, subtarefas, prazos, agenda, recorrências, conclusão por ocorrência, histórico e notas. |
| Integrações | Conexões pessoais do Gmail e da OpenAI, escolha do modelo e classificação das mensagens recebidas. |

O mesmo identificador de tenant acompanha os fluxos. Duas pessoas do mesmo espaço mantêm agendas e credenciais independentes. A troca de espaço muda o contexto de acesso. A cópia explícita de uma conexão exige vínculo ativo com a origem e o destino e usa apenas as credenciais do próprio usuário.

O SMTP da instalação é exclusivo para avisos do Querify, como os lembretes solicitados no Planning. O sistema envia cada lembrete para o endereço cadastrado na conta da pessoa que criou o evento. Para enviar mensagens pessoais, responder ou encaminhar e-mails, o usuário conecta o próprio Gmail no espaço selecionado.

## Fluxos

1. A equipe registra uma pergunta no QnA, associa fontes e mantém as permissões de leitura e publicação.
2. O usuário cria uma tarefa sem data na caixa de entrada ou escolhe uma lista. A visão diária considera a primeira data entre agendamento e prazo. Bloquear um horário cria um compromisso independente.
3. A agenda funciona sem conta Google. O usuário pode alterar, concluir, reabrir ou excluir uma ocorrência. O histórico continua disponível depois da exclusão.
4. Com a classificação habilitada, uma solicitação concreta por e-mail pode virar tarefa. Um compromisso confirmado pode virar evento. Mensagens incertas ficam sem ação. A origem acompanha a criação.
5. Um cliente MCP autorizado consulta o QnA e a agenda do usuário. O acesso depende da conta, do espaço, dos escopos concedidos e da configuração de escrita do servidor.

As integrações são opcionais. A remoção de acesso a um espaço interrompe o uso de sua agenda e de suas conexões. A classificação não precisa de consultas periódicas à caixa de entrada.
