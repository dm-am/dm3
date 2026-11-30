// The quality score of a whole tree, on a throwaway repository: which files
// it reads at a commit and on disk, and which new files it names as outside
// the code.
// Run: node --test scripts/quality/

import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { after, before, test } from "node:test";
import { score } from "./score.mjs";

const root = mkdtempSync(join(tmpdir(), "quality-score-test-"));

const git = (...args) => {
  const run = spawnSync(
    "git",
    [
      "-c",
      "user.name=t",
      "-c",
      "user.email=t@t",
      "-c",
      "core.autocrlf=false",
      ...args,
    ],
    { cwd: root, encoding: "utf8" },
  );
  assert.equal(run.status, 0, run.stderr);
  return run.stdout.trim();
};

const put = (path, text) => {
  mkdirSync(dirname(join(root, path)), { recursive: true });
  writeFileSync(join(root, path), text);
};

before(() => {
  git("init", "-q");
  put("a.ts", "export const a = (x: number) => (x ? 1 : 0);\n");
  put(
    "b.vue",
    '<template>\n  <p>b</p>\n</template>\n<script setup lang="ts">\nconst b = 1;\n</script>\n',
  );
  put("c.cs", "class C\n{\n    int M() => 1;\n}\n");
  put("src/Data/Migrations/Initial.cs", "class Initial\n{\n}\n");
  put("README.md", "# t\n");
  git("add", ".");
  git("commit", "-q", "-m", "one");
  put("d.ts", "export const d = 1;\n");
  put("notes.txt", "n\n");
  git("add", ".");
  git("commit", "-q", "-m", "two");
});

after(() => rmSync(root, { recursive: true, force: true }));

test("scores the code of a commit and names what it added outside the code", () => {
  const result = score(root, "HEAD");
  assert.equal(result.commit, git("rev-parse", "HEAD"));
  assert.match(result.date, /^\d{4}-\d{2}-\d{2}T/);
  assert.deepEqual(
    [
      result.files,
      result.byLanguage.ts.files,
      result.byLanguage.vue.files,
      result.byLanguage.cs.files,
    ],
    [4, 2, 1, 1],
  );
  assert.equal(result.functions, 2);
  assert.deepEqual(result.addedOutsideCode, ["notes.txt"]);
  assert.equal(result.newNonCodeFiles, 1);
});

test("takes everything a first commit holds as added", () => {
  assert.deepEqual(score(root, "HEAD~1").addedOutsideCode, ["README.md"]);
});

test("scores the tree on disk with its untracked files against the last commit", () => {
  put("e.ts", "export const e = 1;\n");
  put("draft.md", "d\n");
  const result = score(root);
  assert.equal(result.commit, null);
  assert.equal(result.files, 5);
  assert.deepEqual(result.addedOutsideCode, ["draft.md"]);
});
