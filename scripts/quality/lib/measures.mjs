// The measures of the quality score over the facts of every file. The
// formulas are those of scb-check (github.com/gabeorlanski/scb-check,
// src/scb_check/reporting/score.py and tree_walking/models.py), the checker
// of SlopCodeBench:
//
// - verbosity: code lines inside repeated blocks over all code lines, where a
//   block counts when another block anywhere has its shape (outside Python
//   scb-check counts repeats only, and so does this);
// - erosion: of the mass of all functions, the share held by functions of
//   cyclomatic complexity above 10, the mass of a function being its
//   complexity times the square root of its code lines.
//
// Long files and functions are held to the size limits of the project rather
// than to scb-check, which has none: the limits of sizeRatchet.js, which the
// server keeps the same in SizeRatchetShould. As there, a function of a spec
// is held to no length: its callback is the whole suite or case.

export const HIGH_COMPLEXITY = 10;
export const LANGUAGES = ["ts", "vue", "cs"];

const SPEC = /.spec.[^./]+$/;

const round = (value) => Number(value.toFixed(4));
const share = (part, whole) => (whole === 0 ? 0 : round(part / whole));
const mass = (f) => f.complexity * Math.sqrt(f.sloc);

/** Code lines inside a repeated shape, by file path. */
function repeatedLines(files) {
  const places = new Map();
  for (const { path, facts } of files) {
    for (const candidate of facts.candidates) {
      const list = places.get(candidate.hash) ?? [];
      list.push({ path, facts, candidate });
      places.set(candidate.hash, list);
    }
  }
  const lines = new Map(files.map(({ path }) => [path, new Set()]));
  const repeated = [...places.values()].filter((list) => list.length >= 2);
  for (const { path, facts, candidate } of repeated.flat()) {
    for (const line of facts.code) {
      if (line >= candidate.start && line <= candidate.end)
        lines.get(path).add(line);
    }
  }
  return lines;
}

function total(files, repeated, limits) {
  const functions = files.flatMap(({ facts }) => facts.functions);
  const sized = files
    .filter(({ path }) => !SPEC.test(path))
    .flatMap(({ facts }) => facts.functions);
  const complex = functions.filter((f) => f.complexity > HIGH_COMPLEXITY);
  const sum = (pick) => files.reduce((acc, file) => acc + pick(file), 0);
  const lines = sum(({ facts }) => facts.lines);
  const sloc = sum(({ facts }) => facts.code.size);
  const comments = sum(({ facts }) => facts.comments);
  const cloneLines = sum(({ path }) => repeated.get(path).size);
  const allMass = functions.reduce((acc, f) => acc + mass(f), 0);
  const complexMass = complex.reduce((acc, f) => acc + mass(f), 0);
  return {
    files: files.length,
    lines,
    sloc,
    commentLines: comments,
    commentShare: share(comments, lines),
    cloneLines,
    verbosity: share(cloneLines, sloc),
    longFiles: files.filter(({ facts }) => facts.lines > limits.lines).length,
    longFunctions: sized.filter(
      (f) => f.end - f.start + 1 > limits.functionLines,
    ).length,
    functions: functions.length,
    complexFunctions: complex.length,
    erosion: share(complexMass, allMass),
  };
}

/** The score of a set of files, each `{ path, language, facts }`. */
export function measure(files, limits) {
  const repeated = repeatedLines(files);
  const byLanguage = Object.fromEntries(
    LANGUAGES.map((language) => [
      language,
      total(
        files.filter((file) => file.language === language),
        repeated,
        limits,
      ),
    ]),
  );
  return { ...total(files, repeated, limits), byLanguage };
}
