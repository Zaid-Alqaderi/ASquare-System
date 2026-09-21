import { PAGE_ICONS } from "@/shared/config";

interface PageIconProps {
  page: string;
  className?: string;
}

export default function PageIcon({ page, className = "" }: PageIconProps) {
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
