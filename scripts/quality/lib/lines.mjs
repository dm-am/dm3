// Lines of a source the way scb-check counts them (SLOC in
// src/scb_check/tree_walking/languages/generic.py): a line is code when what
// is left of it without comments is not blank and not brackets and
// separators alone. A comment line is a line no token touches that is not
// blank.

const PUNCTUATION = /^[\s{}[\]();,:]*$/;

/** Offsets where each line starts, the first line at index 0. */
export function lineStarts(text) {
  const starts = [0];
  for (let i = text.indexOf("\n"); i !== -1; i = text.indexOf("\n", i + 1)) {
    starts.push(i + 1);
  }
  return starts;
}

/** The line (from 1) an offset falls on. */
export function lineAt(starts, offset) {
  let low = 0;
  let high = starts.length - 1;
  while (low < high) {
    const middle = (low + high + 1) >> 1;
    if (starts[middle] <= offset) low = middle;
    else high = middle - 1;
  }
  return low + 1;
}

/** Lines of a file as the size limits count them: a last newline opens no line. */
export function physicalLines(text) {
  const count = text.split("\n").length;
  return text.endsWith("\n") ? count - 1 : count;
}

/**
 * Code and comment lines of a text from its tokens, each a [start, end)
 * offset range. Lines are counted from 1 and moved down by `shift`.
 */
export function countLines(text, tokens, shift = 0) {
  const starts = lineStarts(text);
  const code = new Set();
  const touched = new Set();
  for (const [start, end] of tokens) {
    const first = lineAt(starts, start);
    const last = lineAt(starts, Math.max(start, end - 1));
    const isCode = !PUNCTUATION.test(text.slice(start, end));
    for (let line = first; line <= last; line++) {
      touched.add(line);
      if (isCode) code.add(line + shift);
    }
  }
  let comments = 0;
  text.split("\n").forEach((content, index) => {
    if (content.trim() !== "" && !touched.has(index + 1)) comments++;
  });
  return { code, comments, lineOf: (offset) => lineAt(starts, offset) + shift };
}

/** How many of the code lines fall between two lines, both included. */
export function codeBetween(code, start, end) {
  let count = 0;
  for (const line of code) if (line >= start && line <= end) count++;
  return count;
}
