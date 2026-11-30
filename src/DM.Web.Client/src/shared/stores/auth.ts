/**
 * Authentication store
 * @module shared/stores/auth
 *
 * Global authentication state. Used across all layers.
 * Holds who the viewer is, persists it and keeps browser tabs in step.
 *
 * State only, by design: signing in, signing out and refreshing the viewer are
 * account endpoints, and a store in `shared` calling those would put domain
 * knowledge in the layer every other layer may import. Those live in
 * entities/user (`session.ts`) and come back in through `updateUser`.
 */
import { defineStore } from "pinia";
import type { User } from "@/shared/api/models/common/user";
import { ref, computed, onScopeDispose } from "vue";
import { useUiStore } from "./ui";

const userKey = "user";

// Initialize user from localStorage immediately when creating the store
// This allows components to react instantly without waiting for API.
// A corrupted value (manual edit, partial write, schema drift) must not crash
// app startup — clear the bad key and start as a guest.
function readStoredUser(): User | null {
  const stored = localStorage.getItem(userKey);
  if (!stored) return null;
  try {
    return JSON.parse(stored) as User;
  } catch {
    localStorage.removeItem(userKey);
    return null;
  }
}

export const useAuthStore = defineStore("auth", () => {
  const user = ref<User | null>(readStoredUser());

  /**
   * The session ended without a sign-out of this tab: it expired, or another
   * tab signed out. A form left after that keeps nothing by asking.
   */
  const sessionLost = ref(false);

  /** The viewer's own sign-in or sign-out, and every refresh of the viewer. */
  function updateUser(newUser: User | null) {
    sessionLost.value = false;
    user.value = newUser;
    if (newUser === null) localStorage.removeItem(userKey);
    else localStorage.setItem(userKey, JSON.stringify(newUser));
    // The account offers a theme, it does not dictate one: the theme belongs to
    // the device, so the account value is taken only where the device has never
    // chosen.
    if (newUser) useUiStore().adoptAccountTheme(newUser.settings?.theme);
  }

  // A first sign-in on this device starts from the theme saved on the account.
  if (user.value) {
    useUiStore().adoptAccountTheme(user.value.settings?.theme);
  }

  const isAuthenticated = computed(() => user.value !== null);

  /** Drops the viewer whose session the server no longer knows. */
  function expire() {
    updateUser(null);
    sessionLost.value = true;
  }

  // Sync logout across browser tabs via localStorage events
  if (typeof window !== "undefined") {
    const onStorage = (e: StorageEvent) => {
      if (e.key === userKey && !e.newValue) {
        if (user.value) sessionLost.value = true;
        user.value = null;
      } else if (e.key === userKey && e.newValue) {
        sessionLost.value = false;
        try {
          user.value = JSON.parse(e.newValue);
          useUiStore().adoptAccountTheme(user.value?.settings?.theme);
        } catch {
          // Ignore malformed JSON
        }
      }
    };

    window.addEventListener("storage", onStorage);

    // The subscription belongs to this store instance and not to the window: a
    // setup store runs inside an effect scope that `$dispose` and app teardown
    // stop, so the listener goes away with the instance that registered it
    // instead of piling up on a window every later instance shares.
    onScopeDispose(() => window.removeEventListener("storage", onStorage));
  }

  return {
    user,
    isAuthenticated,
    sessionLost,
    updateUser,
    expire,
  };
});
