const APP_URL = process.env.NEXT_PUBLIC_APP_URL ?? "";

export function getImageUrl(image: string | null | undefined): string | null {
  if (!image) return null;

  const trimmed = image.trim();
  if (!trimmed) return null;

  if (
    trimmed.startsWith("http://") ||
    trimmed.startsWith("https://") ||
    trimmed.startsWith("data:") ||
    trimmed.startsWith("blob:")
  ) {
    return trimmed;
  }

  if (trimmed.startsWith("/")) {
    return APP_URL ? `${APP_URL}${trimmed}` : trimmed;
  }

  if (trimmed.startsWith("storage/")) {
    return APP_URL ? `${APP_URL}/${trimmed}` : `/${trimmed}`;
  }

  return APP_URL ? `${APP_URL}/storage/${trimmed}` : `/storage/${trimmed}`;
}

export function getInitials(value: string): string {
  const words = value.trim().split(/\s+/).filter(Boolean);

  if (words.length === 0) {
    return "?";
  }

  if (words.length === 1) {
    return words[0].slice(0, 2).toUpperCase();
  }

  return `${words[0].charAt(0)}${words[words.length - 1].charAt(0)}`.toUpperCase();
}
