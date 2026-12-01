<script setup lang="ts">
/**
 * Resolves the comments counter: the server names the comment this reader
 * stopped at, and the page replaces itself with the topic route at its page and
 * "#comment-{id}". A route of its own, since the topic page marks the topic
 * read as soon as it loads.
 */
import { useRoute } from "vue-router";
import { forumApi } from "@/entities/forum";
import { useFirstUnreadLanding } from "@/shared/lib/composables/useFirstUnreadLanding";

const route = useRoute();
const alias = String(route.params.alias);
const num = Number(route.params.num);

useFirstUnreadLanding(
  () => forumApi.getFirstUnreadComment(alias, num),
  () => ({ name: "topic", params: { alias, num } }),
);
</script>

<template>
  <secondary-text>Ищем, где вы остановились...</secondary-text>
</template>
