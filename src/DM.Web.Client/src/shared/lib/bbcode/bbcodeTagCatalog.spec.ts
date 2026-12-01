/**
 * The tag sets of the editor come from the tag catalogue the server embeds
 * (BbTagCatalogShould holds the server to the same file).
 */

import { describe, it, expect } from "vitest";
import catalog from "./bbcodeTagCatalog.json";
import {
  ALL_TAGS,
  BLOCK_TAGS,
  CONTENT_TAGS,
  CONTEXT_SURFACE,
  CONTEXT_TAGS,
  NUMBER_PARAMS,
  READ_TAGS,
  TAG_PARAMS,
  type BBCodeContext,
} from "./bbcodeTagSet";
import { readText } from "./bbcodeReader";

const tags: Record<
  string,
  { kind?: string; block?: boolean; params?: Record<string, string> }
> = catalog.tags;
const contexts = Object.keys(CONTEXT_SURFACE) as BBCodeContext[];
const named = (keep: (name: string) => boolean): string[] =>
  Object.keys(tags).filter(keep).sort();

describe("the tag catalogue", () => {
  it.each(contexts)(
    "gives the %s context the tags of its surface",
    (context) => {
      expect(CONTEXT_TAGS[context]).toEqual(
        catalog.surfaces[CONTEXT_SURFACE[context]],
      );
    },
  );

  it.each(contexts)(
    "reads hiding markup in the %s context, as the server does",
    (context) => {
      expect([...READ_TAGS[context]].sort()).toEqual(
        [
          ...new Set([
            ...CONTEXT_TAGS[context],
            ...named((name) => tags[name].kind === "hiding"),
          ]),
        ].sort(),
      );
    },
  );

  it("maps every surface of the server to one context", () => {
    expect(Object.values(CONTEXT_SURFACE).sort()).toEqual(
      Object.keys(catalog.surfaces).sort(),
    );
  });

  it("reads every tag of the content surfaces with no context", () => {
    expect([...ALL_TAGS].sort()).toEqual(
      [
        ...new Set(
          contexts
            .filter((context) => context !== "hint")
            .flatMap((context) => CONTEXT_TAGS[context]),
        ),
      ].sort(),
    );
  });

  it("declares the parameters, the blocks and the tags with content", () => {
    for (const name of Object.keys(tags)) {
      expect(TAG_PARAMS[name as keyof typeof TAG_PARAMS] ?? []).toEqual(
        Object.keys(tags[name].params ?? {}),
      );
    }
    expect([...BLOCK_TAGS].sort()).toEqual(named((name) => !!tags[name].block));
    expect([...CONTENT_TAGS].sort()).toEqual(
      named((name) => tags[name].kind === "content"),
    );
    expect([...NUMBER_PARAMS].sort()).toEqual(
      [
        ...new Set(
          Object.values(tags).flatMap((tag) =>
            Object.entries(tag.params ?? {})
              .filter(([, kind]) => kind === "size")
              .map(([param]) => param),
          ),
        ),
      ].sort(),
    );
  });

  it("reads a tag with content at its closing tag, whatever its name", () => {
    for (const name of CONTENT_TAGS) {
      const [node] = readText(`[${name}]a b[/${name}]`, new Set([name]), []);
      expect(node.t, `[${name}] with two words`).not.toBe("tag");
    }
  });
});
