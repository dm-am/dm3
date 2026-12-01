/**
 * @vitest-environment jsdom
 */

/**
 * The page under a window of the library's tier, as a screen reader meets it:
 * out of reach while the window's focus trap holds the caret, the guest card's
 * too, and back as the trap lets go, before it hands the caret to the opener.
 */
import { afterEach, describe, it, expect, vi } from "vitest";
import { defineComponent, h } from "vue";
import { enableAutoUnmount, mount } from "@vue/test-utils";
import Dialog from "./Dialog.vue";

/** The hooks the window hands the library's focus trap, read off the last render. */
const library = vi.hoisted(() => ({
  trap: undefined as
    { onPostActivate: () => void; onDeactivate: () => void } | undefined,
}));

// The library as far as the trap goes: its root carries the window's attributes.
vi.mock("vue-final-modal", () => ({
  VueFinalModal: defineComponent({
    props: { focusTrap: { type: Object, default: undefined } },
    setup:
      (props, { slots }) =>
      () => {
        library.trap = props.focusTrap as typeof library.trap;
        return h("div", slots.default?.());
      },
  }),
}));

enableAutoUnmount(afterEach);

afterEach(() => {
  document.body.innerHTML = "";
});

/** The page, and a window open over it with the caret inside, its trap active. */
const opened = (auto: boolean) => {
  const page = document.body.appendChild(document.createElement("div"));
  const w = mount(Dialog, {
    attachTo: document.body,
    props: { auto },
    slots: { default: "<input />" },
  });
  (w.get("input").element as HTMLElement).focus();
  library.trap?.onPostActivate();
  return { page, w };
};

describe.each([
  ["a window with a form", false],
  ["the guest card", true],
])("the page under %s", (_, auto) => {
  it("is out of reach while the trap holds the caret, and back as it lets go", () => {
    const { page, w } = opened(auto);
    expect(page.hasAttribute("inert")).toBe(true);
    expect(w.element.closest("[inert]")).toBeNull();

    library.trap?.onDeactivate();
    expect(page.hasAttribute("inert")).toBe(false);
  });

  it("is given back by a window that leaves with its screen", () => {
    const { page, w } = opened(auto);

    w.unmount();

    expect(page.hasAttribute("inert")).toBe(false);
  });
});
