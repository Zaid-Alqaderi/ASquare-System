"use client";

import { FiChevronRight, FiGrid, FiList, FiRefreshCw, FiSearch } from "react-icons/fi";
import {
  FILE_SORTS,
  sortLabel,
  type FileSort,
} from "../../utils/repository-view.utils";

export type FileView = "list" | "grid";

const controlClass =
  "min-h-10 cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-3 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary focus-visible:ring-2 focus-visible:ring-asquare-primary/40";

const VIEWS: { value: FileView; label: string; icon: typeof FiList }[] = [
  { value: "list", label: "List view", icon: FiList },
  { value: "grid", label: "Grid view", icon: FiGrid },
];

export function FilesToolbar({
  trail,
  shown,
  search,
  onSearch,
  sort,
  onSort,
  view,
  onView,
  onRefresh,
  refreshing,
}: {
  trail: string[];
  shown: number | null;
  search: string;
  onSearch: (value: string) => void;
  sort: FileSort;
  onSort: (value: FileSort) => void;
  view: FileView;
  onView: (value: FileView) => void;
  onRefresh: () => void;
  refreshing: boolean;
}) {
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <nav aria-label="Breadcrumb">
          <ol className="flex flex-wrap items-center gap-1 text-sm">
            <li className="text-muted">Files</li>
            {trail.map((part, index) => (
              <li key={`${part}-${index}`} className="flex items-center gap-1">
                <FiChevronRight aria-hidden className="text-subtle" />
                <span
                  className={
                    index === trail.length - 1
                      ? "font-semibold text-primary"
                      : "text-muted"
                  }
                >
                  {part}
                </span>
              </li>
            ))}
          </ol>
        </nav>
        {shown !== null && (
          <span className="text-xs text-subtle">
            {shown} file{shown === 1 ? "" : "s"}
          </span>
        )}
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <label className="relative min-w-[14rem] flex-1">
          <span className="sr-only">Search files</span>
          <FiSearch
            aria-hidden
            className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle"
          />
          <input
            type="search"
            value={search}
            onChange={(event) => onSearch(event.target.value)}
            placeholder="Search by title, file name or description"
            className={`${controlClass} w-full cursor-text pl-9`}
          />
        </label>
        <select
          aria-label="Sort by"
          value={sort}
          onChange={(event) => onSort(event.target.value as FileSort)}
          className={controlClass}
        >
          {FILE_SORTS.map((value) => (
            <option key={value} value={value}>
              Sort: {sortLabel[value]}
            </option>
          ))}
        </select>
        <div
          role="group"
          aria-label="View"
          className="flex min-h-10 items-center rounded-lg border border-asquare-input bg-asquare-panel p-0.5"
        >
          {VIEWS.map(({ value, label, icon: Icon }) => (
            <button
              key={value}
              type="button"
              aria-label={label}
              aria-pressed={view === value}
              title={label}
              onClick={() => onView(value)}
              className={`flex h-8 w-8 cursor-pointer items-center justify-center rounded-md text-sm transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary ${
                view === value
                  ? "bg-asquare-primary/10 text-asquare-primary"
                  : "text-subtle hover:text-primary"
              }`}
            >
              <Icon aria-hidden />
            </button>
          ))}
        </div>
        <button
          type="button"
          onClick={onRefresh}
          aria-label="Refresh"
          title="Refresh"
          className={`${controlClass} flex w-10 items-center justify-center px-0 text-muted hover:text-primary`}
        >
          <FiRefreshCw
            aria-hidden
            className={refreshing ? "animate-spin motion-reduce:animate-none" : ""}
          />
        </button>
      </div>
    </div>
  );
}
