// The test run of stryker.config.mjs: vite.config.ts without the gates and the
// specs Stryker cannot run against its instrumented code. The rules, each with
// its reason, are in scripts/mutation/clientSpecs.mjs: the specs that read
// files from disk and the specs that time the code. Such a spec fails the
// initial run on the instrumented text or timing, which aborts the whole run.
// The ordinary run, vite.config.ts, keeps all of them.
import { fileURLToPath, URL } from "node:url";
import { configDefaults, defineConfig, mergeConfig } from "vitest/config";
import { leftOutSpecs } from "../../scripts/mutation/clientSpecs.mjs";
import baseConfig from "./vite.config";

const SRC = fileURLToPath(new URL("./src", import.meta.url));

export default mergeConfig(
  baseConfig,
  defineConfig({
    test: {
      exclude: [...configDefaults.exclude, "gates/**", ...leftOutSpecs(SRC)],
    },
  }),
);
