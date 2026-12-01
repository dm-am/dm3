/**
 * @vitest-environment jsdom
 */

/**
 * What a screen reader and the Tab key can reach while a window is open: the
 * window, the toasts and the tooltips, and nothing of the page under it.
 */
import { afterEach, describe, it, expect } from "vitest";
import { defineComponent } from "vue";
import { mount } from "@vue/test-utils";
import { OVER_WINDOWS, usePageInert } from "./usePageInert";

/** A holder the test drives by hand, as a window does by opening and closing. */
const holder = () => {
  let inert!: ReturnType<typeof usePageInert>;
  const wrapper = mount(
    defineComponent({
      setup() {
        inert = usePageInert();
        return () => null;
      },
    }),
  );
  return { inert, wrapper };
};

/** Out of reach: the attribute in a browser, the property where jsdom has no reflection. */
const isInert = (el: Element) =>
  el.hasAttribute("inert") || (el as HTMLElement).inert === true;

const add = (parent: Element, html: string): HTMLElement => {
  const box = document.createElement("div");
  box.innerHTML = html;
  const el = box.firstElementChild as HTMLElement;
  parent.appendChild(el);
  return el;
};

/** The site as it stands in <body>: the application, a toast, a tooltip, a window. */
const site = () => {
  const app = add(
    document.body,
    `<div id="application"><div id="app"><div class="main"><button class="opener">Открыть</button></div><div class="modals"><div class="window"><button>Закрыть</button></div></div></div></div>`,
  );
  const toasts = add(
    document.body,
    `<div class="toast-container" ${OVER_WINDOWS}><button>Закрыть</button></div>`,
  );
  const host = add(
    document.body,
    `<div><div role="tooltip" ${OVER_WINDOWS}>Подсказка</div></div>`,
  );
  return {
    main: app.querySelector(".main") as HTMLElement,
    window: app.querySelector(".window") as HTMLElement,
    toasts,
    host,
    bubble: host.firstElementChild as HTMLElement,
  };
};

afterEach(() => {
  document.body.innerHTML = "";
});

describe("the page under a window", () => {
  it("is out of reach while the window is open, and back when it closes", () => {
    const { main, window } = site();
    const { inert } = holder();

    inert.hold(window);
    expect(isInert(main)).toBe(true);
    expect(isInert(window)).toBe(false);

    inert.release();
    expect(isInert(main)).toBe(false);
  });

  it("leaves the toasts and the tooltips in reach", () => {
    const { toasts, host, bubble, window } = site();
    const { inert } = holder();

    inert.hold(window);

    expect(isInert(toasts)).toBe(false);
    expect(isInert(host)).toBe(false);
    expect(isInert(bubble)).toBe(false);
  });

  it("keeps what was out of reach before the window out of reach after it", () => {
    const { main, window } = site();
    main.setAttribute("inert", "");
    const { inert } = holder();

    inert.hold(window);
    inert.release();

    expect(isInert(main)).toBe(true);
  });

  it("puts a window under a window out of reach, and gives it back when the upper one closes", () => {
    const { main, window } = site();
    const viewer = add(document.body, `<div class="viewer"></div>`);
    const lower = holder().inert;
    const upper = holder().inert;

    lower.hold(window);
    upper.hold(viewer);
    expect(isInert(window.closest("#application")!)).toBe(true);
    expect(isInert(viewer)).toBe(false);

    upper.release();
    expect(isInert(window)).toBe(false);
    expect(isInert(window.closest("#application")!)).toBe(false);
    expect(isInert(main)).toBe(true);
  });

  it("is given back by a window that leaves with its screen", () => {
    const { main, window } = site();
    const { inert, wrapper } = holder();

    inert.hold(window);
    wrapper.unmount();

    expect(isInert(main)).toBe(false);
  });
});
