// node --test scripts/ci-paths.test.mjs
//
// The decisions of scripts/ci-paths.mjs that differ between a pull request and a
// push. The decisions common to both are held by AgentToolingShould.PathMap.cs.
import { test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const SCRIPT = join(dirname(fileURLToPath(import.meta.url)), "ci-paths.mjs");

/** The jobs the map runs for the given paths, sorted; extra flags go after --stdin. */
const running = (paths, ...flags) => {
  const env = { ...process.env };
  delete env.DM_GATES_FULL;
  const out = execFileSync("node", [SCRIPT, "--stdin", ...flags], {
    input: paths.join("\n"),
    encoding: "utf8",
    env,
    stdio: ["pipe", "pipe", "pipe"],
  });
  return out
    .split("\n")
    .filter((line) => line.endsWith("=true"))
    .map((line) => line.slice(0, line.indexOf("=")))
    .sort();
};

const CLIENT = ["src/DM.Web.Client/src/App.vue"];
const SERVER = ["src/DM.Web.API/Program.cs"];

test("a push of a client change runs deployment-smoke", () => {
  assert.ok(running(CLIENT).includes("deployment-smoke"));
});

test("a pull request with a client change does not run deployment-smoke", () => {
  const jobs = running(CLIENT, "--pull-request");
  assert.ok(!jobs.includes("deployment-smoke"), jobs.join(" "));
  assert.ok(jobs.includes("e2e"), "the other client jobs still run");
});

test("a pull request with a server change does not run deployment-smoke", () => {
  assert.ok(!running(SERVER, "--pull-request").includes("deployment-smoke"));
});

test("a pull request touching client and server together runs everything but deployment-smoke", () => {
  const jobs = running([...CLIENT, ...SERVER], "--pull-request");
  assert.ok(!jobs.includes("deployment-smoke"), jobs.join(" "));
  assert.ok(jobs.includes("compose-topology"), "the full run still reaches the other jobs");
});

test("a pull request changing the image recipe of the client runs deployment-smoke", () => {
  assert.ok(running(["src/DM.Web.Client/Dockerfile"], "--pull-request").includes("deployment-smoke"));
});

test("a push changing the image recipe of the client runs deployment-smoke", () => {
  assert.ok(running(["src/DM.Web.Client/Dockerfile"]).includes("deployment-smoke"));
});

test("a pull request changing infrastructure runs deployment-smoke", () => {
  assert.ok(running(["docker/docker-compose.yml"], "--pull-request").includes("deployment-smoke"));
  assert.ok(running(["scripts/deployment/check-release-entry.sh"], "--pull-request").includes("deployment-smoke"));
});

test("a pull request with a path no group names still runs deployment-smoke", () => {
  assert.ok(running(["a-file-no-group-names.txt"], "--pull-request").includes("deployment-smoke"));
});

test("a pull request asked for the full set runs deployment-smoke", () => {
  const env = { ...process.env };
  delete env.DM_GATES_FULL;
  const out = execFileSync("node", [SCRIPT, "--full", "test", "--pull-request"], {
    encoding: "utf8",
    env,
    stdio: ["pipe", "pipe", "pipe"],
  });
  assert.match(out, /^deployment-smoke=true$/m);
});

test("a pull request with documents only runs neither deployment-smoke nor the build", () => {
  assert.deepEqual(running(["docs/guides/TESTING.md"], "--pull-request"), ["docs"]);
});
