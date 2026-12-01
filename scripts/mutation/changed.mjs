#!/usr/bin/env node
// What the mutation workflow mutates: the files changed since its last
// successful run. Mutating the whole tree every week would take hours and
// report mostly code nobody touched; a changed file is where a test that
// passes on broken code was most likely written.
//
// Usage:
//   node scripts/mutation/changed.mjs <base commit>
//     prints for $GITHUB_OUTPUT two lines: client=<files joined by commas,
//     paths from src/DM.Web.Client> and server=<JSON array of
//     {project, tests}>, the source projects whose C# changed and the test
//     project of the same name beside them.

import { execFileSync } from "node:child_process";
import { readdirSync } from "node:fs";
import { resolve } from "node:path";
import { fileURLToPath } from "node:url";

const CLIENT = "src/DM.Web.Client/";

// The same files the coverage of vite.config.ts leaves out, the harness beside
// a spec and the entry, plus the gates: they are tests of the tree themselves.
// Components (.vue) are left out as well: Stryker instruments the arguments of
// defineProps, defineEmits, withDefaults and defineModel, which the Vue
// compiler hoists out of setup(), so a mutated component does not compile and
// the initial test run fails.
const CLIENT_SOURCE = /^src\/.+\.(?:ts|js)$/;
const NOT_MUTATED =
  /(?:\.spec\.ts|\.doubles\.ts|\.fixtures\.ts|\.d\.ts)$|^src\/gates\/|^src\/app\/main\.ts$/;

/** The changed client sources, by path from the client root. */
export const clientFiles = (paths) =>
  paths
    .filter((path) => path.startsWith(CLIENT))
    .map((path) => path.slice(CLIENT.length))
    .filter((path) => CLIENT_SOURCE.test(path) && !NOT_MUTATED.test(path));

// The code EF generates for the one migration: InitialCreate, its Designer and
// the model snapshot. Schema changes go into InitialCreate (DATA_STORAGE.md,
// "Миграции"), so it changes nearly every week, and it holds no logic a test
// could kill a mutant in: its thousands of literals timed the Persistence job
// out on the first run. The mutate patterns of stryker-config.json leave the
// same files out of a project that is mutated for its other changes.
const GENERATED = /\/Migrations\/|\.Designer\.cs$|ModelSnapshot\.cs$/;

/**
 * The source projects with changed C# that have a test project named after
 * them. The integration tests are named differently on purpose: each of their
 * classes starts a database, which a run per mutant cannot afford.
 */
export const serverProjects = (paths, testProjects) => {
  const changed = new Set(
    paths
      .filter((path) => !GENERATED.test(path))
      .map((path) => /^src\/([^/]+)\/.+\.cs$/.exec(path)?.[1])
      .filter(Boolean),
  );
  return testProjects
    .filter((tests) => tests.endsWith(".Tests"))
    .map((tests) => ({ project: tests.slice(0, -".Tests".length), tests }))
    .filter(({ project }) => changed.has(project))
    .map(({ project, tests }) => ({ project, tests: `test/${tests}` }));
};

const main = (base) => {
  const paths = execFileSync(
    "git",
    ["diff", "--name-only", "--diff-filter=AMR", `${base}`, "HEAD"],
    { encoding: "utf8" },
  )
    .split("\n")
    .filter(Boolean);
  const testProjects = readdirSync("test", { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .sort();
  process.stdout.write(`client=${clientFiles(paths).join(",")}\n`);
  process.stdout.write(
    `server=${JSON.stringify(serverProjects(paths, testProjects))}\n`,
  );
};

if (
  process.argv[1] &&
  resolve(process.argv[1]) === fileURLToPath(import.meta.url)
) {
  if (!process.argv[2]) {
    process.stderr.write(
      "usage: node scripts/mutation/changed.mjs <base commit>\n",
    );
    process.exit(2);
  }
  main(process.argv[2]);
}
