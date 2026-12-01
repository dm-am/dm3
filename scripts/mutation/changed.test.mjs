// What the weekly mutation run mutates: the client files and the server
// projects a diff touched, without the specs, the test harness and the gates.
// Run: node --test scripts/mutation/changed.test.mjs

import assert from "node:assert/strict";
import { test } from "node:test";
import { clientFiles, serverProjects } from "./changed.mjs";

test("client files are the changed sources under src, paths from the client root", () => {
  assert.deepEqual(
    clientFiles([
      "src/DM.Web.Client/src/features/forum/model/topic.ts",
      "src/DM.Web.Client/src/widgets/Header/Header.vue",
      "docs/guides/TESTING.md",
      "src/DM.Domain.Forum/Topic.cs",
    ]),
    ["src/features/forum/model/topic.ts", "src/widgets/Header/Header.vue"],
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
