import type { RepositoryExternalLink, RepositoryFile } from "@/shared/lib/api";

export type FileCategory =
  | "document"
  | "spreadsheet"
  | "presentation"
  | "image"
  | "other";

export const FILE_CATEGORIES: readonly Exclude<FileCategory, "other">[] = [
  "document",
  "spreadsheet",
  "presentation",
  "image",
];

export const categoryLabel: Record<FileCategory, string> = {
  document: "Documents",
  spreadsheet: "Spreadsheets",
  presentation: "Presentations",
  image: "Images",
  other: "Other",
};

const EXTENSION_CATEGORY: Record<string, FileCategory> = {
  ".pdf": "document",
  ".docx": "document",
  ".txt": "document",
  ".xlsx": "spreadsheet",
  ".csv": "spreadsheet",
  ".pptx": "presentation",
  ".jpg": "image",
  ".jpeg": "image",
  ".png": "image",
  ".webp": "image",
};

export function fileExtension(fileName: string): string {
  const dot = fileName.lastIndexOf(".");
  return dot < 0 ? "" : fileName.slice(dot).toLowerCase();
}

export function fileCategory(file: RepositoryFile): FileCategory {
  const version = file.currentVersion;
  const byExtension = EXTENSION_CATEGORY[fileExtension(version.originalFileName)];
  if (byExtension) return byExtension;
  return version.contentType.startsWith("image/") ? "image" : "other";
}

/**
 * Folders are virtual: the backend has no folder concept, so each one is a filter over the loaded files.
 * `project:<id>` and `type:<category>` carry their key in the id.
 */
export type FolderId =
  | "all"
  | "mine"
  | "general"
  | "attention"
  | "archived"
  | `project:${string}`
  | `type:${FileCategory}`
  | "channel:General"
  | "channel:AdministrationOnly"
  | `channel:Department:${string}`;

export interface FolderEntry {
  id: FolderId;
  label: string;
  /** null while the count is unknown (archived files load on demand). */
  count: number | null;
}

export interface FolderSection {
  key: "library" | "channels" | "projects" | "types" | "status";
  label: string;
  folders: FolderEntry[];
}

export interface FolderContext {
  currentEmployeeId: string | null;
  projectNames: Readonly<Record<string, string>>;
  /** Department visibility channels the caller may use (D-049); UI gating only, the backend re-checks every rule. */
  departmentChannels: readonly { id: string; label: string }[];
  canViewAdministrationOnly: boolean;
}

export const needsAttention = (file: RepositoryFile) =>
  file.currentVersion.scanStatus !== "Clean";

export function projectLabel(
  projectId: string,
  projectNames: Readonly<Record<string, string>>,
) {
  return projectNames[projectId] ?? "Unnamed project";
}

export function buildFolders(
  files: readonly RepositoryFile[],
  context: FolderContext,
  archivedCount: number | null,
): FolderSection[] {
  const projectCounts = new Map<string, number>();
  const categoryCounts = new Map<FileCategory, number>();
  const departmentChannelCounts = new Map<string, number>();
  let mine = 0;
  let general = 0;
  let attention = 0;
  let channelGeneral = 0;
  let channelAdministrationOnly = 0;

  for (const file of files) {
    if (context.currentEmployeeId && file.ownerEmployeeId === context.currentEmployeeId) mine += 1;
    if (file.projectId) {
      projectCounts.set(file.projectId, (projectCounts.get(file.projectId) ?? 0) + 1);
    } else {
      general += 1;
    }
    const category = fileCategory(file);
    categoryCounts.set(category, (categoryCounts.get(category) ?? 0) + 1);
    if (needsAttention(file)) attention += 1;

    if (file.visibilityChannel === "General") {
      channelGeneral += 1;
    } else if (file.visibilityChannel === "AdministrationOnly") {
      channelAdministrationOnly += 1;
    } else if (file.visibilityChannel === "Department" && file.visibilityDepartmentId) {
      departmentChannelCounts.set(
        file.visibilityDepartmentId,
        (departmentChannelCounts.get(file.visibilityDepartmentId) ?? 0) + 1,
      );
    }
  }

  const projects: FolderEntry[] = [...projectCounts.entries()]
    .map(([id, count]) => ({
      id: `project:${id}` as FolderId,
      label: projectLabel(id, context.projectNames),
      count,
    }))
    .sort((a, b) => a.label.localeCompare(b.label));

  const categories: FileCategory[] = [...FILE_CATEGORIES];
  if (categoryCounts.has("other")) categories.push("other");

  const channelFolders: FolderEntry[] = [
    { id: "channel:General", label: "Company-wide", count: channelGeneral },
    ...context.departmentChannels.map((department) => ({
      id: `channel:Department:${department.id}` as FolderId,
      label: department.label,
      count: departmentChannelCounts.get(department.id) ?? 0,
    })),
    ...(context.canViewAdministrationOnly
      ? [
          {
            id: "channel:AdministrationOnly" as FolderId,
            label: "Administration Only",
            count: channelAdministrationOnly,
          },
        ]
      : []),
  ];

  return [
    {
      key: "library",
      label: "Library",
      folders: [
        { id: "all", label: "All files", count: files.length },
        { id: "mine", label: "My uploads", count: context.currentEmployeeId ? mine : null },
        { id: "general", label: "General", count: general },
      ],
    },
    { key: "channels", label: "Channels", folders: channelFolders },
    { key: "projects", label: "Projects", folders: projects },
    {
      key: "types",
      label: "By type",
      folders: categories.map((category) => ({
        id: `type:${category}` as FolderId,
        label: categoryLabel[category],
        count: categoryCounts.get(category) ?? 0,
      })),
    },
    {
      key: "status",
      label: "Status",
      folders: [
        { id: "attention", label: "Needs attention", count: attention },
        { id: "archived", label: "Archived", count: archivedCount },
      ],
    },
  ];
}

/** `archived` expects the separately loaded archived list; every other folder expects the active list. */
export function filterByFolder(
  files: readonly RepositoryFile[],
  folder: FolderId,
  currentEmployeeId: string | null,
): RepositoryFile[] {
  if (folder === "all") return [...files];
  if (folder === "archived") return files.filter((file) => file.isArchived);
  if (folder === "mine") {
    return currentEmployeeId
      ? files.filter((file) => file.ownerEmployeeId === currentEmployeeId)
      : [];
  }
  if (folder === "general") return files.filter((file) => !file.projectId);
  if (folder === "attention") return files.filter(needsAttention);
  if (folder.startsWith("project:")) {
    const projectId = folder.slice("project:".length);
    return files.filter((file) => file.projectId === projectId);
  }
  if (folder.startsWith("channel:")) {
    return files.filter((file) => matchesChannelFolder(file, folder));
  }
  const category = folder.slice("type:".length) as FileCategory;
  return files.filter((file) => fileCategory(file) === category);
}

/** Whether a file/link's visibility channel matches a `channel:*` folder id. */
function matchesChannelFolder(
  item: Pick<RepositoryFile, "visibilityChannel" | "visibilityDepartmentId">,
  folder: FolderId,
): boolean {
  if (folder === "channel:General") return item.visibilityChannel === "General";
  if (folder === "channel:AdministrationOnly") {
    return item.visibilityChannel === "AdministrationOnly";
  }
  if (folder.startsWith("channel:Department:")) {
    const departmentId = folder.slice("channel:Department:".length);
    return (
      item.visibilityChannel === "Department" &&
      item.visibilityDepartmentId === departmentId
    );
  }
  return false;
}

/**
 * External links have no folder concept of their own; only the Channels facet applies to them (every other
 * folder - My uploads, By type, a specific project - is file-specific and leaves the link list untouched).
 */
export function filterLinksByFolder(
  links: readonly RepositoryExternalLink[],
  folder: FolderId,
): RepositoryExternalLink[] {
  if (!folder.startsWith("channel:")) return [...links];
  return links.filter((link) => matchesChannelFolder(link, folder));
}

export function folderTrail(
  folder: FolderId,
  projectNames: Readonly<Record<string, string>>,
  departmentChannels: readonly { id: string; label: string }[] = [],
): string[] {
  if (folder.startsWith("project:")) {
    return ["Projects", projectLabel(folder.slice("project:".length), projectNames)];
  }
  if (folder.startsWith("type:")) {
    return ["By type", categoryLabel[folder.slice("type:".length) as FileCategory]];
  }
  if (folder === "channel:General") return ["Channels", "Company-wide"];
  if (folder === "channel:AdministrationOnly") return ["Channels", "Administration Only"];
  if (folder.startsWith("channel:Department:")) {
    const departmentId = folder.slice("channel:Department:".length);
    const label =
      departmentChannels.find((department) => department.id === departmentId)?.label ??
      "Department";
    return ["Channels", label];
  }
  const labels: Record<string, string> = {
    all: "All files",
    mine: "My uploads",
    general: "General",
    attention: "Needs attention",
    archived: "Archived",
  };
  return [labels[folder]];
}

export function searchFiles(
  files: readonly RepositoryFile[],
  query: string,
): RepositoryFile[] {
  const terms = query.trim().toLowerCase().split(/\s+/).filter(Boolean);
  if (terms.length === 0) return [...files];
  return files.filter((file) => {
    const haystack = [
      file.displayName,
      file.currentVersion.originalFileName,
      file.description ?? "",
    ]
      .join(" ")
      .toLowerCase();
    return terms.every((term) => haystack.includes(term));
  });
}

export const FILE_SORTS = ["updated", "name", "size", "type"] as const;
export type FileSort = (typeof FILE_SORTS)[number];

export const sortLabel: Record<FileSort, string> = {
  updated: "Recently updated",
  name: "Name",
  size: "Size",
  type: "Type",
};

const byName = (a: RepositoryFile, b: RepositoryFile) =>
  a.displayName.localeCompare(b.displayName, undefined, { sensitivity: "base" });

export function sortFiles(
  files: readonly RepositoryFile[],
  sort: FileSort,
): RepositoryFile[] {
  const sorted = [...files];
  switch (sort) {
    case "updated":
      return sorted.sort(
        (a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt) || byName(a, b),
      );
    case "name":
      return sorted.sort(byName);
    case "size":
      return sorted.sort(
        (a, b) => b.currentVersion.sizeBytes - a.currentVersion.sizeBytes || byName(a, b),
      );
    case "type":
      return sorted.sort(
        (a, b) =>
          categoryLabel[fileCategory(a)].localeCompare(categoryLabel[fileCategory(b)]) ||
          byName(a, b),
      );
  }
}
