// The sums of the quality score over facts written by hand, so each formula
// is checked apart from the reading of sources.
// Run: node --test scripts/quality/

import assert from "node:assert/strict";
import { test } from "node:test";
import { measure } from "./lib/measures.mjs";

const LIMITS = { lines: 10, functionLines: 3 };

const fn = (start, end, sloc, complexity) => ({ start, end, sloc, complexity });

const file = (path, language, facts) => ({
  path,
  language,
  facts: {
    lines: 10,
    code: new Set([1, 2, 3, 4, 5, 6, 7, 8]),
    comments: 2,
    functions: [],
    candidates: [],
    ...facts,
  },
});

test("takes erosion as the share of complexity times root of lines in functions above 10", () => {
  const score = measure(
    [file("a.ts", "ts", { functions: [fn(1, 4, 4, 11), fn(5, 5, 1, 10)] })],
    LIMITS,
  );
  assert.equal(score.functions, 2);
  assert.equal(score.complexFunctions, 1);
  // 11 * sqrt(4) / (11 * sqrt(4) + 10 * sqrt(1))
  assert.equal(score.erosion, 0.6875);
});

test("takes repeats as the code lines of every place of a shape found twice", () => {
  const same = { start: 2, end: 4, hash: "h" };
  const score = measure(
    [
      file("a.ts", "ts", {
        candidates: [same, { start: 3, end: 5, hash: "h" }],
      }),
      file("b.vue", "vue", {
        candidates: [same, { start: 7, end: 8, hash: "lone" }],
      }),
    ],
    LIMITS,
  );
  // a.ts: lines 2-5 by union, b.vue: lines 2-4
  assert.equal(score.cloneLines, 7);
  assert.equal(score.verbosity, 0.4375);
  assert.equal(score.byLanguage.vue.cloneLines, 3);
});

test("counts lines, comments and what is past the size limits, by language too", () => {
  const score = measure(
    [
      file("a.cs", "cs", {
        lines: 11,
        functions: [fn(1, 4, 3, 1), fn(5, 7, 3, 1)],
      }),
      file("b.ts", "ts", {}),
    ],
    LIMITS,
  );
  assert.deepEqual(
    [
      score.files,
      score.lines,
      score.sloc,
      score.commentLines,
      score.commentShare,
    ],
    [2, 21, 16, 4, 0.1905],
  );
  assert.deepEqual([score.longFiles, score.longFunctions], [1, 1]);
  assert.deepEqual(
    [
      score.byLanguage.cs.files,
      score.byLanguage.ts.longFiles,
      score.byLanguage.vue.files,
    ],
    [1, 0, 0],
  );
});

test("holds the callbacks of a spec to no function length, as sizeRatchet.js does", () => {
  const long = { functions: [fn(1, 9, 3, 1)] };
  const score = measure(
    [file("a.spec.ts", "ts", long), file("a.ts", "ts", long)],
    LIMITS,
  );
  assert.equal(score.longFunctions, 1);
});
