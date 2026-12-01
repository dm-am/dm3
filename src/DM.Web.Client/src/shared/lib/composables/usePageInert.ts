import { onBeforeUnmount } from "vue";

/**
 * The attribute of what stays in reach over every window: the toasts and the
 * tooltips, both drawn at the end of <body> and read while a window is open.
 */
export const OVER_WINDOWS = "data-over-windows";

/** The windows open right now, the upper last: only the upper one is in reach. */
const open: HTMLElement[] = [];

/** What this module made inert, and so is the only thing it gives back. */
let silenced: HTMLElement[] = [];

const isInert = (el: HTMLElement) => el.hasAttribute("inert") || el.inert;

/** Out of reach, unless it stays over windows; around what does inside it. */
function silence(el: HTMLElement) {
  if (el.hasAttribute(OVER_WINDOWS)) return;
  if (el.querySelector(`[${OVER_WINDOWS}]`)) {
    for (const child of Array.from(el.children)) silence(child as HTMLElement);
    return;
  }
  // Somebody else's, as the card under a question: theirs to give back.
  if (isInert(el)) return;
  el.setAttribute("inert", "");
  silenced.push(el);
}

/** Everything beside the window and beside each of its ancestors, up to <body>. */
function apply() {
  for (const el of silenced) el.removeAttribute("inert");
  silenced = [];
  let node: HTMLElement | undefined = open[open.length - 1];
  while (node && node !== document.body && node.parentElement) {
    const parent: HTMLElement = node.parentElement;
    for (const sibling of Array.from(parent.children))
      if (sibling !== node) silence(sibling as HTMLElement);
    node = parent;
  }
}

/**
 * Puts the page under a window out of reach of a screen reader and of focus,
 * as a native modal <dialog> does; the toasts and the tooltips stay. A window
 * over a window puts the lower one out of reach too, and gives it back on
 * close. Given back before the caret returns to the opener: an inert opener
 * takes no focus. Let go by a holder that unmounts.
 */
export function usePageInert() {
  let held: HTMLElement | null = null;

  const release = () => {
    if (!held) return;
    open.splice(open.indexOf(held), 1);
    held = null;
    apply();
  };

  const hold = (window: HTMLElement | null | undefined) => {
    if (!window || held === window) return;
    release();
    held = window;
    open.push(window);
    apply();
  };

  onBeforeUnmount(release);

  return { hold, release };
}
