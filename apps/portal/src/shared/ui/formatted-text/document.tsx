import { Fragment, type ReactNode } from "react";
import type { MarkedToken, Token, Tokens } from "marked";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { blockSource, fieldRows, tableData } from "./analysis";
import { parseJson } from "./json";
import { JsonBlock } from "./json-view";
import { CopyText, ReaderTable } from "./controls";
import { LinkedText, TextLink } from "./linked-text";
import { linkTarget } from "./links";

// Render only the elements below. No HTML parser, embedded resources or
// attributes from the input. Each render has its own source cursor.
export function DocumentBody({
  tokens,
  text,
}: {
  tokens: Token[];
  text: string;
}) {
  const { t } = usePortalI18n();
  const source = blockSource(text);
  function codeBlock({ text, lang, raw }: Tokens.Code) {
    const value = source(raw, text);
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

  function paragraph({ tokens }: Tokens.Paragraph) {
    const fields = fieldRows(tokens);
    if (fields)
      return (
        <dl className="reader-fields">
          {fields.map(({ name, tokens }, index) => (
            <div key={index}>
              <dt>{name}</dt>
              <dd>{prose(tokens)}</dd>
            </div>
          ))}
        </dl>
      );

    return prose(tokens);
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

  function renderTokens(tokens: Token[], inLink = false): ReactNode {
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
        const items = renderTokens(token.items);
        return token.ordered ? (
          <ol start={Number(token.start)}>{items}</ol>
        ) : (
          <ul>{items}</ul>
        );
      }
      case "list_item":
        return (
          <li dir="auto" className={token.task ? "reader-check" : undefined}>
            {renderTokens(token.tokens)}
          </li>
        );
      case "checkbox":
        return (
          <input
            type="checkbox"
            checked={token.checked}
            disabled
            aria-label={t(token.checked ? "Completed" : "Incomplete")}
          />
        );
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
      case "table":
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
              rows={[token.header, ...token.rows].map((row) =>
                row.map((cell) => renderTokens(cell.tokens)),
              )}
              align={token.align}
            />
          </div>
        );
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
        return inLink ? token.text : <LinkedText text={token.text} />;
      case "escape":
        return token.text;
      default:
        // HTML, images and unsupported syntax stay inert. Never insert markup.
        return token.raw;
    }
  }

  return renderTokens(tokens);
}
