/**
 * @vitest-environment jsdom
 */

/**
 * The host of the one anchored bubble stays at the end of <body> between
 * bubbles, and a window opened meanwhile must not put it out of reach: the
 * next bubble, over a hidden block in the reference window, is drawn into it.
 */
import { describe, expect, it } from "vitest";
import { OVER_WINDOWS } from "@/shared/lib/composables/usePageInert";
import { hideAnchoredTooltip, showAnchoredTooltip } from "./anchoredTooltip";

describe("the host of the anchored bubble", () => {
  it("stays in reach over a window while it holds no bubble", () => {
    const owner = {};
    showAnchoredTooltip({
      text: "Видят: Ассоль",
      anchor: () => new DOMRect(0, 0, 10, 10),
      owner,
    });
    hideAnchoredTooltip(owner);

    const host = document.body.lastElementChild as HTMLElement;
    expect(host.hasAttribute(OVER_WINDOWS)).toBe(true);
  });
});
