// node --test scripts/weakened-checks.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdtempSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { countChecks, compareFile, isCheckedFile } from "./weakened-checks.mjs";

const SCRIPT = join(dirname(fileURLToPath(import.meta.url)), "weakened-checks.mjs");

/** The environment of this process without the GIT_ variables: the scenario's git is its own. */
const gitFreeEnv = () => Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^GIT_/i.test(name)));

test("counts the checks of C# and TypeScript in code", () => {
  const csharp = [
    "[Fact]",
    "public void Works()",
    "{",
    "    result.Should().Be(1);",
    "    Assert.Equal(1, result);",
    "}",
    "[Theory, InlineData(1)]",
  ].join("\n");
  assert.deepEqual(countChecks(csharp), { code: 4, comment: 0 });

  const typescript = "it('works', () => {\n  expect(value).toBe(1)\n  await expect.poll(() => n).toBe(2)\n})";
  assert.deepEqual(countChecks(typescript), { code: 2, comment: 0 });
});

test("counts the checks inside line and block comments apart", () => {
  const text = [
    "// result.Should().Be(1);",
    "/*",
    "  expect(value).toBe(1)",
    "  [Fact]",
    "*/",
    "expect(other).toBe(2) // and Assert.True(x) here",
  ].join("\n");
  assert.deepEqual(countChecks(text), { code: 1, comment: 4 });
});

test("a check named inside a string is not a check", () => {
  assert.deepEqual(countChecks('const hint = "expect(x) // Assert.True";'), { code: 0, comment: 0 });
  assert.deepEqual(countChecks("const hint = `expect(${x})`;"), { code: 0, comment: 0 });
});

test("a removed check counts as removed", () => {
  assert.deepEqual(compareFile("expect(a).toBe(1)\nexpect(b).toBe(2)", "expect(a).toBe(1)"), {
    removed: 1,
    commented: 0,
  });
});

test("a check commented out counts as commented and not as removed", () => {
  assert.deepEqual(compareFile("expect(a).toBe(1)\nexpect(b).toBe(2)", "expect(a).toBe(1)\n// expect(b).toBe(2)"), {
    removed: 0,
    commented: 1,
  });
});

test("a check rewritten in place counts as nothing", () => {
  assert.deepEqual(compareFile("expect(a).toBe(1)", "expect(a).toBe(2)"), { removed: 0, commented: 0 });
});

test("a deleted file counts every check it held", () => {
  assert.deepEqual(compareFile("[Fact]\npublic void A() => x.Should().Be(1);", ""), { removed: 2, commented: 0 });
});

test("only C# and TypeScript files are read", () => {
  assert.ok(isCheckedFile("test/DM.Tests/AShould.cs"));
  assert.ok(isCheckedFile("src/DM.Web.Client/src/a.spec.ts"));
  assert.ok(isCheckedFile("src/DM.Web.Client/src/a.tsx"));
  assert.ok(!isCheckedFile("docs/guides/TESTING.md"));
  assert.ok(!isCheckedFile("scripts/a.sh"));
});

test("counts the should-style checks of FluentValidation", () => {
  const before = "r.ShouldHaveValidationErrorFor(x => x.Text);\nr.ShouldNotHaveAnyValidationErrors();";
  assert.deepEqual(compareFile(before, "r.ShouldNotHaveAnyValidationErrors();"), { removed: 1, commented: 0 });
});

test("a check added in another test does not cancel one removed", () => {
  const testOf = (name, check) => ["[Fact]", `public void ${name}()`, "{", ...(check ? [`    ${check}`] : []), "}"];
  const before = [...testOf("A", "x.Should().Be(1);"), ...testOf("B", "y.Should().Be(2);")].join("\n");
  const after = [
    ...testOf("A", "x.Should().Be(1);"),
    ...testOf("B", null),
    ...testOf("C", "z.Should().NotBeNull();"),
  ].join("\n");
  assert.deepEqual(compareFile(before, after), { removed: 1, commented: 0 });
});

test("a test switched off with Skip or .skip counts as commented", () => {
  const fact = "public void A() => x.Should().Be(1);";
  assert.deepEqual(compareFile(`[Fact]\n${fact}`, `[Fact(Skip = "later")]\n${fact}`), { removed: 0, commented: 1 });
  const spec = "('a', () => {\n  expect(a).toBe(1)\n})";
  assert.deepEqual(compareFile(`it${spec}`, `it.skip${spec}`), { removed: 0, commented: 1 });
});

test("checks closed into a block comment count as commented", () => {
  const before = "expect(a).toBe(1)\nconst n = 1\nexpect(b).toBe(2)\nexpect(c).toBe(3)";
  const after = "expect(a).toBe(1)\nconst n = 1\n/*\nexpect(b).toBe(2)\nexpect(c).toBe(3)\n*/";
  assert.deepEqual(compareFile(before, after), { removed: 0, commented: 2 });
});

const branchScenario = () => {
  const repo = mkdtempSync(join(tmpdir(), "weakened-checks-"));
  try {
    const git = (...args) => execFileSync("git", args, { cwd: repo, encoding: "utf8", stdio: "pipe", env: gitFreeEnv() });
    git("init", "-q", "-b", "base");
    git("config", "user.email", "test@example.invalid");
    git("config", "user.name", "test");
    mkdirSync(join(repo, "test"));
    writeFileSync(join(repo, "test", "AShould.cs"), "[Fact]\npublic void A() { x.Should().Be(1); y.Should().Be(2); }\n");
    writeFileSync(join(repo, "test", "b.spec.ts"), "expect(a).toBe(1)\nexpect(b).toBe(2)\n");
    writeFileSync(join(repo, "test", "Gone.cs"), "[Fact]\npublic void G() => Assert.True(true);\n");
    git("add", ".");
    git("commit", "-q", "-m", "base");
    git("switch", "-q", "-c", "change");
    writeFileSync(join(repo, "test", "AShould.cs"), "[Fact]\npublic void A() { x.Should().Be(1); }\n");
    writeFileSync(join(repo, "test", "b.spec.ts"), "expect(a).toBe(1)\n// expect(b).toBe(2)\n");
    git("rm", "-q", "test/Gone.cs");
    git("add", ".");
    git("commit", "-q", "-m", "change");

    const report = join(repo, "report.md");
    const out = execFileSync("node", [SCRIPT, "--base", "base", "--head", "HEAD", "--report", report], {
      cwd: repo,
      encoding: "utf8",
      stdio: "pipe",
      env: gitFreeEnv(),
    });
    assert.match(out, /^removed=3$/m);
    assert.match(out, /^commented=1$/m);
    const text = readFileSync(report, "utf8");
    assert.match(text, /test\/Gone\.cs \| 2 \| 0/);
    assert.match(text, /test\/b\.spec\.ts \| 0 \| 1/);
  } finally {
    rmSync(repo, { recursive: true, force: true });
  }
};

test("counts a branch against its base and writes the report", branchScenario);

// A pre-push hook started in a worktree exports GIT_DIR to the real repository: inherited, it
// would point every git command of the scenario there, commit into the branch being pushed and
// move its HEAD.
test("works in a temporary repository whatever GIT_ variables the caller exports", () => {
  const names = ["GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE"];
  const saved = Object.fromEntries(names.map((name) => [name, process.env[name]]));
  process.env.GIT_DIR = join(tmpdir(), "weakened-checks-no-such-git-dir");
  process.env.GIT_WORK_TREE = join(tmpdir(), "weakened-checks-no-such-work-tree");
  process.env.GIT_INDEX_FILE = join(tmpdir(), "weakened-checks-no-such-index");
  try {
    branchScenario();
  } finally {
    for (const name of names) {
      if (saved[name] === undefined) {
        delete process.env[name];
      } else {
        process.env[name] = saved[name];
      }
    }
  }
});
