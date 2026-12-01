// The client specs the Stryker run leaves out, each rule with its reason. Read
// by src/DM.Web.Client/vitest.stryker.config.mjs; here and not in that file so
// that the changes job tests the rules without the client's packages.
//
// Stryker writes the instrumented copy of every mutated file over the source
// (inPlace) and switches mutants at run time. A spec it cannot run against
// that, or that fails on it in the initial run, aborts the whole run before
// any mutant.

import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

const RULES = [
  // Reads files from disk: the text on disk is the same for every mutant, so
  // such a spec cannot kill one through what it reads, and the gates among
  // them (size, duplication, comment language) fail on the instrumented text.
  /from\s+["'](?:node:)?fs["']/,
  // Times the code: the instrumentation adds a switch and a coverage counter
  // to every expression, and the ratio of times across sizes then measures the
  // instrumentation (bbcodeProperties.spec.ts failed the first run on its
  // ratio). A file whose other tests are left out with it loses them for the
  // run; the cost is checked on every ordinary run all the same.
  /\bperformance\.now\(/,
  // Sets the time zone: under Stryker's vitest runner an assignment to
  // process.env.TZ inside the run does not reach the zone the dates use (the
  // worker fixes it once), so the spec reads the machine's clock and fails the
  // initial run (ChatPreview.spec.ts did). The ordinary run keeps the spec.
  /process\.env\.TZ\s*=(?!=)/,
];

/**
 * The specs under the client's src/ that a rule leaves out, by path from it.
 * The gates are not listed: the config leaves out their whole folder.
 */
export const leftOutSpecs = (src) =>
  readdirSync(src, { recursive: true })
    .map((file) => String(file).replaceAll("\\", "/"))
    .filter((file) => file.endsWith(".spec.ts") && !file.startsWith("gates/"))
    .filter((file) => {
      const text = readFileSync(join(src, file), "utf8");
      return RULES.some((rule) => rule.test(text));
    });
