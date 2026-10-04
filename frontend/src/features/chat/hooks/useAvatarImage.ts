"use client";

import { useCallback } from "react";
import { api } from "@/shared/lib/api";
import {
  forgetCachedImage,
  useCachedImage,
} from "@/shared/hooks/useImageCache";

export { forgetCachedImage as forgetAvatar } from "@/shared/hooks/useImageCache";

/** The employee's real profile picture, or null while loading and when they have none. */
export function useEmployeeAvatar(employeeId: string | undefined) {
  const load = useCallback(() => api.profiles.avatar(employeeId), [employeeId]);
  return useCachedImage(employeeId ? `employee:${employeeId}` : null, load);
}

/** A group's custom picture; `updatedAt` changes whenever it does, so a new upload replaces the cached one. */
export function useGroupPicture(
  conversationId: string | undefined,
  updatedAt: string | null | undefined,
) {
  const load = useCallback(
    () => api.chat.conversations.picture(conversationId as string),
    [conversationId],
  );
  return useCachedImage(
    conversationId && updatedAt ? `group:${conversationId}:${updatedAt}` : null,
    load,
  );
}

export { forgetCachedImage };
