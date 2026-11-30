#!/usr/bin/env node
// The series of the quality score on the metrics branch: series.jsonl, one
// score of score.mjs per line in the order of the merges into dev, and
// chart.svg, a panel per measure over that order.
//
// Usage:
//   node scripts/quality/series.mjs <score.json>... <directory>
//     appends the scores in the order given. The quality-score workflow runs
//     it in a checkout of the metrics branch. A commit scored again (a rerun
//     of the workflow) replaces its own row.
//   node scripts/quality/series.mjs --unscored <series.jsonl> <commit>...
//     prints, one per line, the commits of the chain (oldest first, the
//     pushed one last) that come after the last row of the series.

import { existsSync, readFileSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

export const PANELS = [
  { key: "verbosity", title: "Доля повторов", percent: true },
  {
    key: "erosion",
    title: "Запутанность (доля сложности в функциях выше 10)",
    percent: true,
  },
  { key: "functions", title: "Число функций" },
  { key: "sloc", title: "Строк кода" },
  { key: "commentShare", title: "Доля комментариев", percent: true },
  { key: "longFiles", title: "Длинных файлов" },
  { key: "longFunctions", title: "Длинных функций" },
  { key: "newNonCodeFiles", title: "Новых файлов вне кода" },
];

const WIDTH = 460;
const HEIGHT = 170;
const COLUMNS = 2;
const PAD = { left: 64, right: 16, top: 32, bottom: 28 };

const label = (panel, value) =>
  panel.percent ? `${(value * 100).toFixed(2)}%` : `${Math.round(value)}`;

const text = (x, y, content, anchor = "start") =>
  `<text x="${x}" y="${y}" text-anchor="${anchor}">${content}</text>`;

function panelSvg(panel, rows, x0, y0) {
  const values = rows.map((row) => row[panel.key] ?? 0);
  const low = Math.min(...values);
  const high = Math.max(...values);
  const plotWidth = WIDTH - PAD.left - PAD.right;
  const plotHeight = HEIGHT - PAD.top - PAD.bottom;
  const xOf = (i) =>
    x0 +
    PAD.left +
    (rows.length === 1 ? plotWidth : (plotWidth * i) / (rows.length - 1));
  const yOf = (v) =>
    y0 +
    PAD.top +
    (high === low
      ? plotHeight / 2
      : plotHeight * (1 - (v - low) / (high - low)));
  const points = values.map(
    (v, i) => `${xOf(i).toFixed(1)},${yOf(v).toFixed(1)}`,
  );
  const last = values.length - 1;
  const bottom = y0 + HEIGHT - PAD.bottom;
  return [
    text(x0 + PAD.left, y0 + 20, panel.title),
    `<rect class="plot" x="${x0 + PAD.left}" y="${y0 + PAD.top}" width="${plotWidth}" height="${plotHeight}"/>`,
    text(x0 + PAD.left - 6, y0 + PAD.top + 10, label(panel, high), "end"),
    text(x0 + PAD.left - 6, bottom, label(panel, low), "end"),
    text(x0 + PAD.left, bottom + 18, (rows[0].date ?? "").slice(0, 10)),
    text(
      x0 + WIDTH - PAD.right,
      bottom + 18,
      (rows[last].date ?? "").slice(0, 10),
      "end",
    ),
    `<polyline points="${points.join(" ")}"/>`,
    `<circle cx="${xOf(last).toFixed(1)}" cy="${yOf(values[last]).toFixed(1)}" r="3"/>`,
    text(x0 + WIDTH - PAD.right, y0 + 20, label(panel, values[last]), "end"),
  ].join("\n");
}

/** The chart of the series: a panel per measure, the rows in merge order. */
export function renderChart(rows) {
  const height = Math.ceil(PANELS.length / COLUMNS) * HEIGHT;
  const width = COLUMNS * WIDTH;
  const panels = PANELS.map((panel, i) =>
    panelSvg(
      panel,
      rows,
      (i % COLUMNS) * WIDTH,
      Math.floor(i / COLUMNS) * HEIGHT,
    ),
  );
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">`,
    "<style>text{font:12px sans-serif;fill:#333}.plot{fill:none;stroke:#ddd}" +
      "polyline{fill:none;stroke:#444;stroke-width:1.5}circle{fill:#444}</style>",
    `<rect width="${width}" height="${height}" fill="#fff"/>`,
    ...panels,
    "</svg>",
    "",
  ].join("\n");
}

const readRows = (file) =>
  existsSync(file)
    ? readFileSync(file, "utf8")
        .split("\n")
        .filter(Boolean)
        .map((line) => JSON.parse(line))
    : [];

/**
 * The commits of `chain` (first-parent commits of dev, oldest first, the
 * pushed one last) after the last scored row. GitHub keeps one pending run
 * per concurrency group and cancels it when a newer one queues, so a run
 * scores the merges such a cancelled run missed. With no last row on the
 * chain (an empty series, or one older than the chain) only the pushed
 * commit is scored.
 */
export function unscored(rows, chain) {
  const at = rows.length ? chain.indexOf(rows.at(-1).commit) : -1;
  return at < 0 ? chain.slice(-1) : chain.slice(at + 1);
}

/** Adds a score to the series in `dir` and draws the chart again. */
export function appendScore(dir, score) {
  const file = join(dir, "series.jsonl");
  const rows = readRows(file);
  const kept = rows.filter((row) => row.commit !== score.commit);
  const next =
    kept.length === rows.length
      ? [...rows, score]
      : rows.map((row) => (row.commit === score.commit ? score : row));
  writeFileSync(file, `${next.map((row) => JSON.stringify(row)).join("\n")}\n`);
  writeFileSync(join(dir, "chart.svg"), renderChart(next));
}

if (
  process.argv[1] &&
  resolve(process.argv[1]) === fileURLToPath(import.meta.url)
) {
  const args = process.argv.slice(2);
  if (args[0] === "--unscored" && args.length >= 3) {
    const commits = unscored(readRows(args[1]), args.slice(2));
    process.stdout.write(commits.map((commit) => `${commit}\n`).join(""));
  } else if (args[0] !== "--unscored" && args.length >= 2) {
    const dir = args.at(-1);
    for (const scoreFile of args.slice(0, -1)) {
      appendScore(dir, JSON.parse(readFileSync(scoreFile, "utf8")));
    }
  } else {
    process.stderr.write(
      "usage: node scripts/quality/series.mjs <score.json>... <directory>\n" +
        "       node scripts/quality/series.mjs --unscored <series.jsonl> <commit>...\n",
    );
    process.exit(2);
  }
}
