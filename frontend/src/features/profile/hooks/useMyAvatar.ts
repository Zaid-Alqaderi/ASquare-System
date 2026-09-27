"use client";

import { useEffect, useSyncExternalStore } from "react";
import { api } from "@/shared/lib/api";
import { forgetCachedImage } from "@/shared/hooks/useImageCache";

interface AvatarState {
  /** Object URL of the caller's avatar; null when none has been uploaded (or it could not be read). */
  url: string | null;
  loaded: boolean;
}

// One copy for the whole page: the top bar, the sidebar and the profile page all show the same picture, and saving a
// new one updates them together.
let state: AvatarState = { url: null, loaded: false };
let started = false;
const listeners = new Set<() => void>();

function publish(next: AvatarState) {
  if (state.url && state.url !== next.url) URL.revokeObjectURL(state.url);
  state = next;
  listeners.forEach((listener) => listener());
}

async function load() {
  try {
    const blob = await api.profiles.avatar();
    publish({ url: blob ? URL.createObjectURL(blob) : null, loaded: true });
  } catch {
    // Keep whatever is showing; the initials fallback covers a first-load failure.
    publish({ ...state, loaded: true });
  }
}

/** Uploads a new avatar (the backend overwrites the previous one) and refreshes every place that shows it. */
export async function saveMyAvatar(file: File) {
  await api.profiles.uploadMyAvatar(file);
  await load();
  // Other people's already-open views of my avatar (chat, mostly) have their own short-lived cache keyed by my
  // employee id; drop it so a fresh photo shows there right away instead of after its TTL.
  const me = await api.session.me().catch(() => null);
  if (me) forgetCachedImage(`employee:${me.employeeId}`);
}

const subscribe = (listener: () => void) => {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
};

export function useMyAvatar(): AvatarState {
  useEffect(() => {
    if (started) return;
    started = true;
    void load();
  }, []);
  return useSyncExternalStore(
    subscribe,
    () => state,
    () => state,
  );
}
