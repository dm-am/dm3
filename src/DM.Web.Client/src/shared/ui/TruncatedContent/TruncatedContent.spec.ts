/**
 * @vitest-environment jsdom
 *
 * TruncatedContent — line-box snapped clamp regression suite.
 *
 * THE INVARIANT UNDER TEST: the collapsed hard cut must never slice a text
 * line in half. `maxHeight` is a budget; the applied clamp is snapped DOWN to
 * the bottom of the last REAL line box that fits within the budget — measured
 * from the rendered line boxes, NOT from an assumed uniform grid.
 *
 * These tests exist because a uniform-grid clamp (offsetTop + n * lineHeight)
 * silently sliced the last visible line when inter-paragraph margins or mixed
 * line-heights shifted the real lines off the assumed grid (a 150px budget
 * snapped to 140 while the real line ran 130-150 -> 10px peek).
 *
 * jsdom performs no layout, so each mount mocks Range.prototype.getClientRects
 * to feed the component a synthetic set of line boxes. The content box is
 * pinned to top: 0 (jsdom's getBoundingClientRect default), so each rect's
 * `bottom` is exactly the y-from-the-box-top the component reads.
 */
import { describe, it, expect, vi, afterEach } from "vitest";
import { mount, flushPromises } from "@vue/test-utils";
import { nextTick } from "vue";
import TruncatedContent from "./TruncatedContent.vue";
import { registerExpandable } from "@/shared/lib/composables/useExpandableRegistry";

// The registry is a module-scoped singleton every mounted expandable shares.
// Stub the named imports the component uses.
vi.mock("@/shared/lib/composables/useExpandableRegistry", () => ({
  registerExpandable: vi.fn(() => vi.fn()),
  notifyExpandableChanged: vi.fn(),
  refreshExpandableStates: vi.fn(),
}));

const registerExpandableMock = vi.mocked(registerExpandable);

const originalGetClientRects = Range.prototype.getClientRects;
afterEach(() => {
  Range.prototype.getClientRects = originalGetClientRects;
});

function mockScrollHeight(el: Element, value: number): void {
  Object.defineProperty(el, "scrollHeight", { value, configurable: true });
}

/** One synthetic line box: `bottom` is its y from the content-box top. */
type Line = { bottom: number; height?: number };

/** Uniform grid of `count` line boxes of `lineHeight`, first line's top at
 * `start`. */
function grid(count: number, lineHeight: number, start = 0): Line[] {
  return Array.from({ length: count }, (_, i) => ({
    bottom: start + (i + 1) * lineHeight,
    height: lineHeight,
  }));
}

function toRects(lines: Line[]): DOMRectList {
  return lines.map((l) => ({
    top: l.bottom - (l.height ?? 20),
    bottom: l.bottom,
    height: l.height ?? 20,
    width: 120,
  })) as unknown as DOMRectList;
}

/** Feeds the line boxes every later measurement reads; returns the spy. */
function setLines(lines: Line[]) {
  const rects = toRects(lines);
  const getClientRects = vi.fn(() => rects);
  Range.prototype.getClientRects = getClientRects;
  return getClientRects;
}

/** The layout width of the content box: jsdom has none, and its rects sit at top 0. */
function setWidth(el: HTMLElement, width: number): void {
  el.getBoundingClientRect = () =>
    ({ top: 0, bottom: 0, left: 0, right: width, width, height: 0 }) as DOMRect;
}

interface MountOptions {
  /** Mocked natural content height (jsdom performs no layout). */
  scrollHeight: number;
  /** Synthetic line boxes fed to Range.getClientRects. Empty = no measurable
   * text (media-only / no layout) — the raw budget applies. */
  lines: Line[];
  maxHeight?: number;
  truncatable?: boolean;
  slot?: string;
  /** The content box width; given, the block is attached to the document, as a window resize skips a
   * detached one. */
  width?: number;
}

// Unmounted after each test: a block left mounted keeps answering the resize events of the next ones.
const mounted: ReturnType<typeof mount>[] = [];
afterEach(() => {
  mounted.splice(0).forEach((w) => w.unmount());
});

async function mountTruncated({
  scrollHeight,
  lines,
  maxHeight = 150,
  truncatable = true,
  slot = `<div>line-snapped content</div>`,
  width,
}: MountOptions) {
  // Set BEFORE mount — the line measurement runs during mount's nextTick.
  const getClientRects = setLines(lines);

  const wrapper = mount(TruncatedContent, {
    props: { truncatable, maxHeight },
    slots: { default: slot },
    attachTo: width === undefined ? undefined : document.body,
  });
  mounted.push(wrapper);
  const content = wrapper.find(".truncated-content").element as HTMLElement;
  mockScrollHeight(content, scrollHeight);
  if (width !== undefined) setWidth(content, width);
  await flushPromises();
  await nextTick();
  return { wrapper, content, getClientRects };
}

async function endTransition(content: HTMLElement): Promise<void> {
  const end = new Event("transitionend");
  Object.defineProperty(end, "propertyName", { value: "max-height" });
  content.dispatchEvent(end);
  await flushPromises();
  await nextTick();
}

/** The handle the component registered last, as "Свернуть все" calls it. */
function lastHandle() {
  const handle = registerExpandableMock.mock.calls.at(-1)?.[0];
  expect(handle).toBeDefined();
  return handle;
}

function expandButton(wrapper: ReturnType<typeof mount>) {
  return wrapper.find(".truncated-expand-button");
}

describe("TruncatedContent line-box snapping", () => {
  it("does not truncate content that fits the budget", async () => {
    // 5 lines, all within the 150px budget — nothing overflows.
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 100,
      lines: grid(5, 20),
    });
    expect(expandButton(wrapper).exists()).toBe(false);
    expect(content.style.maxHeight).toBe("");
  });

  it("snaps the collapsed clamp to the last line that fits (uniform grid)", async () => {
    // 20px lines, 150px budget: line 8 runs 140-160 (overflows), so the clamp
    // stops at line 7's bottom = 140.
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 400,
      lines: grid(20, 20),
    });
    expect(expandButton(wrapper).exists()).toBe(true);
    expect(content.style.maxHeight).toBe("140px");
    expect(content.style.getPropertyValue("--truncated-max-h")).toBe("140px");
  });

  it("snaps past an inter-block margin without slicing a line (the peek regression)", async () => {
    // The real bug: a paragraph margin shifts later lines off the first-line
    // grid. Lines: 6 x 20px (bottoms 20..120), then a 10px margin gap, then
    // the next paragraph runs 130-150, 150-170. A uniform-grid clamp would
    // stop at 140 and slice the 130-150 line in half (10px peek). The real
    // line box at 130-150 fits the 150px budget, so the clamp must be 150.
    const lines: Line[] = [...grid(6, 20), { bottom: 150 }, { bottom: 170 }];
    const { content } = await mountTruncated({ scrollHeight: 400, lines });
    expect(content.style.maxHeight).toBe("150px");
  });

  it("adapts to the measured line-height (24px lines -> 144px)", async () => {
    // floor budget onto real 24px line boxes: last fitting bottom = 144.
    const { content } = await mountTruncated({
      scrollHeight: 400,
      lines: grid(10, 24),
    });
    expect(content.style.maxHeight).toBe("144px");
  });

  it("does not truncate for a sub-line overflow beyond the last line", async () => {
    // 7 lines end at 140 (all within budget); the natural height is 155px
    // (a trailing margin), but there is no NEXT line box — truncating would
    // hide only whitespace behind the button. Must render fully.
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 155,
      lines: grid(7, 20),
    });
    expect(expandButton(wrapper).exists()).toBe(false);
    expect(content.style.maxHeight).toBe("");
  });

  it("truncates when a whole line lies beyond the clamp", async () => {
    // 8 lines (bottoms 20..160): line 8 (140-160) overflows the 150 budget,
    // clamp = line 7 bottom = 140.
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 160,
      lines: grid(8, 20),
    });
    expect(expandButton(wrapper).exists()).toBe(true);
    expect(content.style.maxHeight).toBe("140px");
  });

  it("falls back to the raw budget when there is no measurable text", async () => {
    // Media-only content / no layout: no line boxes -> raw budget clamp.
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 400,
      lines: [],
    });
    expect(expandButton(wrapper).exists()).toBe(true);
    expect(content.style.maxHeight).toBe("150px");
  });

  it("re-snaps when the budget prop changes", async () => {
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 400,
      lines: grid(20, 20),
    });
    expect(content.style.maxHeight).toBe("140px");
    // 90px budget on the 20px grid: last fitting line bottom = 80.
    await wrapper.setProps({ maxHeight: 90 });
    await flushPromises();
    await nextTick();
    expect(content.style.maxHeight).toBe("80px");
  });

  it("expands to the natural height and collapses back to the snapped clamp", async () => {
    const { wrapper, content } = await mountTruncated({
      scrollHeight: 400,
      lines: grid(20, 20),
    });

    // Expand: animation target is the natural (scroll) height.
    await expandButton(wrapper).trigger("click");
    await flushPromises();
    await nextTick();
    expect(content.style.maxHeight).toBe("400px");
    expect(expandButton(wrapper).exists()).toBe(false);

    // End of the expand transition releases the constraint entirely.
    await endTransition(content);
    expect(content.style.maxHeight).toBe("none");

    // Collapse (via the expand-all registry handle, as ScrollNav does):
    // the animation target is the SNAPPED clamp, not the raw budget.
    lastHandle()?.collapse();
    await flushPromises();
    await nextTick();
    expect(content.style.maxHeight).toBe("140px");
  });
});

// A window resize after load (maximize, devtools, zoom) rewraps the text, and the clamp measured at the
// old width runs through a line. The window and not the element: a scrollbar the clamp toggles in a
// scrolling list changes the block's width but never the window's.
describe("TruncatedContent after a window resize", () => {
  const NARROW = 608;
  const WIDE = 1162;
  // The wider layout: one paragraph line fewer moves the later lines up by 20, so their bottoms are 108,
  // 128, 148 and the 140px clamp of the narrow layout runs through the 128-148 line.
  const wideLines: Line[] = [
    ...grid(5, 20),
    { bottom: 108 },
    { bottom: 128 },
    { bottom: 148 },
    { bottom: 168 },
  ];

  const mountAt = (width: number, more: Partial<MountOptions> = {}) =>
    mountTruncated({ scrollHeight: 400, lines: grid(20, 20), width, ...more });

  async function resizeWindow(): Promise<void> {
    window.dispatchEvent(new Event("resize"));
    await new Promise((r) => requestAnimationFrame(r));
    await flushPromises();
    await nextTick();
  }

  /** The text rewraps to `lines` at `width`, then the window resize event fires. */
  async function rewrap(content: HTMLElement, width: number, lines: Line[]) {
    const getClientRects = setLines(lines);
    setWidth(content, width);
    await resizeWindow();
    return getClientRects;
  }

  it("re-snaps a collapsed text block to the new line boxes", async () => {
    const { content } = await mountAt(NARROW);
    expect(content.style.maxHeight).toBe("140px");

    await rewrap(content, WIDE, wideLines);

    expect(content.style.maxHeight).toBe("148px");
  });

  // At browser zoom the width moves by fractions of a px and still rewraps a line.
  it("re-snaps on a sub-pixel width change", async () => {
    const { content } = await mountAt(608.4);

    await rewrap(content, 607.6, wideLines);

    expect(content.style.maxHeight).toBe("148px");
  });

  it("measures once per frame however many resize events arrive", async () => {
    const { content } = await mountAt(NARROW);
    const getClientRects = setLines(wideLines);
    const request = vi.spyOn(globalThis, "requestAnimationFrame");
    try {
      // A dragged window edge: another width at every event.
      for (let i = 4; i >= 0; i--) {
        setWidth(content, WIDE - i);
        window.dispatchEvent(new Event("resize"));
      }
      expect(request).toHaveBeenCalledTimes(1);
    } finally {
      request.mockRestore();
    }
    await new Promise((r) => requestAnimationFrame(r));
    await nextTick();

    // One text node, so one range read per measurement.
    expect(getClientRects).toHaveBeenCalledTimes(1);
    expect(content.style.maxHeight).toBe("148px");
  });

  // The block's own scrollbar in an overflow-y: auto list: its width changes, the window's does not.
  it("does not re-measure on a width change without a window resize", async () => {
    const observer = vi.fn();
    vi.stubGlobal("ResizeObserver", observer);
    try {
      const { content } = await mountAt(NARROW);
      const getClientRects = setLines(wideLines);
      setWidth(content, 594);
      await new Promise((r) => requestAnimationFrame(r));
      await flushPromises();

      expect(observer).not.toHaveBeenCalled();
      expect(getClientRects).not.toHaveBeenCalled();
      expect(content.style.maxHeight).toBe("140px");
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("does not re-measure when the width is the measured one", async () => {
    const { content } = await mountAt(NARROW);

    const getClientRects = await rewrap(content, NARROW, wideLines);

    expect(getClientRects).not.toHaveBeenCalled();
    expect(content.style.maxHeight).toBe("140px");
  });

  // A hidden block (display: none, a closed tab) has no layout to measure.
  it("skips a block of width 0 and keeps its measured width", async () => {
    const { content } = await mountAt(NARROW);

    const atZero = await rewrap(content, 0, wideLines);
    expect(atZero).not.toHaveBeenCalled();
    expect(content.style.maxHeight).toBe("140px");

    // Back at the measured width: nothing rewrapped, so nothing to measure.
    const back = await rewrap(content, NARROW, grid(20, 20));
    expect(back).not.toHaveBeenCalled();
  });

  it("skips a block no longer in the document", async () => {
    const { wrapper, content } = await mountAt(NARROW);
    wrapper.element.remove();

    const getClientRects = await rewrap(content, WIDE, wideLines);

    expect(getClientRects).not.toHaveBeenCalled();
    expect(content.style.maxHeight).toBe("140px");
  });

  // Wide enough for the whole text: it ends below the budget, and the content shrinks with it.
  const FITTING = 1500;
  async function rewrapToFit(content: HTMLElement): Promise<void> {
    mockScrollHeight(content, 100);
    await rewrap(content, FITTING, grid(5, 20));
  }
  async function rewrapToOverflow(content: HTMLElement): Promise<void> {
    mockScrollHeight(content, 400);
    await rewrap(content, NARROW, grid(20, 20));
  }

  it("collapses a truncated block again after a width where it fitted", async () => {
    const { wrapper, content } = await mountAt(NARROW);

    await rewrapToFit(content);
    expect(expandButton(wrapper).exists()).toBe(false);
    expect(content.style.maxHeight).toBe("");

    await rewrapToOverflow(content);
    expect(expandButton(wrapper).exists()).toBe(true);
    expect(content.style.maxHeight).toBe("140px");
  });

  // The reader never saw it collapsed, so a resize must not hide what is on the screen.
  it("leaves a block that fitted from the start as it is", async () => {
    const { wrapper, content } = await mountAt(NARROW, {
      scrollHeight: 100,
      lines: grid(5, 20),
    });
    mockScrollHeight(content, 400);

    const getClientRects = await rewrap(content, 300, grid(20, 20));

    expect(getClientRects).not.toHaveBeenCalled();
    expect(expandButton(wrapper).exists()).toBe(false);
    expect(content.style.maxHeight).toBe("");
  });

  async function collapseByBulk(content: HTMLElement): Promise<void> {
    lastHandle()?.collapse();
    await flushPromises();
    await nextTick();
    expect(content.style.maxHeight).not.toBe("none");
  }

  async function expand(wrapper: ReturnType<typeof mount>): Promise<void> {
    await expandButton(wrapper).trigger("click");
    await flushPromises();
    await nextTick();
  }

  // A text block has the same line boxes expanded and collapsed, so the collapse runs straight to the new clamp.
  it("collapses to the clamp of the width it was resized to while expanded", async () => {
    const { wrapper, content } = await mountAt(NARROW);
    await expand(wrapper);
    await endTransition(content);

    await rewrap(content, WIDE, wideLines);
    expect(content.style.maxHeight).toBe("none");

    await collapseByBulk(content);
    expect(content.style.maxHeight).toBe("148px");
  });

  it("keeps an expanded block expanded through a width where it fits", async () => {
    const { wrapper, content } = await mountAt(NARROW);
    await expand(wrapper);
    await endTransition(content);

    // Nothing to collapse while it fits.
    const unregister = registerExpandableMock.mock.results.at(-1)?.value;
    await rewrapToFit(content);
    expect(unregister).toHaveBeenCalledTimes(1);

    const registered = registerExpandableMock.mock.calls.length;
    await rewrapToOverflow(content);
    expect(content.style.maxHeight).toBe("none");
    expect(expandButton(wrapper).exists()).toBe(false);
    expect(registerExpandableMock).toHaveBeenCalledTimes(registered + 1);
    expect(lastHandle()?.isExpanded()).toBe(true);

    await collapseByBulk(content);
    expect(content.style.maxHeight).toBe("140px");
  });

  // Measured in flight, a text that now fits would drop the clip and spill out of the running animation.
  it("measures at the end of an expand the window resized in", async () => {
    const { wrapper, content } = await mountAt(NARROW);
    await expand(wrapper);

    await rewrapToFit(content);
    expect(content.classList).toContain("truncatable");
    expect(content.style.maxHeight).toBe("400px");

    await endTransition(content);
    expect(content.classList).not.toContain("truncatable");
    expect(content.style.maxHeight).toBe("none");
  });

  it("measures at the end of a collapse the window resized in", async () => {
    const { wrapper, content } = await mountAt(NARROW);
    await expand(wrapper);
    await endTransition(content);
    await collapseByBulk(content);

    await rewrap(content, WIDE, wideLines);
    expect(content.style.maxHeight).toBe("140px");

    await endTransition(content);
    expect(content.style.maxHeight).toBe("148px");
  });

  // A picture, a video or a frame changes the collapsed layout (the shrink rule) in ways line boxes do not
  // describe: such a block keeps the clamp of its last measure, as before.
  for (const media of [
    `<img src="data:,">`,
    `<video></video>`,
    `<iframe></iframe>`,
  ]) {
    it(`keeps the clamp of a block with ${media}`, async () => {
      const { content } = await mountAt(NARROW, {
        slot: `<div>text ${media} text</div>`,
      });
      expect(content.style.maxHeight).toBe("140px");

      const getClientRects = await rewrap(content, WIDE, wideLines);

      expect(getClientRects).not.toHaveBeenCalled();
      expect(content.style.maxHeight).toBe("140px");
    });
  }

  it("keeps the clamp once the content gains a picture", async () => {
    const { content } = await mountAt(NARROW);
    // Inserted without a watchKey change.
    content.firstElementChild?.appendChild(document.createElement("img"));

    await rewrap(content, WIDE, wideLines);

    expect(content.style.maxHeight).toBe("140px");
  });

  it("does no measuring for a block that never truncates", async () => {
    const { content, getClientRects } = await mountAt(NARROW, {
      truncatable: false,
    });

    await rewrap(content, WIDE, wideLines);

    expect(getClientRects).not.toHaveBeenCalled();
    expect(Range.prototype.getClientRects).not.toHaveBeenCalled();
    expect(content.getAttribute("style")).toBeNull();
  });

  it("cancels a pending measure on unmount", async () => {
    const { wrapper } = await mountAt(NARROW);
    const request = vi.spyOn(globalThis, "requestAnimationFrame");
    const cancel = vi.spyOn(globalThis, "cancelAnimationFrame");
    try {
      window.dispatchEvent(new Event("resize"));
      const frame = request.mock.results[0]?.value;
      expect(frame).toBeDefined();

      mounted.splice(mounted.indexOf(wrapper), 1);
      wrapper.unmount();

      expect(cancel).toHaveBeenCalledWith(frame);
    } finally {
      request.mockRestore();
      cancel.mockRestore();
    }
  });

  it("removes its resize listener on unmount", async () => {
    const add = vi.spyOn(window, "addEventListener");
    const remove = vi.spyOn(window, "removeEventListener");
    try {
      const { wrapper } = await mountAt(NARROW);
      const listener = add.mock.calls.find(([type]) => type === "resize")?.[1];
      expect(listener).toBeDefined();

      mounted.splice(mounted.indexOf(wrapper), 1);
      wrapper.unmount();

      expect(remove).toHaveBeenCalledWith("resize", listener);
    } finally {
      add.mockRestore();
      remove.mockRestore();
    }
  });
});
