#!/usr/bin/env node
// Counts the checks a change removes from tests or comments out, for the review of a pull
// request: an agent that cannot fix the code can weaken the test instead, and every gate
// still passes.
//
//   node scripts/weakened-checks.mjs --base <ref> [--head <ref>]
//   ... --summary <file>    also append the report there ($GITHUB_STEP_SUMMARY)
//   ... --report <file>     write the report there alone, for the comment on the request
//
// Compares every C# and TypeScript file the change modifies, renames or deletes, from the
// merge base of <base> and <head> to <head>. A check is expect( or expect., .Should and every
// Should-prefixed call, Assert. and the attributes [Fact and [Theory. The count goes hunk by
// hunk of a line diff, never netted across hunks: in one hunk, a check that moved into a
// comment and a test switched off with Skip or .skip count as commented, and a check gone
// from the code without one taking its place counts as removed; a check rewritten in place
// counts as nothing. A count to look at, not a gate: a file split in two shows its checks
// removed in the one it left, and the review judges.
//
// Prints "removed=<n>" and "commented=<n>" on stdout, the shape $GITHUB_OUTPUT takes.
import { appendFileSync, writeFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

// .Should\w* takes the should-style checks of FluentValidation in with FluentAssertions:
// ShouldHaveValidationErrorFor, ShouldNotHaveAnyValidationErrors.
const CHECK = /\bexpect\s*[(.]|\.Should\w*\s*\(|\bAssert\.\w|\[\s*(?:Fact|Theory)\b/g;

// A test switched off without a comment: Skip on [Fact] or [Theory], .skip or an x prefix in
// the TypeScript runners.
const SKIP = /\[\s*(?:Fact|Theory)\s*\([^\]]*?\bSkip\s*=|\b(?:it|test|describe)\.skip\b|\bx(?:it|test|describe)\s*\(/g;

const CHECKED_FILE = /\.(?:cs|ts|tsx|mts|cts)$/;

/** The marker the comment on the request starts with, so CI finds its own comment again. */
export const MARKER = "<!-- weakened-checks -->";

export const isCheckedFile = (path) => CHECKED_FILE.test(path);

// The kinds of text a character of a source file belongs to.
const CODE = 0;
const COMMENT = 1;
const STRING = 2;

/** The end of a closing mark `length` long found at `found`, or the end of the text when none was. */
const endOf = (text, found, length) => (found === -1 ? text.length : found + length);

/**
 * The end of the quoted string that opens at `at`: a verbatim C# string (@"..." or $@"...")
 * doubles its quotes and spans lines, a template literal spans lines, the rest end at the line.
 */
const quotedEnd = (text, at) => {
  const quote = text[at];
  const verbatim = quote === '"' && /@\$?$|\$@$/.test(text.slice(Math.max(0, at - 2), at));
  const spansLines = verbatim || quote === "`";
  let end = at + 1;
  while (end < text.length) {
    if (verbatim && text[end] === '"' && text[end + 1] === '"') {
      end += 2;
    } else if (!verbatim && text[end] === "\\") {
      end += 2;
    } else if (text[end] === quote) {
      return Math.min(end + 1, text.length);
    } else if (text[end] === "\n" && !spansLines) {
      break;
    } else {
      end += 1;
    }
  }
  return Math.min(end, text.length);
};

/** The comment or string that opens at `at`, as its kind and its end, or null for code. */
const tokenAt = (text, at) => {
  const rest = text.slice(at, at + 3);
  if (rest.startsWith("//")) {
    return { what: COMMENT, end: endOf(text, text.indexOf("\n", at), 0) };
  }
  if (rest.startsWith("/*")) {
    return { what: COMMENT, end: endOf(text, text.indexOf("*/", at + 2), 2) };
  }
  if (rest === '"""') {
    return { what: STRING, end: endOf(text, text.indexOf('"""', at + 3), 3) };
  }
  if (text[at] === '"' || text[at] === "'" || text[at] === "`") {
    return { what: STRING, end: quotedEnd(text, at) };
  }
  return null;
};

/** The text with every character of another kind blanked out, line breaks kept. */
const maskOf = (text, kind, what) => {
  let out = "";
  for (let i = 0; i < text.length; i++) {
    out += kind[i] === what || text[i] === "\n" ? text[i] : " ";
  }
  return out;
};

/**
 * The text of a source file as two masks of its own length, one keeping only the code and
 * one keeping only the comments, line breaks kept in both so that a position still names its
 * line. Strings are blanked out of both: a check named in a string is not a check. Covers the
 * strings of C# (verbatim and raw ones included) and of TypeScript well enough for a count; a
 * regular expression literal holding a quote can throw it off.
 */
const split = (text) => {
  const kind = new Uint8Array(text.length);
  let at = 0;
  while (at < text.length) {
    const token = tokenAt(text, at);
    if (token) {
      kind.fill(token.what, at, token.end);
      at = token.end;
    } else {
      at += 1;
    }
  }
  return { code: maskOf(text, kind, CODE), comment: maskOf(text, kind, COMMENT) };
};

/** The line of every match of a pattern in a mask, as counts per line. */
const countPerLine = (mask, pattern, lines) => {
  const starts = [0];
  for (let i = 0; i < mask.length; i++) {
    if (mask[i] === "\n") {
      starts.push(i + 1);
    }
  }
  const counts = new Array(lines).fill(0);
  for (const match of mask.matchAll(pattern)) {
    let low = 0;
    let high = starts.length - 1;
    while (low < high) {
      const middle = (low + high + 1) >> 1;
      if (starts[middle] <= match.index) {
        low = middle;
      } else {
        high = middle - 1;
      }
    }
    counts[low] += 1;
  }
  return counts;
};

/** Every line of a text with the checks its code and its comments hold and the tests it skips. */
const linesOf = (text) => {
  const lines = text.split("\n");
  const { code, comment } = split(text);
  const inCode = countPerLine(code, CHECK, lines.length);
  const inComment = countPerLine(comment, CHECK, lines.length);
  const skips = countPerLine(code, SKIP, lines.length);
  return lines.map((line, at) => ({
    code: inCode[at],
    comment: inComment[at],
    skip: skips[at],
    // Two lines are the same only with the same text read the same way: a check that a /* far
    // above turned into a comment is a changed line, though its text is not.
    key: `${inCode[at]},${inComment[at]},${skips[at]}\0${line}`,
  }));
};

/** How many checks a text holds in its code and how many in its comments. */
export const countChecks = (text) =>
  linesOf(text).reduce((sum, line) => ({ code: sum.code + line.code, comment: sum.comment + line.comment }), {
    code: 0,
    comment: 0,
  });

// Above this many cells the table of the line diff costs more than the count is worth, and the
// diff falls back to a common head and tail with one hunk between them.
const MOST_CELLS = 16_000_000;

/**
 * The changed middle of two versions, as the end of the common head and the ends of the old
 * and the new lines. The common tail is cut only when the middle is too big for the table
 * otherwise, the fallback MOST_CELLS describes.
 */
const changedMiddle = (old, now) => {
  let head = 0;
  while (head < old.length && head < now.length && old[head].key === now[head].key) {
    head += 1;
  }
  let oldEnd = old.length;
  let nowEnd = now.length;
  if ((oldEnd - head + 1) * (nowEnd - head + 1) > MOST_CELLS) {
    while (oldEnd > head && nowEnd > head && old[oldEnd - 1].key === now[nowEnd - 1].key) {
      oldEnd -= 1;
      nowEnd -= 1;
    }
  }
  return { head, oldEnd, nowEnd };
};

/** The table of a longest common subsequence: each cell the length from that pair of lines on. */
const commonTable = (old, now) => {
  const width = now.length + 1;
  const table = new Int32Array((old.length + 1) * width);
  for (let i = old.length - 1; i >= 0; i--) {
    for (let j = now.length - 1; j >= 0; j--) {
      table[i * width + j] =
        old[i].key === now[j].key
          ? table[(i + 1) * width + j + 1] + 1
          : Math.max(table[(i + 1) * width + j], table[i * width + j + 1]);
    }
  }
  return table;
};

/**
 * The hunks along the table, from the first lines on: a common line closes the open hunk, and
 * of the two ways on a deletion goes first when it keeps the subsequence as long.
 */
const hunksAlong = (old, now, table) => {
  const width = now.length + 1;
  const hunks = [];
  let open = null;
  let i = 0;
  let j = 0;
  while (i < old.length || j < now.length) {
    if (i < old.length && j < now.length && old[i].key === now[j].key) {
      open = null;
      i += 1;
      j += 1;
      continue;
    }
    if (!open) {
      open = { old: [], now: [] };
      hunks.push(open);
    }
    if (i < old.length && (j === now.length || table[(i + 1) * width + j] >= table[i * width + j + 1])) {
      open.old.push(old[i]);
      i += 1;
    } else {
      open.now.push(now[j]);
      j += 1;
    }
  }
  return hunks;
};

/**
 * The hunks of a line diff, each the old lines and the new lines it replaces. A longest common
 * subsequence that takes a deletion before an insertion and the earliest match, as git does,
 * so a check deleted in one test and one added in the next test land in two hunks.
 */
const hunksOf = (old, now) => {
  const { head, oldEnd, nowEnd } = changedMiddle(old, now);
  const oldMiddle = old.slice(head, oldEnd);
  const nowMiddle = now.slice(head, nowEnd);
  if (oldMiddle.length === 0 && nowMiddle.length === 0) {
    return [];
  }
  if ((oldMiddle.length + 1) * (nowMiddle.length + 1) > MOST_CELLS) {
    return [{ old: oldMiddle, now: nowMiddle }];
  }
  return hunksAlong(oldMiddle, nowMiddle, commonTable(oldMiddle, nowMiddle));
};

const sum = (lines, field) => lines.reduce((total, line) => total + line[field], 0);

/**
 * The checks one file lost between two versions, hunk by hunk: moved into comments or
 * switched off with Skip, or gone. A check added in one hunk never makes up for one removed in
 * another.
 */
export const compareFile = (before, after) => {
  let removed = 0;
  let commented = 0;
  for (const hunk of hunksOf(linesOf(before), after === "" ? [] : linesOf(after))) {
    const intoComments = Math.max(0, sum(hunk.now, "comment") - sum(hunk.old, "comment"));
    const skipped = Math.max(0, sum(hunk.now, "skip") - sum(hunk.old, "skip"));
    commented += intoComments + skipped;
    removed += Math.max(0, sum(hunk.old, "code") - sum(hunk.now, "code") - intoComments);
  }
  return { removed, commented };
};

const git = (...args) =>
  execFileSync("git", args, { encoding: "utf8", stdio: ["ignore", "pipe", "pipe"], maxBuffer: 1 << 28 });

/** The C# and TypeScript files the change modified, renamed or deleted, old path and new. */
const changedFiles = (base, head) => {
  const fields = git("diff", "--name-status", "-z", "-M", "--diff-filter=DMR", base, head).split("\0");
  const files = [];
  for (let at = 0; at < fields.length - 1; ) {
    const status = fields[at];
    if (status.startsWith("R")) {
      files.push({ before: fields[at + 1], after: fields[at + 2] });
      at += 3;
    } else {
      files.push({ before: fields[at + 1], after: status === "D" ? null : fields[at + 1] });
      at += 2;
    }
  }
  return files.filter((file) => isCheckedFile(file.before) || (file.after && isCheckedFile(file.after)));
};

const report = (base, rows) => {
  const removed = rows.reduce((sum, row) => sum + row.removed, 0);
  const commented = rows.reduce((sum, row) => sum + row.commented, 0);
  const out = [MARKER, "### Ослабленные тесты", "", `Изменения против ${base}.`, ""];
  if (rows.length === 0) {
    out.push("Удаленных и закомментированных проверок нет.");
  } else {
    out.push(
      `Удалено проверок: ${removed}, закомментировано: ${commented}.`,
      "",
      "| Файл | Удалено | Закомментировано |",
      "|---|---|---|",
      ...rows.map((row) => `| ${row.path} | ${row.removed} | ${row.commented} |`),
    );
  }
  out.push(
    "",
    "Считаются expect, Should, Assert, [Fact] и [Theory] в C# и TypeScript по каждому куску диффа отдельно, " +
      "переписанная на месте проверка не в счете, тест, выключенный Skip или .skip, считается закомментированным. " +
      "Каждый файл из таблицы смотрит ревью: docs/conventions/PROCESS.md, раздел \"Ослабленный тест\".",
  );
  return { removed, commented, text: out.join("\n") + "\n" };
};

const parse = (argv) => {
  const options = { head: "HEAD" };
  for (let at = 0; at < argv.length; at++) {
    const flag = argv[at];
    if (["--base", "--head", "--summary", "--report"].includes(flag) && at + 1 < argv.length) {
      options[flag.slice(2)] = argv[++at];
    } else {
      throw new Error(`unknown argument ${flag}; see the header of scripts/weakened-checks.mjs`);
    }
  }
  if (!options.base) {
    throw new Error("name the base: --base <ref>");
  }
  return options;
};

const main = () => {
  const options = parse(process.argv.slice(2));
  const base = git("merge-base", options.base, options.head).trim();
  const show = (path) => (path ? git("show", `${options.head}:${path}`) : "");

  const rows = changedFiles(base, options.head)
    .map((file) => ({
      path: file.after ?? file.before,
      ...compareFile(git("show", `${base}:${file.before}`), show(file.after)),
    }))
    .filter((row) => row.removed > 0 || row.commented > 0);

  const outcome = report(options.base, rows);
  process.stderr.write(outcome.text);
  if (options.summary) {
    appendFileSync(options.summary, outcome.text);
  }
  if (options.report) {
    writeFileSync(options.report, outcome.text);
  }
  process.stdout.write(`removed=${outcome.removed}\ncommented=${outcome.commented}\n`);
};

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  try {
    main();
  } catch (error) {
    process.stderr.write(`weakened-checks: ${error.message}\n`);
    process.exit(2);
  }
}
