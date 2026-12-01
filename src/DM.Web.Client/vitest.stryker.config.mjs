// The test run of stryker.config.mjs: vite.config.ts without the specs that
// read files from disk. Stryker writes the instrumented copy of every mutated
// file over the source (inPlace) and switches mutants at run time, so the text
// on disk is the same for every mutant: such a spec cannot kill one through
// what it reads, and the gates among them (size, duplication, comment language)
// fail on the instrumented text in the initial run, which aborts the whole run.
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath, URL } from "node:url";
import { configDefaults, defineConfig, mergeConfig } from "vitest/config";
import baseConfig from "./vite.config";

const SRC = fileURLToPath(new URL("./src", import.meta.url));
const READS_DISK = /from\s+["'](?:node:)?fs["']/;

const diskReadingSpecs = readdirSync(SRC, { recursive: true })
  .map((file) => String(file).replaceAll("\\", "/"))
  .filter((file) => file.endsWith(".spec.ts") && !file.startsWith("gates/"))
  .filter((file) => READS_DISK.test(readFileSync(join(SRC, file), "utf8")));

export default mergeConfig(
  baseConfig,
  defineConfig({
    test: {
      exclude: [...configDefaults.exclude, "gates/**", ...diskReadingSpecs],
    },
  }),
);
