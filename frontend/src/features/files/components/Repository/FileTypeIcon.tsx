import type { IconType } from "react-icons";
import { FiFile, FiFileText, FiGrid, FiImage, FiMonitor } from "react-icons/fi";
import type { RepositoryFile } from "@/shared/lib/api";
import {
  fileCategory,
  fileExtension,
  type FileCategory,
} from "../../utils/repository-view.utils";

const ICONS: Record<FileCategory, { icon: IconType; tone: string }> = {
  document: { icon: FiFileText, tone: "bg-asquare-primary/10 text-asquare-primary" },
  spreadsheet: { icon: FiGrid, tone: "bg-asquare-success/10 text-asquare-success" },
  presentation: { icon: FiMonitor, tone: "bg-asquare-warning/15 text-asquare-warning" },
  image: { icon: FiImage, tone: "bg-asquare-accent/10 text-asquare-accent" },
  other: { icon: FiFile, tone: "bg-asquare-muted text-muted" },
};

const SIZES = {
  sm: "h-9 w-9 text-base",
  md: "h-11 w-11 text-lg",
  lg: "h-14 w-14 text-2xl",
} as const;

export function FileTypeIcon({
  file,
  size = "sm",
}: {
  file: RepositoryFile;
  size?: keyof typeof SIZES;
}) {
  const { icon: Icon, tone } = ICONS[fileCategory(file)];
  const extension = fileExtension(file.currentVersion.originalFileName).slice(1);
  return (
    <span
      className={`relative flex shrink-0 items-center justify-center rounded-lg ${tone} ${SIZES[size]}`}
    >
      <Icon aria-hidden />
      {size !== "sm" && extension && (
        <span className="absolute -bottom-1.5 rounded bg-asquare-panel px-1 text-[9px] font-bold uppercase tracking-wide text-muted shadow-sm ring-1 ring-asquare-border">
          {extension}
        </span>
      )}
    </span>
  );
}
