<script setup lang="ts">
// The browser's own question for a closed or reloaded tab allows no custom text, so none is written.
import { onBeforeUnmount, onMounted, ref } from "vue";
import { onBeforeRouteLeave } from "vue-router";
import { useAuthStore } from "@/shared/stores";
import ConfirmDialog from "../ConfirmDialog/ConfirmDialog.vue";

const props = defineProps<{
  /** True while the form holds input that leaving would discard. */
  dirty: boolean;
}>();

const auth = useAuthStore();
const show = ref(false);
let decide: ((leave: boolean) => void) | null = null;

// Once the session has ended without the writer's own sign-out the form cannot
// be sent, so the question keeps nothing and only stands between the writer and
// the sign-in. Drafts are kept by the editor as on any leave. The writer's own
// sign-out still asks: it is a leave they chose.
onBeforeRouteLeave(() => {
  if (!props.dirty || auth.sessionLost) return true;
  show.value = true;
  return new Promise<boolean>((resolve) => {
    decide = resolve;
  });
});

function answer(leave: boolean) {
  show.value = false;
  decide?.(leave);
  decide = null;
}

// preventDefault is what asks it.
function warnOnUnload(event: BeforeUnloadEvent) {
  if (!props.dirty) return;
  event.preventDefault();
}

onMounted(() => window.addEventListener("beforeunload", warnOnUnload));
onBeforeUnmount(() => window.removeEventListener("beforeunload", warnOnUnload));
</script>

<template>
  <ConfirmDialog
    :show="show"
    title="Уйти со страницы?"
    message="Введенное на этой странице не сохранится"
    confirm-label="Уйти"
    @confirm="answer(true)"
    @cancel="answer(false)"
  />
</template>
