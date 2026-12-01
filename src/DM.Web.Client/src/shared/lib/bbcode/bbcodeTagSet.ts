// The tag set of the editor's converter: the tags of each surface, their
// parameters, and the tree a text becomes once read. The tags and their
// places are the tag catalogue's, bbcodeTagCatalog.json, which the server
// embeds (BbTagCatalog).

import catalog from "./bbcodeTagCatalog.json";

/**
 * The surfaces of the server: common (comments and prose fields), post, info
 * (profiles, descriptions), message (the global chat), direct (private
 * messages, without [mod]) and hint (a game tag's description: [tip] only, no
 * visual mode, previewed by hintToHtml).
 */
export type BBCodeContext =
  "common" | "post" | "info" | "message" | "direct" | "hint";

/** The tags of the grammar: the names of the tag catalogue. */
export type TagName = keyof typeof catalog.tags;

/** What a tag of the catalogue is; a tag without a kind holds other nodes. */
interface CatalogTag {
  kind?: "single" | "verbatim" | "content" | "hiding";
  /** Drawn as a block of its own, ending its line. */
  block?: boolean;
  /** Its parameters and the kind of value of each, "text" or "size". */
  params?: Record<string, string>;
}

const TAGS: Record<string, CatalogTag> = catalog.tags as Record<
  string,
  CatalogTag
>;

/** The names of the tags of the catalogue one property picks. */
function tagsWhere(keep: (tag: CatalogTag) => boolean): Set<string> {
  return new Set(Object.keys(TAGS).filter((name) => keep(TAGS[name])));
}

/** The surface of the server each context is. */
export const CONTEXT_SURFACE = {
  common: "Comment",
  post: "GamePost",
  info: "Profile",
  message: "GlobalChatMessage",
  direct: "DirectMessage",
  hint: "Hint",
} as const satisfies Record<BBCodeContext, keyof typeof catalog.surfaces>;

/** One value for each context. */
function perContext<T>(
  make: (context: BBCodeContext) => T,
): Record<BBCodeContext, T> {
  return {
    common: make("common"),
    post: make("post"),
    info: make("info"),
    message: make("message"),
    direct: make("direct"),
    hint: make("hint"),
  };
}

/** The tags each context declares; [noparse] everywhere, [tip] in the hint alone. */
export const CONTEXT_TAGS: Record<BBCodeContext, readonly string[]> =
  perContext((context) => catalog.surfaces[CONTEXT_SURFACE[context]]);

/** Hiding markup, read on every surface so that its content is never shown as text. */
const HIDING_TAGS = tagsWhere((tag) => tag.kind === "hiding");

/** The tags each context reads: those it declares, and hiding markup, as the server does. */
export const READ_TAGS: Record<BBCodeContext, ReadonlySet<string>> = perContext(
  (context) => new Set([...CONTEXT_TAGS[context], ...HIDING_TAGS]),
);

/** Every tag of the content surfaces: the markup check and a caller with no context. */
export const ALL_TAGS: ReadonlySet<string> = new Set(
  (Object.keys(CONTEXT_TAGS) as BBCodeContext[])
    .filter((context) => context !== "hint")
    .flatMap((context) => CONTEXT_TAGS[context]),
);

/** A tag missing here takes none. An image has no alt: text nobody sees hides insults. */
export const TAG_PARAMS: Partial<Record<TagName, readonly string[]>> =
  Object.fromEntries(
    Object.entries(TAGS)
      .filter(([, tag]) => tag.params)
      .map(([name, tag]) => [name, Object.keys(tag.params ?? {})]),
  );

/** Parameters whose value is a size in pixels. */
export const NUMBER_PARAMS: ReadonlySet<string> = new Set(
  Object.values(TAGS).flatMap((tag) =>
    Object.entries(tag.params ?? {})
      .filter(([, kind]) => kind === "size")
      .map(([param]) => param),
  ),
);

/**
 * The largest size in pixels an image takes. A size is a bound, and no screen
 * is this wide, so a larger one would bound nothing. The server holds the same
 * number (ParameterLimits.MaxPixels), ClientFieldLimitsShould holds the two equal.
 */
export const MAX_PIXELS = 9999;

/** A size in pixels: a whole number from 1 to MAX_PIXELS, written without zeros ahead. */
export function isPixels(value: string): boolean {
  return /^[1-9]\d*$/.test(value) && Number(value) <= MAX_PIXELS;
}

/** The tags drawn as a block of their own in the visual mode. */
export const BLOCK_TAGS: ReadonlySet<string> = tagsWhere((tag) => !!tag.block);

/**
 * Tags whose content is one value (an address, a login, a [tip] word), read at
 * their closing tag (bbcodeContentTags.ts).
 */
export const CONTENT_TAGS: ReadonlySet<string> = tagsWhere(
  (tag) => tag.kind === "content",
);

/** Deeper is refused and shown as typed, as BbParser.TreeMaxDepth does. */
export const MAX_DEPTH = 512;

/** A tag that holds other nodes and has nothing of its own but its caption. */
export type ContainerTag = Exclude<
  TagName,
  "tab" | "noparse" | "img" | "link" | "mention" | "tip" | "private"
>;

/**
 * A text once read; a spelling that is not markup is text. open and close keep
 * a tag as typed for the way back.
 */
export type BbNode =
  | { t: "text"; s: string }
  | { t: "tab"; open: string }
  | {
      t: "verbatim";
      tag: "noparse";
      s: string;
      open: string;
      close: string;
    }
  | {
      t: "img";
      src: string;
      width: string | null;
      height: string | null;
      source: string;
    }
  | { t: "link"; href: string; text: string | null; source: string }
  | { t: "mention"; login: string; source: string }
  | {
      t: "tip";
      /** The word, as typed. */
      word: string;
      /** The text it shows, as typed, or null for none. */
      text: string | null;
      /** The address of the picture it shows, trimmed, or null for none. */
      img: string | null;
      source: string;
    }
  | {
      t: "private";
      value: string | null;
      open: string;
      /** null for a block its closing tag never ended. */
      close: string | null;
      children: BbNode[];
    }
  | {
      t: "tag";
      tag: ContainerTag;
      caption: string | null;
      open: string;
      close: string;
      children: BbNode[];
    };
