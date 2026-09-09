import { PAGE_ICONS } from "@/shared/config";

export function PageIcon({
  page,
  className = "",
}: {
  page: string;
  className?: string;
}) {
  const Icon = PAGE_ICONS[page as keyof typeof PAGE_ICONS];

  if (!Icon) return null;

  return (
    <span
      className={`inline-flex shrink-0 items-center text-asquare-primary ${className}`}
    >
      <Icon />
    </span>
  );
}
