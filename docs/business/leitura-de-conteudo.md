# Como ler e editar conteúdo formatado no Querify

Abra uma tarefa ou um evento para ler a descrição. O Portal organiza o texto automaticamente, inclusive em registros antigos. No Q&A, a mesma leitura está disponível nos resumos de perguntas e espaços, no corpo das respostas, nas notas de contexto e nos metadados JSON das fontes. Você pode continuar escrevendo em texto simples.

## Confira antes de salvar

1. Abra o editor de uma tarefa e cole o exemplo fictício abaixo na descrição.
2. Abra **Pré-visualização**. Marque o segundo item, confira o progresso e veja o texto mudar de `[ ]` para `[x]`. Use **Desfazer** para voltar ao texto anterior.
3. Na tabela, ordene por **Pendências** e marque a caixa da linha **Portal**. A caixa muda na linha escolhida e a ordem original do texto é mantida.
4. Use **Mostrar original** para conferir a marcação e **Mostrar formatado** para voltar à leitura. Se estiver apenas testando, feche o editor sem salvar.

```text
## Revisão do projeto

Faltam dois testes antes da entrega.

- [x] Conferir requisitos
- [ ] Repetir os testes com falha

Responsável: Equipe Exemplo
Prioridade: Alta

Revisão prevista para 2026-04-15.

| Etapa | Pendências | Conferido |
| --- | ---: | :---: |
| Portal | 2 | [ ] |
| API | 0 | [x] |

## Resultados

[{"área":"Portal","falhas":2},{"área":"API","falhas":0}]

[Plano de revisão](https://example.com/revisao)
```

## Quando as mudanças são salvas

Na **tela de detalhes**, as alterações feitas nos controles do texto são salvas automaticamente. Isso vale para descrições de tarefas e eventos, resumos de perguntas e espaços, corpo de respostas e notas de contexto. Uma alteração em conteúdo público pode ficar visível assim que for salva. Se outra pessoa tiver alterado o mesmo texto, confira a versão atual antes de tentar de novo.

Na **pré-visualização do formulário**, os controles alteram o rascunho. Use **Salvar** no formulário para gravar o registro. Se você só quer experimentar, use essa opção e descarte o rascunho ao sair.

**Desfazer** recupera até 20 alterações recentes do mesmo campo enquanto ele permanece aberto. Na tela de detalhes, desfazer também salva uma alteração. Ao sair, trocar de espaço ou receber outra versão do texto, essa sequência é encerrada.

## Edite pelo texto formatado

Veja um [exemplo em português](../frontend/testing/formatted-text/editing.png) com dois itens concluídos e uma tabela ordenada por pendências. O botão **Salvar ordem** permite gravar a nova sequência.

| Quero… | O que fazer |
|---|---|
| Acompanhar uma lista | Marque ou desmarque cada caixa. A barra mostra quantos itens daquela lista estão prontos. Mesmo com 100%, concluir a tarefa ou o evento continua sendo uma ação separada. |
| Marcar uma célula | Em uma tabela Markdown, comece a célula de dados com `[ ]`, `[x]`, `[X]`, `☐` ou `☑`. Você pode acrescentar um rótulo, como em `[ ] Revisar`. Clique na caixa ou use Tab e a barra de espaço para marcar ou desmarcar. A mudança afeta só aquela célula, mesmo com filtro ou ordenação. |
| Mudar a ordem dos itens | Arraste pela alça ou use as setas ao lado do item. As sublistas acompanham o item principal. |
| Alterar um campo ou uma data | Use o lápis ao lado do valor ou selecione uma data como `2026-04-15`. Confirme com o botão de salvar ou cancele. Alterar uma data no texto mantém os prazos, a agenda e os lembretes do registro. |
| Comparar linhas | Use **Filtrar linhas**. Selecione o título da coluna para alternar entre ordem crescente, decrescente e original. Essas opções mudam apenas a visualização. |
| Manter a nova ordem | Limpe o filtro e escolha **Salvar ordem**. Isso reorganiza as linhas no texto. A posição da pergunta ou da resposta no Q&A permanece igual. |
| Editar uma tabela | Use o lápis ou clique duas vezes na célula. Para datas como `2026-04-15`, use o botão de calendário. Para inserir, escolha **Adicionar linha**. Para excluir, use a lixeira e confira a linha antes de confirmar. |

Os controles de edição aparecem quando é possível identificar o trecho original com segurança. Tabelas Markdown e tabelas CSV ou TSV reconhecidas podem ser editadas. Tabelas JSON e de largura fixa permitem ordenar e filtrar para consulta. Para alterar outros formatos, abra o editor de texto. Em telas pequenas, deslize a tabela para ver as demais colunas e ações.

Para o Portal continuar reconhecendo uma tabela CSV ou TSV, mantenha o cabeçalho e pelo menos duas linhas de dados. Em um bloco delimitado com três crases e identificado como `csv` ou `tsv`, basta uma linha de dados.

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

A formatação acontece no navegador, sem enviar o conteúdo a um serviço de IA. Abrir a prévia, alternar a visualização, filtrar, ordenar para consulta e copiar trechos não gravam alterações. O editor continua mostrando o texto de origem. Listas compactas e comparações de alterações podem mostrar texto simples.

O Portal mostra código sem executá-lo e não carrega imagens incorporadas. Confira o destino antes de abrir links externos. Um pedido escrito em uma descrição ou resposta não concede permissão para executar ações.
