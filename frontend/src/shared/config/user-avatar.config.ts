export const USER_AVATAR_SIZES = ["xs", "sm", "md", "lg", "xl"] as const;

export const DEFAULT_USER_AVATAR_SIZE: (typeof USER_AVATAR_SIZES)[number] =
  "sm";

export const USER_AVATAR_SIZE_CLASSES: Record<
  (typeof USER_AVATAR_SIZES)[number],
  { root: string; text: string; ring: string; status: string }
> = {
  xs: {
    root: "size-6",
    text: "text-[8px]",
    ring: "ring-1",
    status: "size-1.5 border",
  },
  sm: {
    root: "size-8",
    text: "text-[11px]",
    ring: "ring-2",
    status: "size-2.5 border-2",
  },
  md: {
    root: "size-10",
    text: "text-xs",
    ring: "ring-2",
    status: "size-2.5 border-2",
  },
  lg: {
    root: "size-12",
    text: "text-sm",
    ring: "ring-2",
    status: "size-3 border-2",
  },
  xl: {
    root: "size-16",
    text: "text-base",
    ring: "ring-2",
    status: "size-3.5 border-2",
  },
};
