import { onMounted } from "vue";
import { useRouter, type RouteLocationNamedRaw } from "vue-router";
import type {
  ApiResult,
  Envelope,
  FirstUnreadComment,
} from "@/shared/api/models/common";
import { usePaging } from "./usePaging";

/**
 * The hop of a discussion's counter: once mounted, asks the server for the
 * comment this reader stopped at and replaces itself with the discussion's
 * page holding it and "#comment-{id}", or with the discussion itself where
 * there is nothing to land on. A route of its own, since the discussion's page
 * marks it read as soon as it loads.
 *
 * @param find the server's answer about where the reader stopped
 * @param discussion the discussion's own route, without page and hash
 */
export function useFirstUnreadLanding(
  find: () => Promise<ApiResult<Envelope<FirstUnreadComment>>>,
  discussion: () => RouteLocationNamedRaw,
) {
  const router = useRouter();
  // The list asks for the reader's page size, so the page is computed with it.
  const { pageSize } = usePaging();

  onMounted(async () => {
    const base = discussion();
    const { data } = await find();
    const target = data?.resource;

    if (!target?.commentId) {
      router.replace(base);
      return;
    }

    const page = Math.ceil(target.commentNumber / pageSize.value);
    router.replace({
      ...base,
      query: page > 1 ? { number: String(page) } : {},
      hash: `#comment-${target.commentId}`,
    });
  });
}
