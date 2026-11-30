// The files the quality score reads, at a commit or as they stand on disk,
// read through git without touching the index or the working tree.

import { spawnSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { extname, join } from "node:path";
import { sourceText } from "../../visual/compare/lexing.mjs";

const LANGUAGE_BY_EXTENSION = { ".ts": "ts", ".vue": "vue", ".cs": "cs" };

/** Migrations are written by EF Core, not by a person. */
const GENERATED = /(?:^|\/)Migrations\//;

/** A TypeScript, Vue or C# file, generated or not. */
export const isCode = (path) => extname(path) in LANGUAGE_BY_EXTENSION;

export const languageOf = (path) =>
  GENERATED.test(path) ? undefined : LANGUAGE_BY_EXTENSION[extname(path)];

function run(root, args, input) {
  const result = spawnSync("git", args, {
    cwd: root,
    input,
    maxBuffer: 1 << 30,
    windowsHide: true,
  });
  if (result.error) throw result.error;
  if (result.status !== 0) {
    throw new Error(
      `git ${args.join(" ")}: ${result.stderr.toString().trim()}`,
    );
  }
  return result.stdout;
}

const names = (out) => out.toString("utf8").split("\0").filter(Boolean);

/** The contents of objects by id, all in one cat-file process. */
function objects(root, ids) {
  const out = run(root, ["cat-file", "--batch"], `${ids.join("\n")}\n`);
  const contents = [];
  let at = 0;
  for (let k = 0; k < ids.length; k++) {
    const headerEnd = out.indexOf(0x0a, at);
    const size = Number(out.subarray(at, headerEnd).toString().split(" ")[2]);
    contents.push(out.subarray(headerEnd + 1, headerEnd + 1 + size));
    at = headerEnd + 2 + size;
  }
  return contents;
}

function atCommit(root, revision) {
  const commit = run(root, ["rev-parse", "--verify", `${revision}^{commit}`])
    .toString()
    .trim();
  const date = run(root, ["show", "-s", "--format=%cI", commit])
    .toString()
    .trim();
  const code = names(run(root, ["ls-tree", "-r", "-z", "--full-tree", commit]))
    .map((entry) => {
      const [meta, path] = entry.split("\t");
      return { path, id: meta.split(" ")[2], type: meta.split(" ")[1] };
    })
    .filter(({ path, type }) => type === "blob" && languageOf(path));
  const contents = objects(
    root,
    code.map(({ id }) => id),
  );
  const files = code.map(({ path }, k) => ({
    path,
    text: sourceText(contents[k]),
  }));
  const added = names(
    run(root, [
      "diff-tree",
      "-r",
      "-z",
      "--root",
      "--no-commit-id",
      "--name-only",
      "--diff-filter=A",
      commit,
    ]),
  );
  return { commit, date, files, added };
}

function onDisk(root) {
  const paths = names(
    run(root, ["ls-files", "-z", "-co", "--exclude-standard"]),
  ).filter((path) => existsSync(join(root, path)));
  const files = paths
    .filter((path) => languageOf(path))
    .map((path) => ({
      path,
      text: sourceText(readFileSync(join(root, path))),
    }));
  const added = [
    ...names(
      run(root, ["diff", "-z", "--name-only", "--diff-filter=A", "HEAD"]),
    ),
    ...names(run(root, ["ls-files", "-z", "--others", "--exclude-standard"])),
  ];
  return { commit: null, date: null, files, added };
}

/**
 * The code files of a commit, or of the working tree without one, and the
 * paths it added: a commit against its first parent, the working tree
 * against HEAD with its untracked files.
 */
export function readTree(root, revision) {
  const tree = revision === undefined ? onDisk(root) : atCommit(root, revision);
  return { ...tree, added: [...new Set(tree.added)].sort() };
}
