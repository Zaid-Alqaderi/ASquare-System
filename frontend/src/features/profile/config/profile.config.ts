export const PROFILE_HREF = "/profile";
export const PROFILE_TASKS_HREF = "/work/tasks";
export const PROFILE_PROJECTS_HREF = "/work/projects";

/** How many of my tasks / projects the sidebar and the profile page preview. */
export const PROFILE_PREVIEW_LIMIT = 5;

/** Mirrors the backend's ProfileAvatarPolicy: PNG, JPEG or WebP, up to 2 MB. */
export const AVATAR_MAX_BYTES = 2 * 1024 * 1024;
export const AVATAR_CONTENT_TYPES = [
  "image/png",
  "image/jpeg",
  "image/webp",
] as const;
export const AVATAR_ACCEPT = AVATAR_CONTENT_TYPES.join(",");

/** Activity feed page size (the backend caps it at 50). */
export const PROFILE_ACTIVITY_PAGE_SIZE = 20;
export const PROFILE_CHAT_HREF = "/communication/chat";
