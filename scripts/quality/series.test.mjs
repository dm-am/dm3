// The series of the quality score and its chart: a row per commit, a rerun
// replaces its row, and every measure gets a panel with a point per row.
// Run: node --test scripts/quality/

import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { after, test } from "node:test";
import { PANELS, appendScore, renderChart, unscored } from "./series.mjs";

const dir = mkdtempSync(join(tmpdir(), "quality-series-test-"));
after(() => rmSync(dir, { recursive: true, force: true }));

const row = (commit, date, erosion) => ({
  commit,
  date,
  verbosity: 0.05,
  erosion,
  functions: 100,
  sloc: 1000,
  commentShare: 0.1,
  longFiles: 1,
  longFunctions: 2,
  newNonCodeFiles: 0,
});

const rows = () =>
  readFileSync(join(dir, "series.jsonl"), "utf8")
    .trim()
    .split("\n")
    .map((line) => JSON.parse(line));

test("appends a row per commit and replaces the row of a commit scored again", () => {
  appendScore(dir, row("a1", "2026-11-01T10:00:00+01:00", 0.1));
  appendScore(dir, row("b2", "2026-11-02T10:00:00+01:00", 0.2));
  appendScore(dir, row("b2", "2026-11-02T10:00:00+01:00", 0.3));
  assert.deepEqual(
    rows().map((r) => [r.commit, r.erosion]),
    [
      ["a1", 0.1],
      ["b2", 0.3],
    ],
  );
});

test("draws a panel per measure, erosion and the number of functions among them, with a point per row", () => {
  const svg = readFileSync(join(dir, "chart.svg"), "utf8");
  assert.ok(
    PANELS.some((p) => p.key === "erosion") &&
      PANELS.some((p) => p.key === "functions"),
  );
  assert.equal(svg.match(/<polyline /g).length, PANELS.length);
  for (const line of svg.match(/points="[^"]*"/g)) {
    assert.equal(line.split(" ").length, 2);
  }
  for (const panel of PANELS) assert.ok(svg.includes(panel.title), panel.title);
  assert.ok(svg.includes("2026-11-01") && svg.includes("2026-11-02"));
});

test("draws a single row as points without a NaN", () => {
  const svg = renderChart([row("a1", "2026-11-01T10:00:00+01:00", 0.1)]);
  assert.equal(svg.match(/<circle /g).length, PANELS.length);
  assert.ok(!svg.includes("NaN"));
});

test("takes the commits of dev after the last row, so a run cancelled while pending is scored by the next", () => {
  const scored = [row("a1", "", 0), row("b2", "", 0)];
  assert.deepEqual(unscored(scored, ["z0", "a1", "b2", "c3", "d4"]), [
    "c3",
    "d4",
  ]);
  assert.deepEqual(unscored(scored, ["a1", "b2"]), []);
});

test("takes the pushed commit alone when the series is empty or its last row is not on the chain", () => {
  assert.deepEqual(unscored([], ["a1", "b2"]), ["b2"]);
  assert.deepEqual(unscored([row("x9", "", 0)], ["a1", "b2"]), ["b2"]);
});
