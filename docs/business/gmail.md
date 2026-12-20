# Como conectar o Gmail ao Querify

Escolha o espaço de trabalho e abra **Integrações → Gmail**. Cada pessoa salva suas próprias configurações em cada espaço. O Portal configura a conexão. Para ler e enviar mensagens, use um cliente MCP autorizado no mesmo espaço. A entrega de avisos do Gmail ao servidor e a classificação por IA são opcionais.

| Quero… | Etapas |
|---|---|
| Conectar minha caixa de e-mail | 1 e 2 |
| Avisar o servidor do Querify quando chegar uma mensagem | 1 a 4 |
| Criar tarefas e eventos com base nas mensagens | 1 a 5 |

## 1. Crie seu cliente do Google

1. No Querify, em **Google OAuth**, copie a **URI de redirecionamento**. O Google usará esse endereço para trazer você de volta ao Portal depois da autorização.
2. Se só você vai usar sua conta Google, abra o [assistente de uso pessoal](https://console.cloud.google.com/auth/overview/personal) com a conta do Gmail que deseja conectar. O [modo pessoal](https://support.google.com/cloud/answer/15544987?hl=pt-BR) vincula o projeto ao criador de forma permanente. Para usar um projeto existente, veja a alternativa abaixo.
3. Escolha **Aplicativo da Web**. Em **URIs de redirecionamento autorizados**, cole a URI copiada no primeiro passo, sem mudar a porta, o caminho ou a barra final. Conclua a criação.
4. Copie o **ID do cliente** e a **chave secreta do cliente**. [O Google exibe a chave completa apenas na criação](https://support.google.com/cloud/answer/15549257?hl=pt-BR). Guarde-a em um gerenciador de segredos e nunca a envie por e-mail ou em capturas de tela.
5. Confira o projeto selecionado no Google Cloud e [ative a API do Gmail](https://console.cloud.google.com/apis/library/gmail.googleapis.com).

**Já tem um projeto?** Na [plataforma de autenticação do Google](https://developers.google.com/workspace/guides/configure-oauth-consent?hl=pt-br), configure o consentimento e o público. Se o app for externo e estiver em teste, adicione a conta do Gmail aos usuários de teste. Em **Acesso a dados**, confira os [escopos do Gmail](https://developers.google.com/workspace/gmail/api/auth/scopes?hl=pt-br). Em **Clientes → Criar cliente**, siga os passos 3 a 5. Se for usar um agente de IA via MCP, consulte as [orientações do Google para clientes de agentes](https://support.google.com/cloud/answer/15549257?hl=pt-BR).

## 2. Autorize sua caixa de e-mail

1. Volte a **Integrações → Gmail** no espaço escolhido. Preencha **ID do cliente** e **Chave secreta do cliente**. Use a chave do cliente OAuth, nunca a senha da sua conta Google.
2. Deixe **URL da API pública** em branco se não quiser notificações. Se já souber o endereço, preencha conforme a etapa 3. Clique em **Salvar**.
3. Clique em **Entrar · Google** e escolha a conta. Autorize a leitura (`gmail.readonly`) e o envio (`gmail.send`). Para gerenciar rascunhos e marcadores ou mover mensagens para a lixeira, autorize também `gmail.modify`.
4. Termine na mesma aba e no mesmo espaço em até dez minutos. Confira o status **Conectado** e o endereço de e-mail.

Se você só precisa de acesso à caixa de e-mail, a configuração do Gmail termina aqui. No [cliente MCP](../integrations/mcp-server.md), a leitura exige a permissão `mail:read`. Para enviar, o cliente precisa de `mail:send` e o administrador deve habilitar as ferramentas de escrita no servidor MCP (`McpServer__EnableWriteTools=true`).

**Já usava o Gmail no Querify?** O ID anterior pode aparecer preenchido. Se o cliente for seu, informe a chave correspondente e salve para retomar a conexão. Se ele pertencia à instalação, crie seu próprio cliente, substitua o ID e entre de novo. Para receber notificações, confira os dois endereços no Pub/Sub, salve a assinatura no Querify e teste a entrega.

## 3. Obtenha sua URL de notificações

O Gmail usa essas notificações para avisar o servidor de que a caixa mudou. Elas não geram alertas pessoais no Portal. Com a classificação desligada, o Querify apenas atualiza o ponto até onde acompanhou as mudanças da caixa.

Peça ao responsável pela instalação a URL base HTTPS da **API pública do Tenant**. Use um domínio acessível pela internet com certificado válido. Endereços IP e `localhost` não são aceitos nesse campo. No Querify, informe essa base em **URL da API pública** e salve. Deixe o campo da chave secreta em branco para manter a que já está salva com o mesmo ID de cliente.

| Campo | Exemplo ilustrativo | Onde usar |
|---|---|---|
| URI de redirecionamento | `https://portal.example.org/app/integrations/gmail` | Cliente OAuth do Google |
| URL da API pública | `https://public.example.org` | Formulário Google OAuth do Querify |
| Endpoint de push | `https://public.example.org/api/integrations/mail/push/{tenantId}/{id}` | Endpoint e público OIDC da assinatura Pub/Sub |

Inclua na base o prefixo do gateway, se houver. Deixe de fora a rota de push, credenciais, parâmetros e fragmentos. O Querify acrescenta o ID do espaço de trabalho (`tenantId`) e o ID do seu perfil de e-mail (`id`). Assim, duas pessoas no mesmo espaço recebem URLs diferentes. **Copie o Endpoint de push completo** gerado pelo Querify. Não preencha os IDs manualmente.

## 4. Configure o Google Cloud Pub/Sub e teste a entrega

1. No [mesmo projeto do cliente OAuth](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users/watch?hl=pt-br), ative a API Cloud Pub/Sub. Em **Pub/Sub → Tópicos**, crie um tópico, por exemplo `gmail-entrada`.
2. Nas permissões do tópico, conceda o papel **Publicador do Pub/Sub** a `gmail-api-push@system.gserviceaccount.com`. Essa é a [conta usada pelo Gmail para publicar avisos](https://developers.google.com/workspace/gmail/api/guides/push?hl=pt-br).
3. Em **IAM e administrador → Contas de serviço**, crie uma conta dedicada à entrega, por exemplo `querify-push`. Guarde o e-mail dessa conta para usar na assinatura e no Querify. Você não precisa baixar uma chave dessa conta.
4. Em **Pub/Sub → Assinaturas**, crie uma [assinatura push autenticada](https://docs.cloud.google.com/pubsub/docs/authenticate-push-subscriptions?hl=pt-br) para o tópico. Selecione **Push**, ative a autenticação, escolha a conta criada no passo 3 e mantenha a mensagem no envelope JSON padrão. Cole a mesma URL do **Endpoint de push** nos dois campos do Google, **URL do endpoint** e **Público** (`audience` do OIDC).
5. No Querify, preencha os três campos com os valores reais do seu projeto. Veja como fica para o projeto fictício `meu-projeto`.

   | Campo | Exemplo |
   |---|---|
   | Tópico | `projects/meu-projeto/topics/gmail-entrada` |
   | Assinatura | `projects/meu-projeto/subscriptions/gmail-espaco-a` |
   | Conta de serviço | `querify-push@meu-projeto.iam.gserviceaccount.com` |

6. Escolha a lista e o fuso horário. Deixe **Classificar e-mails recebidos** desligado no teste. Clique em **Salvar** e depois em **Escutar** ou **Renovar**.
7. Em **Notificações**, confira **Última notificação push verificada**. **Ativo** indica que o Gmail aceitou o pedido. **Verificado** confirma que o Querify recebeu uma notificação assinada neste destino. Se continuar **Pendente**, envie uma mensagem de outra conta e clique em **Atualizar**.

O [monitoramento do Gmail expira](https://developers.google.com/workspace/gmail/api/guides/push?hl=pt-br). O Querify tenta renová-lo quando processa novas mensagens nos últimos três dias de vigência. Se a caixa estiver sem atividade, clique em **Renovar** antes da data indicada em **Vigente até**.

## 5. Ative a classificação se quiser

Em **Integrações → OpenAI**, conecte e ative um provedor no mesmo espaço. Se usar o ChatGPT local, peça ao administrador para conferir a [configuração nas duas APIs](../integrations/gmail-openai.md#first-installation) antes de continuar. Volte ao Gmail, habilite **Classificar e-mails recebidos** e salve. A classificação compartilha partes das novas mensagens elegíveis com a OpenAI e pode gerar cobranças. As mensagens recebidas e processadas com a opção desligada não são reclassificadas. Se a classificação falhar, confira a mensagem no Gmail. O Querify não repete a tentativa automaticamente.

## Como resolver problemas

| Situação | O que fazer |
|---|---|
| O Google mostra `redirect_uri_mismatch` | Copie novamente a URI de redirecionamento do Portal e confira o cliente OAuth escolhido. A [correspondência precisa ser exata](https://developers.google.com/identity/protocols/oauth2/web-server?hl=pt-br). |
| O acesso expira mesmo com o monitoramento ativo | Em apps externos em teste, o Google [expira a autorização desses escopos após sete dias](https://developers.google.com/identity/protocols/oauth2?hl=pt-br#expiration). Entre de novo com o Google. |
| Não consigo criar uma assinatura autenticada | Peça ao administrador para conferir as [permissões do Pub/Sub](https://docs.cloud.google.com/pubsub/docs/authenticate-push-subscriptions?hl=pt-br). Quem configura a assinatura precisa de `iam.serviceAccounts.actAs` na conta de entrega. O agente `service-NÚMERO_DO_PROJETO@gcp-sa-pubsub.iam.gserviceaccount.com` precisa de `iam.serviceAccounts.getOpenIdToken` nessa conta. |
| A entrega continua pendente | Confira se o endpoint e o público coincidem, se a assinatura usa a conta de entrega e se o tópico permite publicação pelo Gmail. O gateway deve encaminhar o POST à API pública do Tenant com os IDs e o cabeçalho `Authorization`. [Instruções para o administrador](../integrations/gmail-openai.md#changing-destinations-and-diagnosing-pending-delivery). |
| Quero usar a mesma caixa em outro espaço | Configure seu cliente nesse espaço. Com o mesmo ID, use **Copiar conexão**. Com outro ID, entre pelo Google. Para notificações, use o mesmo tópico e uma assinatura exclusiva por destino. A classificação em dois espaços pode gerar duas cobranças. |
| Mudei a URL da API pública, o cliente ou a conta | Confira o e-mail conectado, copie o novo endpoint para os dois campos da assinatura, salve novamente os dados do Pub/Sub no Querify e teste a entrega. Trocar o ID do cliente exige a nova chave e uma nova autorização. |
| Quero encerrar a integração | Clique em **Parar** antes de **Desconectar**. Desconectar mantém o cliente Google e a URL base, mas troca o endpoint e apaga os dados locais da conexão e das notificações. **Remover configurações** também apaga o cliente e a URL base. Revogar o acesso na conta Google pode afetar outros espaços. |
