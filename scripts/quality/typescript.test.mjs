// The TypeScript and Vue reading of the quality score on small sources whose
// complexity, lines and repeats are counted here by hand.
// Run: node --test scripts/quality/

import assert from "node:assert/strict";
import { test } from "node:test";
import { analyzeTypeScript, analyzeVue } from "./lib/typescript.mjs";

const BRANCHY = [
  "export function pick(a: number, b: number): number {",
  "  // why",
  "  if (a > 0 && b > 0) {",
  "    return a;",
  "  }",
  "  for (const x of [a, b]) {",
  "    a += x > 1 ? x : 0;",
  "  }",
  "  return a ?? b;",
  "}",
].join("\n");

test("counts one path per branch, loop, ternary and && or ||", () => {
  const facts = analyzeTypeScript(BRANCHY);
  assert.equal(facts.functions.length, 1);
  // 1 + if + && + for + ternary; ?? is not a branch in scb-check
  assert.equal(facts.functions[0].complexity, 5);
});

test("counts code lines without comments and lone brackets", () => {
  const facts = analyzeTypeScript(BRANCHY);
  assert.equal(facts.lines, 10);
  assert.deepEqual(
    [...facts.code].sort((a, b) => a - b),
    [1, 3, 4, 6, 7, 9],
  );
  assert.equal(facts.comments, 1);
  assert.equal(facts.functions[0].sloc, 6);
  assert.deepEqual([facts.functions[0].start, facts.functions[0].end], [1, 10]);
});

test("takes arrows, methods and accessors as functions, and their insides into the outer one", () => {
  const source = [
    "class A {",
    "  get x() { return 1; }",
    "  run() {",
    "    return [1].map((n) => (n ? n : 0));",
    "  }",
    "}",
    "declare function bare(): void;",
  ].join("\n");
  const found = analyzeTypeScript(source).functions.map((f) => f.complexity);
  assert.deepEqual(found.sort(), [1, 2, 2]);
});

const twin = (name, arg) =>
  [
    `export function ${name}(${arg}: number) {`,
    `  const doubled = ${arg} * 2;`,
    `  return doubled + 1;`,
    "}",
  ].join("\n");

test("hashes a function the same when only names differ", () => {
  const [a] = analyzeTypeScript(twin("one", "x")).candidates;
  const [b] = analyzeTypeScript(twin("two", "y")).candidates;
  assert.equal(a.hash, b.hash);
  assert.deepEqual([a.start, a.end], [1, 4]);
});

test("hashes a different literal kind differently, and skips bodies under two statements", () => {
  const [a] = analyzeTypeScript(twin("one", "x")).candidates;
  const changed = twin("one", "x").replace("2;", '"2";');
  assert.notEqual(analyzeTypeScript(changed).candidates[0].hash, a.hash);
  const short = "function f(x: number) {\n  return x;\n}";
  assert.deepEqual(analyzeTypeScript(short).candidates, []);
});

test("counts every line of a markup comment that spans several lines", () => {
  const source = [
    "<template>",
    "  <!--",
    "    note",
    "  -->",
    "  <p>a</p>",
    "</template>",
  ].join("\n");
  const facts = analyzeVue(source);
  assert.equal(facts.comments, 3);
  assert.deepEqual(
    [...facts.code].sort((a, b) => a - b),
    [1, 5, 6],
  );
});

test("reads the script of a Vue file at its own lines and the rest as lines of markup", () => {
  const source = [
    "<template>",
    "  <!-- note -->",
    "  <p>{{ a }}</p>",
    "</template>",
    "",
    '<script setup lang="ts">',
    "const a = (n: number) => (n > 1 ? 1 : 0);",
    "</script>",
  ].join("\n");
  const facts = analyzeVue(source);
  assert.equal(facts.lines, 8);
  assert.deepEqual(
    facts.functions.map((f) => [f.start, f.complexity]),
    [[7, 2]],
  );
  assert.deepEqual(
    [...facts.code].sort((a, b) => a - b),
    [1, 3, 4, 6, 7, 8],
  );
  assert.equal(facts.comments, 1);
});
