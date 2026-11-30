#!/usr/bin/env node
// The quality score of the code: repeats, long files and functions, comments,
// new files outside the code, the volume of lines, and erosion with the
// number of functions, over the TypeScript, Vue and C# of the repository.
// The formulas are those of scb-check, the checker of SlopCodeBench
// (github.com/gabeorlanski/scb-check at a8618228939d), named in lib/measures.mjs;
// scb-check itself reads neither .vue nor C#, so the counting is done here.
//
// Usage: node scripts/quality/score.mjs [<revision>]
// Without a revision it scores the working tree as it stands on disk.
// Prints one JSON object. The quality-score workflow appends it to the
// series on the metrics branch with series.mjs.

import { dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { analyzeCSharp } from "./lib/csharp.mjs";
import { measure } from "./lib/measures.mjs";
import { isCode, languageOf, readTree } from "./lib/tree.mjs";
import { analyzeTypeScript, analyzeVue } from "./lib/typescript.mjs";

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO = resolve(HERE, "..", "..");
const { LIMITS } = await import(
  pathToFileURL(
    join(REPO, "src", "DM.Web.Client", "src", "gates", "sizeRatchet.js"),
  ).href
);

const ANALYZERS = { ts: analyzeTypeScript, vue: analyzeVue, cs: analyzeCSharp };

export const SOURCE = "scb-check a8618228939d";

function analyze({ path, text }) {
  const language = languageOf(path);
  try {
    return { path, language, facts: ANALYZERS[language](text) };
  } catch (error) {
    throw new Error(`${path}: ${error.message}`, { cause: error });
  }
}

/** The score of the tree under `root` at a revision, or on disk without one. */
export function score(root, revision) {
  const tree = readTree(root, revision);
  const outside = tree.added.filter((path) => !isCode(path));
  return {
    commit: tree.commit,
    date: tree.date,
    source: SOURCE,
    ...measure(tree.files.map(analyze), LIMITS),
    newNonCodeFiles: outside.length,
    addedOutsideCode: outside,
  };
}

if (
  process.argv[1] &&
  resolve(process.argv[1]) === fileURLToPath(import.meta.url)
) {
  const [revision] = process.argv.slice(2);
  process.stdout.write(`${JSON.stringify(score(REPO, revision), null, 2)}\n`);
}
