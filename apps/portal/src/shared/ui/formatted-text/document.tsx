import { Fragment, useMemo, type ReactNode } from "react";
import type { MarkedToken, Token, Tokens, TokensList } from "marked";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { blockSource, fieldRows, tableCheckbox, tableData } from "./analysis";
import { parseJson } from "./json";
import { JsonBlock } from "./json-view";
import { CopyText, ReaderTable } from "./controls";
import { LinkedText, TextLink } from "./linked-text";
import { linkTarget } from "./links";
import type { ReaderEdit } from "./editing";
import {
  indexDocument,
  itemCheckbox,
  moveItem,
  replaceSpan,
  type Span,
} from "./document-edits";
import { DocumentList } from "./document-list";
import { EditableText, InlineEdit } from "./inline-edit";

// Render only the elements below. No HTML parser, embedded resources or
// attributes from the input. Each render has its own source cursor.
export function DocumentBody({
  tokens,
  text,
  edit,
}: {
  tokens: TokensList;
  text: string;
  edit?: ReaderEdit;
}) {
  const { t } = usePortalI18n();
  const source = blockSource(text);
  const labels = new Map<Token, string>();
  const editable = !!edit;
  const index = useMemo(
    () => (editable ? indexDocument(text, tokens) : undefined),
    [text, tokens, editable],
  );
  function editAt(span?: Span): ReaderEdit | undefined {
    if (!span || !edit) return;
    return {
      pending: edit.pending,
      change: (value) => edit.change(replaceSpan(text, span, value)),
    };
  }

  function tableSource(token: Token) {
    return edit && tokens.includes(token)
      ? { text, tokens, token, edit }
      : undefined;
  }

  function codeBlock(token: Tokens.Code) {
    const { lang, raw } = token;
    const value = source(raw, token.text);
    const language = lang?.split(/\s/)[0].toLowerCase();
    if ((!language || language === "json") && parseJson(value))
      return <JsonBlock raw={value} />;
    const data =
      language &&
      tableData(
        value.replace(/\r\n?/g, "\n"),
        language === "data" ? undefined : language,
      );
    const label =
      language && /^[a-z0-9_+#.-]{1,32}$/.test(language)
        ? ["xml", "yaml", "yml", "json", "csv", "tsv"].includes(language)
          ? language.toUpperCase()
          : language
        : t("Code block");
    return (
      <div className="reader-block">
        <div className="reader-tools">
          <span>
            {data ? (data.label === "Table" ? t("Table") : data.label) : label}
          </span>
          <CopyText value={value} label={data ? "Copy data" : "Copy code"} />
        </div>
        {data ? (
          <ReaderTable
            values={data.rows}
            source={tableSource(token)}
            rows={data.rows.map((row) =>
              row.map((cell) => <LinkedText text={cell} />),
            )}
          />
        ) : (
          <pre dir="ltr" tabIndex={0} aria-label={t("Code block")}>
            <code>{value}</code>
          </pre>
        )}
      </div>
    );
  }

  function paragraph(token: Tokens.Paragraph) {
    const fields = index?.fields.get(token) ?? fieldRows(token.tokens);
    if (fields)
      return (
        <dl className="reader-fields">
          {fields.map((row, i) => {
            const span = index?.values.get(row);
            const field = editAt(span);
            const content = prose(row.tokens);
            return (
              <div key={i}>
                <dt>{row.name}</dt>
                <dd>
                  {span && field ? (
                    <InlineEdit
                      key={span.start + ":" + text.slice(span.start, span.end)}
                      edit={field}
                      field={row.name}
                      value={text.slice(span.start, span.end)}
                    >
                      {content}
                    </InlineEdit>
                  ) : (
                    content
                  )}
                </dd>
              </div>
            );
          })}
        </dl>
      );

    return prose(token.tokens);
  }

  // A JSON panel between two pieces of prose must sit outside both paragraphs.
  function prose(tokens: Token[]) {
    const blocks: ReactNode[] = [];
    let start = 0;
    function addParagraph(end: number) {
      const part = tokens.slice(start, end);
      if (part[0]?.type === "br") part.shift();
      if (part.at(-1)?.type === "br") part.pop();
      if (part.length) blocks.push(<p key={start}>{renderTokens(part)}</p>);
    }
    for (const [index, token] of tokens.entries()) {
      if (token.type !== "json") continue;
      addParagraph(index);
      blocks.push(<JsonBlock key={index} raw={source(token.raw, token.raw)} />);
      start = index + 1;
    }
    addParagraph(tokens.length);
    return blocks;
  }

  type ReadingToken = MarkedToken | { type: "json"; raw: string };

  function renderTokens(tokens: Token[], inLink = false): ReactNode[] {
    return tokens.map((token, index) => (
      <Fragment key={index}>
        {renderToken(token as ReadingToken, inLink)}
      </Fragment>
    ));
  }

  function renderToken(token: ReadingToken, inLink: boolean): ReactNode {
    switch (token.type) {
      case "space":
        return null;
      case "def":
        return null;
      case "html":
        return token.block ? <p>{token.raw}</p> : token.raw;
      case "heading": {
        const Heading = (["h1", "h2", "h3", "h4", "h5", "h6"] as const)[
          token.depth - 1
        ];
        return <Heading>{renderTokens(token.tokens)}</Heading>;
      }
      case "paragraph":
        return paragraph(token);
      case "blockquote":
        return <blockquote>{renderTokens(token.tokens)}</blockquote>;
      case "hr":
        return <hr />;
      case "br":
        return <br />;
      case "list": {
        const rows = index?.lists.get(token);
        return (
          <DocumentList
            list={token}
            edit={edit}
            move={
              rows && edit
                ? (from, to) => edit.change(moveItem(text, rows, from, to))
                : undefined
            }
          >
            {token.items.map((item) => {
              const box = itemCheckbox(item);
              if (box) labels.set(box, item.text.split("\n", 1)[0].trim());
              return renderTokens(item.tokens);
            })}
          </DocumentList>
        );
      }
      case "checkbox": {
        const at = index?.markers.get(token);
        return (
          <input
            type="checkbox"
            checked={token.checked}
            disabled={at === undefined || edit?.pending}
            onChange={() => {
              if (edit && at !== undefined)
                edit.change(
                  text.slice(0, at) +
                    (token.checked ? " " : "x") +
                    text.slice(at + 1),
                );
            }}
            aria-label={[
              t(token.checked ? "Completed" : "Incomplete"),
              labels.get(token),
            ]
              .filter(Boolean)
              .join(" · ")}
          />
        );
      }
      case "code":
        return codeBlock(token);
      case "json":
        return <code>{token.raw}</code>;
      case "codespan":
        return <code>{token.text}</code>;
      case "strong":
        return <strong>{renderTokens(token.tokens, inLink)}</strong>;
      case "em":
        return <em>{renderTokens(token.tokens, inLink)}</em>;
      case "del":
        return <del>{renderTokens(token.tokens, inLink)}</del>;
      case "table": {
        const cells = [token.header, ...token.rows];
        return (
          <div className="reader-block">
            <div className="reader-tools">
              <span>{t("Table")}</span>
              <CopyText
                value={source(token.raw, token.raw)}
                label="Copy data"
              />
            </div>
            <ReaderTable
              values={cells.map((row) => row.map((cell) => cell.text))}
              source={tableSource(token)}
              renderCell={(row, column, toggle) => {
                const cell = cells[row][column];
                const box = tableCheckbox(cell);
                if (!box) return renderTokens(cell.tokens);
                const change =
                  box.next === "x" && tokens.links.x ? undefined : toggle;
                const rowLabel = cells[row].find(
                  (other) =>
                    other !== cell && other.text && !tableCheckbox(other),
                );
                const label = [
                  t(box.checked ? "Completed" : "Incomplete"),
                  token.header[column].text,
                  rowLabel?.text,
                  box.label,
                ]
                  .filter(Boolean)
                  .join(" · ");
                return (
                  <span className="reader-check">
                    <input
                      type="checkbox"
                      checked={box.checked}
                      disabled={!change}
                      onChange={change}
                      aria-label={label}
                    />
                    {renderTokens(box.tokens)}
                  </span>
                );
              }}
              align={token.align}
            />
          </div>
        );
      }
      case "link": {
        const target = !inLink && linkTarget(token.href);
        return target ? (
          <TextLink target={target}>
            {renderTokens(token.tokens, true)}
          </TextLink>
        ) : (
          token.raw
        );
      }
      case "text":
        if (token.tokens?.some((item) => item.type === "json"))
          return prose(token.tokens);
        if (token.tokens) return renderTokens(token.tokens, inLink);
        return inLink ? (
          token.text
        ) : (
          <EditableText
            key={index?.values.get(token)?.start}
            text={token.text}
            edit={editAt(index?.values.get(token))}
          />
        );
      case "escape":
        return token.text;
      default:
        // HTML, images and unsupported syntax stay inert. Never insert markup.
        return token.raw;
    }
  }

  return renderTokens(tokens);
}
