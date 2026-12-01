// The summary of a mutation run: the surviving mutants by file, read from the
// JSON report both Stryker and Stryker.NET write in one schema.
// Run: node --test scripts/mutation/survivors.test.mjs

import assert from "node:assert/strict";
import { test } from "node:test";
import { summarize } from "./survivors.mjs";

const mutant = (status, line, mutatorName, replacement) => ({
  id: `${line}-${mutatorName}`,
  mutatorName,
  replacement,
  status,
  location: { start: { line, column: 5 }, end: { line, column: 9 } },
});

const report = (files) => ({
  schemaVersion: "2",
  thresholds: { high: 80, low: 60 },
  files,
});

test("a file with survivors gets a row of counts and a line per surviving mutant", () => {
  const text = summarize([
    {
      label: "client",
      report: report({
        "src/features/forum/model/topic.ts": {
          language: "typescript",
          source: "",
          mutants: [
            mutant("Killed", 3, "EqualityOperator", "a !== b"),
            mutant("Survived", 7, "ConditionalExpression", "true"),
            mutant("NoCoverage", 12, "StringLiteral", '""'),
          ],
        },
      }),
    },
  ]);

  assert.match(text, /^## client$/m);
  assert.match(
    text,
    /^\| `src\/features\/forum\/model\/topic\.ts` \| 1 \| 1 \| 1 \| 33% \|$/m,
  );
  assert.match(
    text,
    /^- `src\/features\/forum\/model\/topic\.ts:7:5` Survived ConditionalExpression: `true`$/m,
  );
  assert.match(
    text,
    /^- `src\/features\/forum\/model\/topic\.ts:12:5` NoCoverage StringLiteral: `""`$/m,
  );
});

test("a file whose mutants were all killed or ignored has no row", () => {
  const text = summarize([
    {
      label: "DM.Domain.Forum",
      report: report({
        "src/DM.Domain.Forum/Topic.cs": {
          language: "cs",
          source: "",
          mutants: [
            mutant("Killed", 3, "Equality", "a != b"),
            mutant("Ignored", 4, "String", '""'),
          ],
        },
        "src/DM.Domain.Forum/Old.cs": {
          language: "cs",
          source: "",
          mutants: [mutant("Ignored", 1, "Boolean", "false")],
        },
      }),
    },
  ]);

  assert.doesNotMatch(text, /Topic\.cs`/);
  assert.doesNotMatch(text, /Old\.cs/);
  assert.match(text, /^No surviving mutants\.$/m);
});

test("a run with no reports says that nothing was mutated", () => {
  assert.match(
    summarize([]),
    /^Nothing changed since the last run, nothing was mutated\.$/m,
  );
});

test("a backtick in a replacement does not break the code span", () => {
  const text = summarize([
    {
      label: "client",
      report: report({
        "src/a.ts": {
          language: "typescript",
          source: "",
          mutants: [mutant("Survived", 1, "StringLiteral", "``")],
        },
      }),
    },
  ]);

  // The fence is one backtick longer than the longest run inside it.
  assert.match(text, /StringLiteral: ``` `` ```$/m);
});
