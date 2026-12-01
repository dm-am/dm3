// Which client specs the Stryker run leaves out: the ones that read files from
// disk, the ones that time the code and the ones that set the time zone, read
// from the specs of the tree.
// Run: node --test scripts/mutation/clientSpecs.test.mjs

import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import { test } from "node:test";
import { leftOutSpecs } from "./clientSpecs.mjs";

const SRC = fileURLToPath(new URL("../../src/DM.Web.Client/src", import.meta.url));
const leftOut = leftOutSpecs(SRC);

test("specs that time the code are left out", () => {
  for (const spec of [
    "shared/lib/bbcode/bbcodeCost.spec.ts",
    "shared/lib/bbcode/bbcodeProperties.spec.ts",
  ]) {
    assert.ok(leftOut.includes(spec), spec);
  }
});

test("specs that set the time zone are left out", () => {
  for (const spec of [
    "pages/messenger/ChatPreview.spec.ts",
    "pages/global-chat/ChatEventsPanelTime.spec.ts",
    "shared/lib/utils/datetime.spec.ts",
  ]) {
    assert.ok(leftOut.includes(spec), spec);
  }
});

// The gates are left out by their folder in vitest.stryker.config.mjs.
test("specs that read files from disk are left out", () => {
  assert.ok(leftOut.includes("shared/api/routes.spec.ts"));
  assert.ok(!leftOut.some((spec) => spec.startsWith("gates/")));
});

// A spec on the fake clock names performance.now without calling the real one.
test("a spec that neither reads the disk nor times the code stays", () => {
  for (const spec of [
    "shared/lib/bbcode/bbcode.spec.ts",
    "shared/lib/composables/useAddressPing.spec.ts",
  ]) {
    assert.ok(!leftOut.includes(spec), spec);
  }
});
