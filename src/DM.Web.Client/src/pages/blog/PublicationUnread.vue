<script setup lang="ts">
/**
 * Resolves the comments counter of a publication and the notification of a
 * new comment: the publication route at the page of the comment this reader
 * stopped at. A route of its own, since the publication page marks the
 * discussion read as soon as it loads.
 */
import { useRoute } from "vue-router";
import { blogApi } from "@/entities/blog";
import { useFirstUnreadLanding } from "@/shared/lib/composables/useFirstUnreadLanding";

const route = useRoute();
const blogId = String(route.params.id);
const pubId = String(route.params.pubId);

useFirstUnreadLanding(
  () => blogApi.getFirstUnreadPublicationComment(pubId),
  () => ({ name: "blog-publication", params: { id: blogId, pubId } }),
);
</script>

<template>
  <secondary-text>Ищем, где вы остановились...</secondary-text>
</template>
