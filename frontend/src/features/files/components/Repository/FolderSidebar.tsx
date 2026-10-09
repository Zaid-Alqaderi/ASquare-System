"use client";

import type { IconType } from "react-icons";
import {
  FiAlertTriangle,
  FiArchive,
  FiFile,
  FiFileText,
  FiFolder,
  FiGlobe,
  FiGrid,
  FiImage,
  FiInbox,
  FiLayers,
  FiMonitor,
  FiShield,
  FiUser,
  FiUsers,
} from "react-icons/fi";
import type {
  FolderEntry,
  FolderId,
  FolderSection,
} from "../../utils/repository-view.utils";

const FIXED_ICONS: Record<string, IconType> = {
  all: FiLayers,
  mine: FiUser,
  general: FiInbox,
  attention: FiAlertTriangle,
  archived: FiArchive,
  "type:document": FiFileText,
  "type:spreadsheet": FiGrid,
  "type:presentation": FiMonitor,
  "type:image": FiImage,
  "type:other": FiFile,
  "channel:General": FiGlobe,
  "channel:AdministrationOnly": FiShield,
};

const iconFor = (id: FolderId) => {
  if (id.startsWith("channel:Department:")) return FiUsers;
  return FIXED_ICONS[id] ?? FiFolder;
};

function FolderButton({
  folder,
  selected,
  onSelect,
}: {
  folder: FolderEntry;
  selected: boolean;
  onSelect: (id: FolderId) => void;
}) {
  const Icon = iconFor(folder.id);
  const warn = folder.id === "attention" && (folder.count ?? 0) > 0;
  return (
    <li>
      <button
        type="button"
        aria-current={selected ? "page" : undefined}
        onClick={() => onSelect(folder.id)}
        className={`flex min-h-9 w-full cursor-pointer items-center gap-2.5 rounded-lg px-2.5 text-left text-xs transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary ${
          selected
            ? "bg-asquare-primary/10 font-semibold text-asquare-primary"
            : "text-primary hover:bg-asquare-muted"
        }`}
      >
        <Icon
          aria-hidden
          className={`shrink-0 ${selected ? "" : warn ? "text-asquare-warning" : "text-subtle"}`}
        />
        <span className="min-w-0 flex-1 truncate">{folder.label}</span>
        {folder.count !== null && (
          <span
            className={`shrink-0 rounded-full px-1.5 text-[10px] font-semibold tabular-nums ${
              warn
                ? "bg-asquare-warning/15 text-asquare-warning"
                : selected
                  ? "text-asquare-primary"
                  : "text-subtle"
            }`}
          >
            {folder.count}
          </span>
        )}
      </button>
    </li>
  );
}

export function FolderSidebar({
  sections,
  selected,
  onSelect,
}: {
  sections: FolderSection[];
  selected: FolderId;
  onSelect: (id: FolderId) => void;
}) {
  return (
    <>
      <label className="block lg:hidden">
        <span className="sr-only">Folder</span>
        <select
          value={selected}
          onChange={(event) => onSelect(event.target.value as FolderId)}
          className="min-h-10 w-full cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-3 text-xs text-primary outline-none focus:border-asquare-primary"
        >
          {sections
            .filter((section) => section.folders.length > 0)
            .map((section) => (
              <optgroup key={section.key} label={section.label}>
                {section.folders.map((folder) => (
                  <option key={folder.id} value={folder.id}>
                    {folder.label}
                    {folder.count !== null ? ` (${folder.count})` : ""}
                  </option>
                ))}
              </optgroup>
            ))}
        </select>
      </label>

      <nav
        aria-label="File folders"
        className="hidden space-y-5 rounded-xl border border-asquare-border bg-asquare-panel p-3 shadow-card lg:block"
      >
        {sections.map((section) => (
          <div key={section.key}>
            <h3 className="mb-1.5 px-2.5 text-[10px] font-semibold uppercase tracking-wider text-subtle">
              {section.label}
            </h3>
            {section.folders.length === 0 ? (
              <p className="px-2.5 text-[11px] text-subtle">
                No project files yet.
              </p>
            ) : (
              <ul className="space-y-0.5">
                {section.folders.map((folder) => (
                  <FolderButton
                    key={folder.id}
                    folder={folder}
                    selected={folder.id === selected}
                    onSelect={onSelect}
                  />
                ))}
              </ul>
            )}
          </div>
        ))}
      </nav>
    </>
  );
}
