"use client";

import { useCallback } from "react";
import { api } from "@/shared/lib/api";
import { useCachedImage } from "@/shared/hooks/useImageCache";

export { forgetCachedImage as forgetAvatar } from "@/shared/hooks/useImageCache";

/** The employee's real profile picture, or null while loading and when they have none. */
export function useEmployeeAvatar(employeeId: string | undefined) {
  const load = useCallback(() => api.profiles.avatar(employeeId), [employeeId]);
  return useCachedImage(employeeId ? `employee:${employeeId}` : null, load);
}
