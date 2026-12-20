# Estratégia de IA

Consulte a [proposta de valor](value_proposition.md) para os limites de cada módulo.

## Classificação de mensagens

Cada usuário escolhe ChatGPT ou OpenAI Platform por espaço de trabalho. Os dois fazem a mesma classificação. Conectar ou copiar credenciais preserva a escolha. Em caso de falha, o Querify mantém o provedor escolhido. O Gmail fornece as mensagens novas. A classificação avalia a solicitação atual e ignora conteúdo sem ação. Planning valida e salva cada tarefa ou compromisso. O identificador externo evita repetir a criação quando a entrega é reenviada.

Cada pessoa configura seu cliente OAuth do Google e, se quiser notificações, a URL pública da API em cada espaço de trabalho. O Querify gera um endereço de entrega exclusivo com o ID do espaço e o ID do perfil de e-mail. Ao usar a mesma caixa em vários espaços, mantenha o tópico e crie uma assinatura por destino. A classificação em mais de um espaço pode gerar cobranças separadas. [Consulte como configurar e testar a entrega](../gmail.md).

## Propostas para o QnA

As propostas a seguir orientam o trabalho futuro. A classificação de e-mails funciona de forma independente.

### QnA

Objetivo: transformar fonte e interacao recorrente em conhecimento confiavel.

Capacidades de IA:

- Gerar perguntas e respostas em rascunho a partir de fontes, uploads, URLs, documentos e
  transcricoes.
- Detectar duplicidade sem persistir "duplicidade" como estado canonico: o processo de criacao
  sugere merge, link ou nova pergunta.
- Sugerir tags, espaco, idioma, visibilidade e audiencia.
- Criar resumo, resposta curta, resposta longa, variantes por canal e referencias.
- Validar se uma resposta esta suportada pelas fontes citadas.
- Sugerir atualizacao quando uma fonte muda ou fica obsoleta.
- Traduzir/adaptar resposta por mercado sem perder origem e versao.

Requisitos de estado:

- `SourceChunk` ou equivalente para chunks indexaveis derivados de `Source`.
- Embeddings por chunk, com modelo, dimensao, checksum e data de geracao.
- Metadata de geracao em perguntas/respostas: modelo, prompt version, confidence score, evidencias
  e run id.
- Status editorial sempre iniciando como `Draft` e `Internal` para conteudo gerado por IA.
- Activity para feedback, utilidade, erro reportado e resultado de revisao.

MVP recomendado:

1. `Querify.QnA.Portal.Business.Search` para busca hibrida em perguntas, respostas e fontes.
2. Pipeline Source -> chunks -> embeddings -> retrieval.
3. `GenerateQnAFromSourceCommand` criando perguntas/respostas como draft.
4. Tela de revisao humana com fonte, trechos usados e score.
5. Dataset de avaliacao com perguntas reais e respostas esperadas.
