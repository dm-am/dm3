// Stryker for the client, run by .github/workflows/mutation.yml over the files
// changed since its last successful run, which it passes as --mutate. The
// workflow installs Stryker itself, so the client carries no dependency for a
// weekly job. A survivor is reported, never a failure: break is null.
//
// In place, on the disposable checkout of the job: in a sandbox copy under
// .stryker-tmp the specs that find the repository from their own location
// (docs, artifacts, scripts) land two levels short of it. The test run is
// vitest.stryker.config.mjs, which says which specs it leaves out and why.
export default {
  testRunner: "vitest",
  vitest: { configFile: "vitest.stryker.config.mjs" },
  inPlace: true,
  coverageAnalysis: "perTest",
  reporters: ["json", "html", "clear-text", "progress"],
  thresholds: { high: 80, low: 60, break: null },
};
