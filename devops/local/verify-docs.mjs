// Run from any directory with Node. No package installation is required.
import { existsSync, readFileSync, readdirSync } from "node:fs";
import { dirname, join, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { isDeepStrictEqual } from "node:util";

const root = fileURLToPath(new URL("../../", import.meta.url));
const read = (file) => readFileSync(join(root, file), "utf8");
const problems = [];
const index = join("docs", "README.md");
const guides = new Map();
let links = 0;
let anchors = 0;

// Repository guides use inline links, ATX headings and fenced code examples.
function parseGuide(file) {
  const headings = new Set();
  const references = [];
  let fence;
  for (const [i, line] of read(file).split(/\r?\n/).entries()) {
    const marker = line.match(/^\s*(`{3,}|~{3,})/)?.[1];
    if (fence) {
      if (marker?.startsWith(fence)) fence = undefined;
      continue;
    }
    if (marker) {
      fence = marker;
      continue;
    }
    const title = line.match(/^#{1,6}\s+(.+)/)?.[1];
    if (title) {
      const base = title
        .trim()
        .toLowerCase()
        .replace(/[^\p{L}\p{N}_ -]/gu, "")
        .replaceAll(" ", "-");
      let slug = base;
      for (let n = 1; headings.has(slug); n++) slug = base + "-" + n;
      headings.add(slug);
    }
    for (const [, href] of line.matchAll(/\[[^\]]*\]\(([^)]+)\)/g)) {
      if (/^(?:[a-z][\w+.-]*:|\/\/)/i.test(href)) continue;
      const [path, fragment] = href.split("#");
      const target = path
        ? relative(root, resolve(root, dirname(file), decodeURIComponent(path)))
        : file;
      references.push({
        target,
        anchor: decodeURIComponent(fragment ?? ""),
        location: file + ":" + (i + 1),
      });
    }
  }
  return { headings, references };
}

for (const file of [
  "README.md",
  "AGENTS.md",
  ...readdirSync(join(root, "docs"), { recursive: true })
    .filter((name) => name.endsWith(".md"))
    .map((name) => join("docs", name)),
]) {
  guides.set(file, parseGuide(file));
}
for (const guide of guides.values()) {
  for (const { target, anchor, location } of guide.references) {
    links++;
    if (
      target === ".." ||
      target.startsWith(".." + sep) ||
      !existsSync(join(root, target))
    ) {
      problems.push(`${location} missing local target ${target}`);
    } else if (anchor && target.endsWith(".md")) {
      anchors++;
      if (!guides.get(target)?.headings.has(anchor))
        problems.push(`${location} missing heading ${target}#${anchor}`);
    }
  }
}
const reachable = new Set([index]);
for (const file of reachable) {
  for (const { target } of guides.get(file)?.references ?? []) {
    if (guides.has(target)) reachable.add(target);
  }
}
for (const file of guides.keys()) {
  if (!reachable.has(file))
    problems.push(`${file} is not reachable from ${index}`);
}

// Both sides use explicit integer literals. An unsupported declaration needs review.
function numericEnums(file) {
  const source = read(file).replace(/\/\/.*$/gm, "");
  const enums = new Map();
  for (const [, name, body] of source.matchAll(
    /\benum\s+(\w+)\s*(?::\s*\w+)?\s*\{([^}]+)\}/g,
  )) {
    const members = {};
    for (const entry of body
      .split(",")
      .map((s) => s.trim())
      .filter(Boolean)) {
      const member = entry.match(/^(\w+)\s*=\s*(-?\d+)$/);
      if (!member) problems.push(`${file} check ${name} member ${entry}`);
      else members[member[1]] = Number(member[2]);
    }
    enums.set(name, members);
  }
  return enums;
}

const portal = numericEnums(
  "apps/portal/src/shared/constants/backend-enums.ts",
);
const models = new Map();
for (const project of readdirSync(join(root, "dotnet")).filter((s) =>
  s.startsWith("Querify.Models."),
)) {
  const dir = join("dotnet", project, "Enums");
  if (!existsSync(join(root, dir))) continue;
  for (const file of readdirSync(join(root, dir)).filter((s) =>
    s.endsWith(".cs"),
  )) {
    for (const [name, members] of numericEnums(join(dir, file)))
      models.set(name, members);
  }
}
if (!portal.size) problems.push("No Portal enums found");
for (const [name, members] of portal) {
  if (!isDeepStrictEqual(members, models.get(name))) {
    problems.push(
      `${name} differs. Portal ${JSON.stringify(members)}, .NET ${JSON.stringify(models.get(name))}`,
    );
  }
}

if (problems.length) {
  console.error(problems.join("\n"));
  process.exitCode = 1;
} else {
  console.log(
    `Checked ${guides.size} guides, ${links} local links, ${anchors} anchors and ${portal.size} shared enums.`,
  );
}
