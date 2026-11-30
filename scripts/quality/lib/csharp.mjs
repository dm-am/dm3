// C# for the quality score. scb-check has no C# frontend, so its JavaScript
// rules (src/scb_check/tree_walking/languages/javascript.py) are carried over
// to C# tokens from the lexer of the code comparison: a path is added by if,
// switch, catch, a loop, a ternary, && and ||, a function is a method,
// constructor, accessor, operator, local function or lambda, and a repeat is
// a function or statement whose token shape, names numbered by first use and
// literals by kind, occurs twice.
//
// Without a parser two things are read from the layout: a ternary ? stands
// between spaces and a nullable ? sticks to its type, which dotnet format
// keeps so; and a function is a body whose header holds a parameter list
// that no statement keyword opens.

import { createHash } from "node:crypto";
import { csharpTokens } from "../../visual/compare/csharp.mjs";
import { codeBetween, countLines, physicalLines } from "./lines.mjs";

const KEYWORDS = new Set(
  (
    "abstract as base bool break byte case catch char checked class const continue " +
    "decimal default delegate do double else enum event explicit extern false finally " +
    "fixed float for foreach goto if implicit in int interface internal is lock long " +
    "namespace new null object operator out override params private protected public " +
    "readonly ref return sbyte sealed short sizeof stackalloc static string struct " +
    "switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual " +
    "void volatile while add and async await dynamic get global init nint not nuint or " +
    "partial record remove required scoped set unmanaged var when where with yield file"
  ).split(" "),
);
const STATEMENTS = new Set([
  "if",
  "switch",
  "catch",
  "for",
  "foreach",
  "while",
  "do",
]);
const CONTROL = new Set([...STATEMENTS, "using", "lock", "fixed", "when"]);
const TYPES = new Set([
  "class",
  "struct",
  "record",
  "interface",
  "enum",
  "namespace",
]);
const ACCESSORS = new Set(["get", "set", "init", "add", "remove"]);
const HEADER_STOPS = new Set([
  ";",
  "{",
  "}",
  ",",
  "=",
  "=>",
  "return",
  "?",
  "(",
  "[",
]);
const EXPRESSION_ENDS = new Set([";", ",", ")", "]", "}"]);
const JOINED = new Set([
  "else",
  "catch",
  "finally",
  "while",
  ";",
  ")",
  ",",
  ".",
]);
const OPENERS = new Set(["(", "[", "{"]);
const IDENTIFIER = /^@?[\p{L}_]/u;

/** For every bracket the index of its partner, -1 elsewhere. */
function partners(keys) {
  const match = new Array(keys.length).fill(-1);
  const open = [];
  keys.forEach((key, i) => {
    if (OPENERS.has(key)) open.push(i);
    else if (key === ")" || key === "]" || key === "}") {
      const j = open.pop();
      if (j !== undefined) [match[i], match[j]] = [j, i];
    }
  });
  return match;
}

/** For every token the index of the innermost bracket around it, -1 at the top. */
function containers(keys, match) {
  const inside = new Array(keys.length).fill(-1);
  const open = [];
  keys.forEach((key, i) => {
    if (match[i] !== -1 && match[i] < i) open.pop();
    inside[i] = open.at(-1) ?? -1;
    if (match[i] > i) open.push(i);
  });
  return inside;
}

class Source {
  constructor(text) {
    const tokens = csharpTokens(text);
    this.text = text;
    this.keys = tokens.keys;
    this.ats = tokens.ats;
    this.match = partners(this.keys);
    this.inside = containers(this.keys, this.match);
  }

  /** The tokens before `i` back to the start of its declaration, a bracket group as its opener. */
  header(i) {
    const found = [];
    let j = i - 1;
    while (j >= 0) {
      const key = this.keys[j];
      if ((key === ")" || key === "]") && this.match[j] !== -1) {
        found.push(this.match[j]);
        j = this.match[j] - 1;
      } else if (HEADER_STOPS.has(key)) {
        break;
      } else {
        found.push(j--);
      }
    }
    return found.reverse();
  }

  /** The last token of an expression that starts at `i`. */
  expressionEnd(i) {
    let j = i;
    while (j < this.keys.length && !EXPRESSION_ENDS.has(this.keys[j])) {
      j = OPENERS.has(this.keys[j]) ? this.match[j] + 1 : j + 1;
    }
    return j - 1;
  }

  /** The last token of the statement that starts at `i`. */
  statementEnd(i) {
    const key = this.keys[i];
    if (key === "{") return this.match[i];
    if (key === "if") return this.ifEnd(i);
    if (key === "do") {
      const body = this.statementEnd(i + 1);
      return this.expressionEnd(body + 1) + 1;
    }
    if (STATEMENTS.has(key)) return this.statementEnd(this.afterHead(i));
    return this.expressionEnd(i) + 1;
  }

  /** The first token after a statement keyword and its parenthesised parts. */
  afterHead(i) {
    let j = i + 1;
    while (this.keys[j] === "(" || this.keys[j] === "when") {
      j = this.keys[j] === "when" ? j + 1 : this.match[j] + 1;
    }
    return j;
  }

  ifEnd(i) {
    const end = this.statementEnd(this.afterHead(i));
    return this.keys[end + 1] === "else" ? this.statementEnd(end + 2) : end;
  }
}

/** The statements directly inside the block that opens at `b`. */
function blockStatements(source, b) {
  const { keys, match } = source;
  if (keys[b] !== "{") return 0;
  let count = 0;
  let j = b + 1;
  while (j < match[b]) {
    if (keys[j] === "{" && !JOINED.has(keys[match[j] + 1])) count++;
    if (keys[j] === ";") count++;
    j = OPENERS.has(keys[j]) ? match[j] + 1 : j + 1;
  }
  return count;
}

/** The labels of the switch block that opens at `b`. */
function switchLabels(source, b) {
  const { keys, inside } = source;
  let count = 0;
  for (let j = b + 1; j < source.match[b]; j++) {
    const label =
      keys[j] === "case" || (keys[j] === "default" && keys[j + 1] === ":");
    if (label && inside[j] === b) count++;
  }
  return count;
}

/** Statements of the largest body a statement starting at `i` owns. */
function statementBody(source, i) {
  const { keys } = source;
  const body = source.afterHead(i);
  if (keys[i] === "do") return blockStatements(source, i + 1);
  if (keys[i] === "switch") return switchLabels(source, body);
  if (keys[i] !== "if") return blockStatements(source, body);
  const end = source.statementEnd(body);
  const otherwise =
    keys[end + 1] === "else" ? blockStatements(source, end + 2) : 0;
  return Math.max(blockStatements(source, body), otherwise);
}

function isFunctionHeader(keys, header) {
  const words = header.map((j) => keys[j]);
  if (words.length === 0 || words[0] === "new" || words[0] === "case")
    return false;
  const where = words.indexOf("where");
  if (
    words.slice(0, where === -1 ? undefined : where).some((w) => TYPES.has(w))
  ) {
    return false;
  }
  if (ACCESSORS.has(words.at(-1))) return true;
  const parameters = words.indexOf("(");
  if (parameters <= 0 || words.includes("switch")) return false;
  return !CONTROL.has(words[parameters - 1]);
}

/** An arrow that is an arm of a switch expression and no function. */
function isArm(source, arrow) {
  const block = source.inside[arrow];
  return (
    block !== -1 &&
    source.keys[block] === "{" &&
    source.keys[block - 1] === "switch"
  );
}

/** Functions as token spans with the brace of their body, -1 for an expression body. */
function functionSpans(source) {
  const { keys, match } = source;
  const spans = [];
  keys.forEach((key, i) => {
    if (key === "=>" && !isArm(source, i)) {
      const block = keys[i + 1] === "{";
      const end = block ? match[i + 1] : source.expressionEnd(i + 1);
      spans.push({
        from: source.header(i)[0] ?? i,
        to: end,
        body: block ? i + 1 : -1,
      });
    } else if (key === "{" && keys[i - 1] !== "=>") {
      const header = source.header(i);
      if (isFunctionHeader(keys, header))
        spans.push({ from: header[0], to: match[i], body: i });
    }
  });
  return spans;
}

/** Whether the token at `i` adds a path. */
function addsPath(source, i) {
  const { keys, match, text, ats } = source;
  const key = keys[i];
  if (key === "&&" || key === "||") return true;
  if (key === "?")
    return /\s/.test(text[ats[i] - 1]) && /\s/.test(text[ats[i] + 1]);
  if (key === "while" && keys[i - 1] === "}")
    return keys[match[i - 1] - 1] !== "do";
  return STATEMENTS.has(key);
}

function normalizeToken(key, names) {
  if (/^[@$]*["']/.test(key)) return "$STR";
  if (/^\.?[0-9]/.test(key)) return "$LIT";
  if (key === "true" || key === "false") return "$BOOL";
  if (key === "null") return "$NONE";
  if (!IDENTIFIER.test(key) || KEYWORDS.has(key)) return key;
  if (!names.has(key)) names.set(key, `$VAR${names.size + 1}`);
  return names.get(key);
}

function hashOf(keys, from, to) {
  const names = new Map();
  const shape = keys
    .slice(from, to + 1)
    .map((key) => normalizeToken(key, names));
  return createHash("md5")
    .update(`cs:${shape.join(" ")}`)
    .digest("hex")
    .slice(0, 12);
}

/** Clone candidates as token spans: functions with a block, and statements. */
function candidateSpans(source, functions) {
  const spans = functions
    .filter((f) => f.body !== -1 && blockStatements(source, f.body) >= 2)
    .map(({ from, to }) => ({ from, to }));
  source.keys.forEach((key, i) => {
    const expression = key === "switch" && source.keys[i + 1] === "{";
    const statement = STATEMENTS.has(key) && addsPath(source, i) && !expression;
    if (statement && statementBody(source, i) >= 2) {
      spans.push({ from: i, to: source.statementEnd(i) });
    }
  });
  return spans;
}

export function analyzeCSharp(text) {
  const source = new Source(text);
  const { keys, ats } = source;
  const lines = countLines(
    text,
    keys.map((key, i) => [ats[i], ats[i] + key.length]),
  );
  const lineOf = (from, to) => ({
    start: lines.lineOf(ats[from]),
    end: lines.lineOf(ats[to] + keys[to].length - 1),
  });
  const paths = [0];
  keys.forEach((_, i) => paths.push(paths[i] + (addsPath(source, i) ? 1 : 0)));
  const spans = functionSpans(source);
  const functions = spans.map(({ from, to }) => {
    const span = lineOf(from, to);
    const sloc = codeBetween(lines.code, span.start, span.end);
    return { ...span, sloc, complexity: 1 + paths[to + 1] - paths[from] };
  });
  const candidates = candidateSpans(source, spans).map(({ from, to }) => ({
    ...lineOf(from, to),
    hash: hashOf(keys, from, to),
  }));
  return {
    lines: physicalLines(text),
    code: lines.code,
    comments: lines.comments,
    functions,
    candidates,
  };
}
