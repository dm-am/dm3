/**
 * @vitest-environment jsdom
 */

/**
 * The link of a notification names the publication only: the hop reads it for
 * its blog and lands on its page, or, for a new comment, on the hop to the
 * first comment the reader has not read.
 */
import { describe, it, expect, beforeEach, afterEach, vi } from "vitest";
import { enableAutoUnmount, flushPromises } from "@vue/test-utils";
import { blogApi } from "@/entities/blog";
import { mountPage } from "@/shared/lib/testing/mountPage";
import PublicationRedirect from "./PublicationRedirect.vue";

enableAutoUnmount(afterEach);

async function landing(address: string) {
  vi.spyOn(blogApi, "getPublication").mockResolvedValue({
    data: { resource: { id: "pub-guid", blogId: "blog-guid" } },
    error: null,
  } as never);
  const { router } = await mountPage(PublicationRedirect, address, {
    routes: [
      ["publication-redirect", "/publication/:pubId"],
      ["publication-unread-redirect", "/publication/:pubId/unread"],
      ["blog-publication", "/blogs/:id/feed/:pubId"],
      ["blog-publication-unread", "/blogs/:id/feed/:pubId/unread"],
    ],
  });
  await flushPromises();
  const { name, params } = router.currentRoute.value;
  return { name, params };
}

describe("PublicationRedirect", () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  it("lands on the publication", async () => {
    expect(await landing("/publication/pervaja~mNoP")).toEqual({
      name: "blog-publication",
      params: { id: "blog-guid", pubId: "pub-guid" },
    });
  });

  it("lands a new comment's link where the reader stopped", async () => {
    expect(await landing("/publication/pervaja~mNoP/unread")).toEqual({
      name: "blog-publication-unread",
      params: { id: "blog-guid", pubId: "pub-guid" },
    });
  });
});
