import type { PlatformKind } from "@/shared/types";

function readUserAgentPlatform(): string {
  if (!("userAgentData" in navigator)) return "";
  const data = navigator.userAgentData as { platform?: string } | undefined;
  return data?.platform ?? "";
}

export function getPlatformKind(): PlatformKind {
  if (typeof navigator === "undefined") return "other";

  const haystack = `${readUserAgentPlatform()} ${navigator.platform} ${navigator.userAgent}`;

  if (/Mac|iPhone|iPad|iPod/i.test(haystack)) return "apple";
  if (/Win/i.test(haystack)) return "windows";
  return "other";
}
