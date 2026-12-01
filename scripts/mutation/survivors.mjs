#!/usr/bin/env node
// The surviving mutants of a mutation run, by file, as Markdown for the run
// summary. A survivor is a change to the code that no test noticed: either a
// test ran over it and still passed (Survived) or no test reached it at all
// (NoCoverage). Both Stryker and Stryker.NET write the same JSON report
// (mutation-testing-report-schema), so one reader serves the client and the
// server.
//
// Usage:
//   node scripts/mutation/survivors.mjs <label>=<mutation report.json>...
//     prints a section per report, in the order given. Without arguments it
//     says that nothing was mutated.

import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { fileURLToPath } from "node:url";

const SURVIVORS = new Set(["Survived", "NoCoverage"]);
const DETECTED = new Set(["Killed", "Timeout"]);

/** A code span that holds any text, backticks included (CommonMark 6.1). */
const code = (text) => {
  const longest = Math.max(
    0,
    ...(text.match(/`+/g) ?? []).map((run) => run.length),
  );
  const fence = "`".repeat(longest + 1);
  const pad = text.startsWith("`") || text.endsWith("`") ? " " : "";
  return `${fence}${pad}${text}${pad}${fence}`;
};

const count = (mutants, statuses) =>
  mutants.filter((m) => statuses.has(m.status)).length;

const section = ({ label, report }) => {
  const files = Object.entries(report.files)
    .map(([file, { mutants }]) => ({ file, mutants }))
    .filter(({ mutants }) => count(mutants, SURVIVORS) > 0)
    .sort((a, b) => a.file.localeCompare(b.file));

  const lines = [`## ${label}`, ""];
  if (files.length === 0) {
    return [...lines, "No surviving mutants.", ""];
  }

  lines.push(
    "| File | Survived | No coverage | Killed | Score |",
    "|---|---|---|---|---|",
  );
  for (const { file, mutants } of files) {
    const survived = count(mutants, new Set(["Survived"]));
    const uncovered = count(mutants, new Set(["NoCoverage"]));
    const killed = count(mutants, DETECTED);
    const score = Math.round((100 * killed) / (killed + survived + uncovered));
    lines.push(
      `| ${code(file)} | ${survived} | ${uncovered} | ${killed} | ${score}% |`,
    );
  }
  lines.push("");
  for (const { file, mutants } of files) {
    for (const m of mutants.filter((m) => SURVIVORS.has(m.status))) {
      const { line, column } = m.location.start;
      lines.push(
        `- ${code(`${file}:${line}:${column}`)} ${m.status} ${m.mutatorName}: ${code(m.replacement ?? "")}`,
      );
    }
  }
  return [...lines, ""];
};

/** Markdown of the survivors of each report: [{ label, report }]. */
export const summarize = (reports) =>
  reports.length === 0
    ? "Nothing changed since the last run, nothing was mutated.\n"
    : reports.flatMap(section).join("\n");

if (
  process.argv[1] &&
  resolve(process.argv[1]) === fileURLToPath(import.meta.url)
) {
  const reports = process.argv.slice(2).map((argument) => {
    const at = argument.indexOf("=");
    return {
      label: argument.slice(0, at),
      report: JSON.parse(readFileSync(argument.slice(at + 1), "utf8")),
    };
  });
  process.stdout.write(summarize(reports));
}
