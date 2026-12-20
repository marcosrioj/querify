import fs from "node:fs";
import path from "node:path";
import ts from "typescript";

const localeDirectory = path.resolve("src/shared/lib/i18n/locales");
const localeFiles = fs
  .readdirSync(localeDirectory)
  .filter((file) => file.endsWith(".json"))
  .sort();
const defaultLocale = "en-US.json";
const defaultMessages = JSON.parse(
  fs.readFileSync(path.join(localeDirectory, defaultLocale), "utf8"),
);
const defaultKeys = Object.keys(defaultMessages);
const defaultKeySet = new Set(defaultKeys);
const failures = [];
const untranslated = new Set(
  defaultKeys.filter(
    (key) =>
      key
        .replace(/\{\w+\}/g, "")
        .split(/\s+/)
        .filter((word) => /[a-z]/i.test(word)).length >= 4,
  ),
);

function placeholders(value) {
  return [...value.matchAll(/\{\w+\}/g)].map((match) => match[0]).sort();
}

for (const file of localeFiles) {
  const messages = JSON.parse(
    fs.readFileSync(path.join(localeDirectory, file), "utf8"),
  );
  const keys = Object.keys(messages);
  const keySet = new Set(keys);
  const missing = defaultKeys.filter((key) => !keySet.has(key));
  const extra = keys.filter((key) => !defaultKeySet.has(key));

  if (missing.length) {
    failures.push(`${file} is missing: ${missing.join(", ")}`);
  }
  if (extra.length) {
    failures.push(`${file} has extra keys: ${extra.join(", ")}`);
  }

  for (const key of defaultKeys) {
    const value = messages[key];
    if (value !== defaultMessages[key]) untranslated.delete(key);
    if (typeof value !== "string" || !value.trim()) {
      failures.push(`${file} has an empty or non-string value for: ${key}`);
      continue;
    }

    const expectedPlaceholders = placeholders(key);
    const actualPlaceholders = placeholders(value);
    if (expectedPlaceholders.join("|") !== actualPlaceholders.join("|")) {
      failures.push(
        `${file} has mismatched placeholders for: ${key} (expected ${expectedPlaceholders.join(", ") || "none"}; received ${actualPlaceholders.join(", ") || "none"})`,
      );
    }
  }
}

for (const key of untranslated) {
  failures.push(`All catalogs repeat the English phrase: ${key}`);
}

// Match the literal and interpolated forms supported by i18n-core.ts.
const patterns = defaultKeys
  .filter((key) => placeholders(key).length)
  .map((key) => {
    const parts = key
      .split(/\{\w+\}/)
      .map((part) => part.replace(/[.*+?^${}()|[\]\\]/g, "\\$&"));
    return new RegExp(`^${parts.join(".+?")}$`);
  });
for (const name of fs.readdirSync("src", { recursive: true })) {
  if (!/\.tsx?$/.test(name)) continue;
  const file = path.join("src", name);
  const source = ts.createSourceFile(
    file,
    fs.readFileSync(file, "utf8"),
    ts.ScriptTarget.Latest,
  );
  function visit(node) {
    if (
      ts.isCallExpression(node) &&
      ts.isIdentifier(node.expression) &&
      ["t", "translateText"].includes(node.expression.text)
    ) {
      const key = node.arguments[0];
      if (
        key &&
        ts.isStringLiteralLike(key) &&
        !defaultKeySet.has(key.text) &&
        !patterns.some((pattern) => pattern.test(key.text))
      ) {
        const { line } = source.getLineAndCharacterOfPosition(
          key.getStart(source),
        );
        failures.push(`${file}:${line + 1} missing English key: ${key.text}`);
      }
    }
    ts.forEachChild(node, visit);
  }
  visit(source);
}

if (failures.length) {
  console.error(failures.join("\n"));
  process.exitCode = 1;
} else {
  console.log(
    `${localeFiles.length} locale catalogs share ${defaultKeys.length} valid keys.`,
  );
}
