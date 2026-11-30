// The C# reading of the quality score on small sources whose functions,
// complexity and repeats are counted here by hand.
// Run: node --test scripts/quality/

import assert from "node:assert/strict";
import { test } from "node:test";
import { analyzeCSharp } from "./lib/csharp.mjs";

const complexities = (source) =>
  analyzeCSharp(source).functions.map((f) => [f.start, f.complexity]);

test("counts one path per branch, loop, catch, ternary and && or ||", () => {
  const source = [
    "public class A",
    "{",
    "    public int Pick(int a, string? b)",
    "    {",
    "        // why",
    "        if (a > 0 && b != null) return a;",
    "        else if (a < 0 || b is null) return -a;",
    "        foreach (var x in new[] { a }) a += x > 1 ? x : 0;",
    "        try { a++; } catch (Exception) { a--; }",
    "        return b?.Length ?? a;",
    "    }",
    "}",
  ].join("\n");
  assert.deepEqual(complexities(source), [[3, 8]]);
});

test("counts code lines without comments and lone brackets", () => {
  const facts = analyzeCSharp("class A\n{\n    // c\n    int X() => 1;\n}\n");
  assert.equal(facts.lines, 5);
  assert.deepEqual([...facts.code].sort(), [1, 4]);
  assert.equal(facts.comments, 1);
});

test("counts a do loop once and a nullable type never", () => {
  const source = [
    "class A",
    "{",
    "    int? M(int? a)",
    "    {",
    "        do { a--; } while (a > 0);",
    "        return a;",
    "    }",
    "}",
  ].join("\n");
  assert.deepEqual(complexities(source), [[3, 2]]);
});

test("takes methods, constructors, accessors, local functions and lambdas as functions", () => {
  const source = [
    "record R(int A)",
    "{",
    "    public R() : this(0) { }",
    "    int P { get { return 1; } set => _ = value; }",
    "    int Q => A switch { 1 => 2, _ => 3 };",
    "    void M<T>() where T : class",
    "    {",
    "        int Local(int x) { return x; }",
    "        var f = (int y) => y > 0 ? y : 0;",
    "        var o = new List<int> { 1 };",
    "        if (o is { Count: > 0 }) { }",
    "    }",
    "}",
  ].join("\n");
  assert.deepEqual(complexities(source), [
    [3, 1],
    [4, 1],
    [4, 1],
    [5, 2],
    [6, 3],
    [8, 1],
    [9, 2],
  ]);
});

const twin = (name, arg) =>
  [
    "class A",
    "{",
    `    int ${name}(int ${arg})`,
    "    {",
    `        var doubled = ${arg} * 2;`,
    "        return doubled + 1;",
    "    }",
    "}",
  ].join("\n");

test("hashes a method the same when only names differ", () => {
  const [a] = analyzeCSharp(twin("One", "x")).candidates;
  const [b] = analyzeCSharp(twin("Two", "y")).candidates;
  assert.equal(a.hash, b.hash);
  assert.deepEqual([a.start, a.end], [3, 7]);
});

test("hashes a different literal kind differently, and skips bodies under two statements", () => {
  const [a] = analyzeCSharp(twin("One", "x")).candidates;
  const changed = twin("One", "x").replace("2;", '"2";');
  assert.notEqual(analyzeCSharp(changed).candidates[0].hash, a.hash);
  const short =
    "class A\n{\n    int F(int x)\n    {\n        return x;\n    }\n}";
  assert.deepEqual(analyzeCSharp(short).candidates, []);
});

test("takes an if with its else as one candidate", () => {
  const source = [
    "class A",
    "{",
    "    void M(int a)",
    "    {",
    "        if (a > 0) { a++; a++; }",
    "        else { a--; }",
    "    }",
    "}",
  ].join("\n");
  const spans = analyzeCSharp(source).candidates.map((c) => [c.start, c.end]);
  assert.deepEqual(spans, [[5, 6]]);
});
