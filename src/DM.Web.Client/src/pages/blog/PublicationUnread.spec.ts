/**
 * @vitest-environment jsdom
 */

/**
 * Where the counter of a publication's comments and the notification of a new
 * one lead: the page of the publication that holds the first comment the
 * reader has not read, with the comment's permalink; the publication itself
 * where there is nothing to land on. The page arithmetic is the topic's
 * (TopicUnread.spec.ts).
 */
import { describe, it, expect, beforeEach, afterEach, vi } from "vitest";
import { enableAutoUnmount, flushPromises } from "@vue/test-utils";
import { createPinia, setActivePinia } from "pinia";
import { useAuthStore } from "@/shared/stores";
import { blogApi } from "@/entities/blog";
import { mountPage } from "@/shared/lib/testing/mountPage";
import PublicationUnread from "./PublicationUnread.vue";

enableAutoUnmount(afterEach);

async function landing(answer: unknown) {
  const pinia = createPinia();
  setActivePinia(pinia);
  useAuthStore().user = { settings: { pageSize: 10 } } as never;
  const asked = vi
    .spyOn(blogApi, "getFirstUnreadPublicationComment")
    .mockResolvedValue(answer as never);
  const { router } = await mountPage(
    PublicationUnread,
    "/blogs/zapiski~iJkL/feed/pub-guid/unread",
    {
      routes: [
        ["blog-publication-unread", "/blogs/:id/feed/:pubId/unread"],
        ["blog-publication", "/blogs/:id/feed/:pubId"],
      ],
      pinia,
    },
  );
  await flushPromises();
  expect(asked).toHaveBeenCalledWith("pub-guid");
  const { name, params, query, hash } = router.currentRoute.value;
  return { name, params, query, hash };
}

// The blog keeps the form the address came with.
const PUBLICATION = {
  name: "blog-publication",
  params: { id: "zapiski~iJkL", pubId: "pub-guid" },
  query: {},
  hash: "",
};

describe("PublicationUnread", () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  it("lands on the page holding the first unread comment", async () => {
    const target = await landing({
      data: { resource: { commentId: "c-7", commentNumber: 25 } },
      error: null,
    });

    expect(target).toEqual({
      ...PUBLICATION,
      query: { number: "3" },
      hash: "#comment-c-7",
    });
  });

  it("opens the publication itself where there is no comment to land on", async () => {
    const target = await landing({ data: { resource: {} }, error: null });

    expect(target).toEqual(PUBLICATION);
  });

  it("opens the publication itself when the request failed", async () => {
    const target = await landing({
      data: null,
      error: { status: 500, title: "" },
    });

    expect(target).toEqual(PUBLICATION);
  });
});
