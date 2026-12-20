# Como ler descrições e respostas no Querify

Abra uma tarefa ou um evento para ler a descrição. O Portal organiza o texto automaticamente, inclusive em registros antigos. No Q&A, a mesma leitura está disponível nos resumos de perguntas e espaços, no corpo das respostas, nas notas de contexto e nos metadados JSON das fontes. Você pode continuar escrevendo em texto simples.

## Confira antes de salvar

1. Abra o editor de uma tarefa e cole o exemplo fictício abaixo na descrição.
2. Abra **Pré-visualização**. Observe os itens concluídos, os campos da revisão e os resultados. Altere uma linha no editor e confira a prévia.
3. Use **Mostrar original** para conferir a marcação e **Mostrar formatado** para voltar à leitura. Se estiver apenas testando, feche o editor sem salvar.

```text
## Revisão do projeto

Faltam dois testes antes da entrega.

- [x] Conferir requisitos
- [ ] Repetir os testes com falha

Responsável: Equipe Exemplo
Prioridade: Alta

## Resultados

[{"área":"Portal","falhas":2},{"área":"API","falhas":0}]

[Plano de revisão](https://example.com/revisao)
```

As caixas da lista são apenas para leitura. Para marcar um item do texto, troque `[ ]` por `[x]` no editor. Para concluir a tarefa, use a ação de conclusão da própria tarefa.

## Explore e copie

| Quero… | O que fazer |
|---|---|
| Ler um texto longo | Use **Mostrar mais** e **Mostrar menos**. O texto original muito extenso também tem setas para mudar de página. Em telas pequenas, role a tabela ou o bloco de código para os lados. |
| Copiar a descrição inteira | Use **Copiar original** na barra do texto. Em textos simples e curtos, selecione e copie diretamente. |
| Comparar os resultados do exemplo | No bloco JSON, escolha **Tabela**. Use **Árvore** para voltar e abra ou recolha cada grupo. As setas percorrem os grupos com muitos itens. |
| Copiar só o JSON | No bloco, escolha **Copiar original** para manter os espaços e as quebras recebidas ou **Copiar formatado** para organizar os recuos. Ambas as opções mantêm a ordem, as chaves repetidas e os algarismos, inclusive os zeros de `1.2300`. |
| Reutilizar um trecho | Use **Copiar código** ou **Copiar dados** no próprio bloco. Se o navegador bloquear a cópia, copie manualmente o trecho selecionado. |

A opção **Tabela** aparece em listas JSON de objetos com os mesmos campos e valores simples, sem chaves repetidas. Se houver objetos dentro de outros objetos, explore os níveis pela árvore. Para conferir o que chegou ao Portal, consulte o original.

## Como organizar o conteúdo

- **Explicações e instruções.** Use parágrafos curtos. O Portal reconhece títulos em Markdown, negrito, itálico, texto riscado, citações, listas numeradas, marcadores, links, tabelas e código. Uma linha em branco ajuda a separar as seções.
- **Campos e tabelas.** Agrupe duas ou mais linhas como `Equipe: Exemplo` e `Prioridade=Alta`. Para comparar registros, inclua um cabeçalho e mantenha o mesmo número de colunas. O Portal reconhece tabelas alinhadas, dados separados por vírgula (CSV) ou por tabulação (TSV) quando a estrutura está clara. Se houver ambiguidade, delimite o trecho com três crases em cada ponta e escreva `csv` ou `tsv` após as crases de abertura.
- **Dados técnicos.** Combine explicações com objetos ou listas JSON completos. Você pode incluir vários blocos no mesmo texto. YAML e XML aparecem como código quando identificados. Se o JSON estiver incompleto ou o conteúdo exceder os limites de leitura, o Portal mantém o texto disponível.
- **Referências e contatos.** O Portal reconhece links HTTP e HTTPS, endereços com `www.`, e-mails e telefones internacionais com `+`. Use o caminho de uma tarefa, evento, pergunta ou resposta copiado do Portal para criar uma referência interna. Datas como `2026-04-15`, horários como `14:30`, valores como `R$ 25,00` e identificadores completos podem receber destaque.

## O que muda ao ler

A formatação acontece no navegador, sem enviar o conteúdo a um serviço de IA. Abrir a prévia, alternar a visualização e copiar trechos não gravam alterações. O editor continua mostrando o texto de origem. As regras de salvamento, pesquisa, histórico e acesso de cada espaço de trabalho permanecem as mesmas. Listas compactas e comparações de alterações podem mostrar texto simples.

O Portal mostra código sem executá-lo e não carrega imagens incorporadas. Confira o destino antes de abrir links externos. Um pedido escrito em uma descrição ou resposta não concede permissão para executar ações.
