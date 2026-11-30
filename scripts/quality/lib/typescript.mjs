// TypeScript and Vue for the quality score, read by the TypeScript parser the
// client installs. What counts as a function, a branch and a repeat follows
// the TypeScript configuration of scb-check
// (src/scb_check/tree_walking/languages/typescript.py): tree-sitter node
// types there, the matching SyntaxKind here.

import { createHash } from "node:crypto";
import { createRequire } from "node:module";
import { join } from "node:path";
import { CLIENT, loadTypeScript } from "../../docs/lib/repo.mjs";
import { codeBetween, countLines, physicalLines } from "./lines.mjs";

const ts = loadTypeScript();
const K = ts.SyntaxKind;
const require = createRequire(join(CLIENT, "package.json"));
let sfc;
const compilerSfc = () => (sfc ??= require("vue/compiler-sfc"));

const FUNCTIONS = new Set([
  K.ArrowFunction,
  K.FunctionExpression,
  K.FunctionDeclaration,
  K.MethodDeclaration,
  K.Constructor,
  K.GetAccessor,
  K.SetAccessor,
]);
const BRANCHES = new Set([
  K.IfStatement,
  K.SwitchStatement,
  K.CatchClause,
  K.ConditionalExpression,
]);
const LOOPS = new Set([
  K.DoStatement,
  K.ForInStatement,
  K.ForOfStatement,
  K.ForStatement,
  K.WhileStatement,
]);
const BOOLEAN = new Set([K.AmpersandAmpersandToken, K.BarBarToken]);
const LITERALS = new Map([
  [K.StringLiteral, "$STR"],
  [K.NoSubstitutionTemplateLiteral, "$STR"],
  [K.TemplateExpression, "$STR"],
  [K.NumericLiteral, "$LIT"],
  [K.BigIntLiteral, "$LIT"],
  [K.RegularExpressionLiteral, "$LIT"],
  [K.TrueKeyword, "$BOOL"],
  [K.FalseKeyword, "$BOOL"],
  [K.NullKeyword, "$NONE"],
]);

const isFunction = (node) => FUNCTIONS.has(node.kind) && node.body;
const isJsDoc = (node) =>
  node.kind >= K.FirstJSDocNode && node.kind <= K.LastJSDocNode;

/** A node that adds a path: a branch, a loop, or && and ||. */
function addsPath(node) {
  if (BRANCHES.has(node.kind) || LOOPS.has(node.kind)) return true;
  return (
    node.kind === K.BinaryExpression && BOOLEAN.has(node.operatorToken.kind)
  );
}

const statementsOf = (block) =>
  block && block.kind === K.Block ? block.statements.length : 0;

/**
 * Statements of the largest body a clone candidate holds; scb-check takes a
 * block as a repeat only from two statements up.
 */
function bodyStatements(node) {
  if (isFunction(node)) return statementsOf(node.body);
  if (node.kind === K.IfStatement) {
    return Math.max(
      statementsOf(node.thenStatement),
      statementsOf(node.elseStatement),
    );
  }
  if (LOOPS.has(node.kind)) return statementsOf(node.statement);
  if (node.kind === K.CatchClause) return statementsOf(node.block);
  if (node.kind === K.SwitchStatement) return node.caseBlock.clauses.length;
  return 0;
}

/** The subtree with names numbered by first use and literals by kind. */
function normalize(node, file, names) {
  const literal = LITERALS.get(node.kind);
  if (literal) return literal;
  if (node.kind === K.Identifier || node.kind === K.PrivateIdentifier) {
    const name = node.text;
    if (name === "undefined") return "$NONE";
    if (!names.has(name)) names.set(name, `$VAR${names.size + 1}`);
    return names.get(name);
  }
  const children = node.getChildren(file).filter((child) => !isJsDoc(child));
  if (children.length === 0)
    return ts.tokenToString(node.kind) ?? `${node.kind}`;
  return `${node.kind}(${children.map((c) => normalize(c, file, names)).join(",")})`;
}

const hashOf = (shape) =>
  createHash("md5").update(`ts:${shape}`).digest("hex").slice(0, 12);

/** Every token of the file as an offset range, comments left out. */
function tokenRanges(node, file, out) {
  if (isJsDoc(node)) return out;
  const children = node.getChildren(file);
  if (children.length === 0) {
    if (node.kind !== K.EndOfFileToken)
      out.push([node.getStart(file), node.end]);
    return out;
  }
  for (const child of children) tokenRanges(child, file, out);
  return out;
}

/** Facts of a script: its lines, its functions and its clone candidates. */
function analyzeScript(text, shift) {
  const file = ts.createSourceFile("x.ts", text, ts.ScriptTarget.Latest, true);
  const lines = countLines(text, tokenRanges(file, file, []), shift);
  const lineOf = (node) => lines.lineOf(node.getStart(file));
  const endOf = (node) => lines.lineOf(Math.max(node.pos, node.end - 1));
  const functions = [];
  const candidates = [];
  const visit = (node) => {
    let paths = 0;
    ts.forEachChild(node, (child) => {
      paths += visit(child);
    });
    const span = { start: lineOf(node), end: endOf(node) };
    if (isFunction(node)) {
      functions.push({ ...span, sloc: 0, complexity: 1 + paths });
    }
    if (bodyStatements(node) >= 2) {
      candidates.push({
        ...span,
        hash: hashOf(normalize(node, file, new Map())),
      });
    }
    return paths + (addsPath(node) ? 1 : 0);
  };
  visit(file);
  for (const f of functions) f.sloc = codeBetween(lines.code, f.start, f.end);
  return { code: lines.code, comments: lines.comments, functions, candidates };
}

export function analyzeTypeScript(text) {
  return { lines: physicalLines(text), ...analyzeScript(text, 0) };
}

// Read one line at a time, so a comment over several lines never reaches it
// whole (markupLines follows those with `open`). [\s\S] instead of "." only
// keeps CodeQL's js/bad-tag-filter from reading it as an HTML filter.
const MARKUP_COMMENT = /^\s*(?:<!--[\s\S]*?-->|\/\/.*|\/\*[\s\S]*?\*\/)\s*$/;
const MARKUP_PUNCTUATION = /^[\s{}[\]();,:]*$/;

/** Code and comment lines of the template and styles, outside the scripts. */
function markupLines(text, owned) {
  const code = new Set();
  let comments = 0;
  let open = null;
  text.split("\n").forEach((content, index) => {
    const line = index + 1;
    if (owned.has(line) || content.trim() === "") return;
    if (open) {
      comments++;
      if (content.includes(open)) open = null;
    } else if (MARKUP_COMMENT.test(content)) {
      comments++;
    } else if (/^\s*(?:<!--|\/\*)/.test(content)) {
      comments++;
      open = content.trimStart().startsWith("<!--") ? "-->" : "*/";
    } else if (!MARKUP_PUNCTUATION.test(content)) {
      code.add(line);
    }
  });
  return { code, comments };
}

/** A Vue file: its scripts as TypeScript at their lines, the rest as markup. */
export function analyzeVue(text) {
  const { descriptor } = compilerSfc().parse(text, { filename: "x.vue" });
  const scripts = [descriptor.script, descriptor.scriptSetup].filter(Boolean);
  const owned = new Set();
  const facts = { code: new Set(), comments: 0, functions: [], candidates: [] };
  for (const block of scripts) {
    const { start, end } = block.loc;
    for (let line = start.line + 1; line < end.line; line++) owned.add(line);
    const script = analyzeScript(block.content, start.line - 1);
    script.code.forEach((line) => facts.code.add(line));
    facts.comments += script.comments;
    facts.functions.push(...script.functions);
    facts.candidates.push(...script.candidates);
  }
  const markup = markupLines(text, owned);
  markup.code.forEach((line) => facts.code.add(line));
  facts.comments += markup.comments;
  return { lines: physicalLines(text), ...facts };
}
