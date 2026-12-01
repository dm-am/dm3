/**
 * @vitest-environment jsdom
 */

/**
 * Half an hour of a character sheet, and a link in the sidebar that is on every
 * page of a game. The navigation was instant and silent and the sheet came back
 * empty; the client had no onBeforeRouteLeave and no beforeunload at all.
 *
 * A real router is used here, because the guard registers against the matched
 * route record and a stub would prove nothing about that.
 */
import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import { defineComponent, h } from "vue";
import { flushPromises, mount } from "@vue/test-utils";
import { createMemoryHistory, createRouter, RouterView } from "vue-router";
import { createPinia, setActivePinia } from "pinia";
import { useAuthStore } from "@/shared/stores";
import UnsavedChangesGuard from "./UnsavedChangesGuard.vue";

const Guarded = defineComponent({
  props: { dirty: { type: Boolean, required: true } },
  setup(props) {
    return () => h(UnsavedChangesGuard, { dirty: props.dirty, ref: "guard" });
  },
});

const Elsewhere = defineComponent({ setup: () => () => h("div", "elsewhere") });

async function mountAt(dirty: boolean) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: "/form", component: Guarded, props: { dirty } },
      { path: "/elsewhere", component: Elsewhere },
    ],
  });
  router.push("/form");
  await router.isReady();

  // RouterView the component, not the string "router-view": h() with a string
  // builds a plain element, and the route component under it never mounts.
  const wrapper = mount(defineComponent({ setup: () => () => h(RouterView) }), {
    global: { plugins: [router] },
  });
  await flushPromises();

  return { router, wrapper };
}

/** Presses a button of the question, which stands in <body>. */
function press(selector: string) {
  document.body.querySelector<HTMLButtonElement>(selector)!.click();
}

/** A viewer with a live session, the one a guarded form is written by. */
function signIn() {
  localStorage.setItem(
    "user",
    JSON.stringify({ id: "user-1", username: "SolohinLex" }),
  );
  setActivePinia(createPinia());
  // Created now so its storage listener is the one a case disposes.
  return useAuthStore();
}

describe("UnsavedChangesGuard", () => {
  let auth: ReturnType<typeof useAuthStore>;

  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    auth = signIn();
  });

  // The store listens to storage events on the shared window; a listener left
  // behind would answer the cases that follow.
  afterEach(() => auth.$dispose());

  it("lets a clean form go without a word", async () => {
    const { router } = await mountAt(false);

    await router.push("/elsewhere");

    expect(router.currentRoute.value.path).toBe("/elsewhere");
  });

  it("holds the navigation and stays when the answer is no", async () => {
    const { router } = await mountAt(true);

    const leaving = router.push("/elsewhere");
    await flushPromises();
    expect(router.currentRoute.value.path).toBe("/form");

    press(".dialog-btn-cancel");
    await leaving;
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/form");
  });

  it("lets the navigation through when the answer is yes", async () => {
    const { router } = await mountAt(true);

    const leaving = router.push("/elsewhere");
    await flushPromises();

    press(".dialog-btn-submit");
    await leaving;
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/elsewhere");
  });

  /**
   * The session ended without a word from this tab: the form cannot be sent
   * any more, so the question keeps nothing and only stands between the writer
   * and the sign-in. Leaving goes on as after a yes; the editor keeps its draft
   * as on any leave.
   */
  it("leaves without the question once the session has expired", async () => {
    const { router } = await mountAt(true);

    useAuthStore().expire();
    // Not awaited: a question asked would hold the push forever.
    void router.push("/elsewhere");
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/elsewhere");
  });

  it("leaves without the question once another tab has signed out", async () => {
    const { router } = await mountAt(true);

    localStorage.removeItem("user");
    window.dispatchEvent(
      new StorageEvent("storage", { key: "user", newValue: null }),
    );
    void router.push("/elsewhere");
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/elsewhere");
  });

  /** A sign-in after the expiry gives the form a live session again. */
  it("asks again once the writer has signed in after the expiry", async () => {
    const { router } = await mountAt(true);

    useAuthStore().expire();
    useAuthStore().updateUser({
      id: "user-1",
      username: "SolohinLex",
    } as never);
    void router.push("/elsewhere");
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/form");
    expect(document.body.textContent).toContain("Уйти со страницы?");
    press(".dialog-btn-cancel");
    await flushPromises();
  });

  it("asks again once another tab has signed in after signing out", async () => {
    const { router } = await mountAt(true);

    localStorage.removeItem("user");
    window.dispatchEvent(
      new StorageEvent("storage", { key: "user", newValue: null }),
    );
    const viewer = JSON.stringify({ id: "user-1", username: "SolohinLex" });
    localStorage.setItem("user", viewer);
    window.dispatchEvent(
      new StorageEvent("storage", { key: "user", newValue: viewer }),
    );
    void router.push("/elsewhere");
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/form");
    expect(document.body.textContent).toContain("Уйти со страницы?");
    press(".dialog-btn-cancel");
    await flushPromises();
  });

  /** The writer's own "Выйти" is a leave like any other and still asks. */
  it("still asks when the writer signs out in this tab", async () => {
    const { router } = await mountAt(true);

    useAuthStore().updateUser(null);
    void router.push("/elsewhere");
    await flushPromises();

    expect(router.currentRoute.value.path).toBe("/form");
    expect(document.body.textContent).toContain("Уйти со страницы?");
    press(".dialog-btn-cancel");
    await flushPromises();
  });
});
