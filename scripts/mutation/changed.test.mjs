// What the weekly mutation run mutates: the client files and the server
// projects a diff touched, without the specs, the test harness, the gates and
// the generated migration code, and how Stryker.NET runs the tests.
// Run: node --test scripts/mutation/changed.test.mjs

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { clientFiles, serverProjects } from "./changed.mjs";

test("client files are the changed sources under src, paths from the client root", () => {
  assert.deepEqual(
    clientFiles([
      "src/DM.Web.Client/src/features/forum/model/topic.ts",
      "src/DM.Web.Client/src/shared/lib/legacy.js",
      "docs/guides/TESTING.md",
      "src/DM.Domain.Forum/Topic.cs",
    ]),
    ["src/features/forum/model/topic.ts", "src/shared/lib/legacy.js"],
  );
});

// Stryker instruments the arguments of defineProps and the other compiler
// macros, which the Vue compiler hoists out of setup(): the mutated component
// does not compile and the initial test run fails.
test("a week whose only client change is a component selects no client file", () => {
  assert.deepEqual(
    clientFiles([
      "src/DM.Web.Client/src/widgets/Header/Header.vue",
      "src/DM.Web.Client/src/shared/ui/ErrorPage/ErrorPage.vue",
    ]),
    [],
  );
});

test("specs, the harness beside them, declarations, the gates and the entry are not mutated", () => {
  assert.deepEqual(
    clientFiles([
      "src/DM.Web.Client/src/features/forum/model/topic.spec.ts",
      "src/DM.Web.Client/src/features/forum/model/topic.doubles.ts",
      "src/DM.Web.Client/src/features/forum/model/topic.fixtures.ts",
      "src/DM.Web.Client/src/shared/types/env.d.ts",
      "src/DM.Web.Client/src/gates/sizeRatchet.ts",
      "src/DM.Web.Client/src/app/main.ts",
      "src/DM.Web.Client/e2e/forum.spec.ts",
      "src/DM.Web.Client/vite.config.ts",
      "src/DM.Web.Client/src/assets/styles/Themes.sass",
    ]),
    [],
  );
});

test("a server project is mutated when its C# changed and a test project of its name exists", () => {
  const testProjects = [
    "DM.Domain.Forum.Tests",
    "DM.Web.API.Tests",
    "DM.Architecture.Tests",
  ];
  assert.deepEqual(
    serverProjects(
      [
        "src/DM.Domain.Forum/Topics/CreateTopic.cs",
        "src/DM.Web.API/Program.cs",
        "src/DM.Web.API/appsettings.json",
        "src/DM.Infrastructure.Mail/Sender.cs",
        "test/DM.Domain.Forum.Tests/CreateTopicShould.cs",
      ],
      testProjects,
    ),
    [
      { project: "DM.Domain.Forum", tests: "test/DM.Domain.Forum.Tests" },
      { project: "DM.Web.API", tests: "test/DM.Web.API.Tests" },
    ],
  );
});

test("a project whose only change is not C# is not mutated", () => {
  assert.deepEqual(
    serverProjects(["src/DM.Web.API/appsettings.json"], ["DM.Web.API.Tests"]),
    [],
  );
});

test("a week whose only server change is the migration selects no project", () => {
  assert.deepEqual(
    serverProjects(
      [
        "src/DM.Infrastructure.Persistence/Migrations/20260824220410_InitialCreate.cs",
        "src/DM.Infrastructure.Persistence/Migrations/20260824220410_InitialCreate.Designer.cs",
        "src/DM.Infrastructure.Persistence/Migrations/DmDbContextModelSnapshot.cs",
      ],
      ["DM.Infrastructure.Persistence.Tests"],
    ),
    [],
  );
});

/** The options of Stryker.NET that the workflow passes as its config file. */
const serverConfig = () =>
  JSON.parse(
    readFileSync(new URL("../../stryker-config.json", import.meta.url), "utf8"),
  )["stryker-config"];

// A project mutated for its other changes still leaves the generated code out:
// --since alone would mutate the migration whenever it changed that week.
test("the server configuration leaves the generated migration code unmutated", () => {
  const config = serverConfig();
  assert.deepEqual(config.mutate, [
    "!**/Migrations/**/*.cs",
    "!**/*.Designer.cs",
    "!**/*ModelSnapshot.cs",
  ]);
});

// Under VSTest the xunit.v3 test applications never switch a mutant on: the
// first run killed none of thousands. MTP does, but at a concurrency above one
// Stryker.NET 5.1 reports a varying share of the killed mutants as survivors.
test("the server configuration runs the tests through MTP, one mutant at a time", () => {
  const config = serverConfig();
  assert.equal(config["test-runner"], "mtp");
  assert.equal(config.concurrency, 1);
});
