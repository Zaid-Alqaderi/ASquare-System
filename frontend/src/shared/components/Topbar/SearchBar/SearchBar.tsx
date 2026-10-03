"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  Fragment,
  useDeferredValue,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from "react";
import { MdClose, MdSearch, MdSearchOff } from "react-icons/md";
import { SEARCH_META, SEARCH_SHORTCUT_HINT } from "@/shared/config";
import { isSearchShortcut } from "@/shared/helpers/keyboard.helpers";
import { searchItemKey } from "@/shared/helpers/workspace-search.helpers";
import { usePlatform } from "@/shared/hooks/usePlatform";
import type { SearchItem } from "@/shared/types";

interface SearchBarProps {
  results: SearchItem[];
  recentSearches: SearchItem[];
  loading: boolean;
  failed: boolean;
  truncated: boolean;
  onQueryChange: (query: string) => void;
  onRemember: (item: SearchItem) => void;
  onForget: (item: Pick<SearchItem, "id" | "type">) => void;
  onClearRecent: () => void;
}

export function SearchBar({
  results: searchResults,
  recentSearches,
  loading,
  failed,
  truncated,
  onQueryChange,
  onRemember,
  onForget,
  onClearRecent,
}: SearchBarProps) {
  const router = useRouter();
  const listId = useId();
  const inputRef = useRef<HTMLInputElement>(null);
  const searchRef = useRef<HTMLDivElement>(null);
  const platform = usePlatform();
  const shortcut = platform ? SEARCH_SHORTCUT_HINT[platform] : null;
  const [search, setSearch] = useState("");
  const [open, setOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const deferredSearch = useDeferredValue(search);
  const isDefaultSearch = deferredSearch.length === 0;

  // Recent searches that match what is being typed, like a search engine's history.
  const recentMatches = useMemo(() => {
    if (isDefaultSearch) return recentSearches;
    const q = deferredSearch.toLowerCase();
    return recentSearches.filter((item) => item.name.toLowerCase().includes(q));
  }, [deferredSearch, isDefaultSearch, recentSearches]);

  const visibleResults = useMemo(() => {
    if (deferredSearch.length < 2) return [];
    const q = deferredSearch.toLowerCase();
    return searchResults
      .filter(
        (item) =>
          item.name.toLowerCase().includes(q) &&
          !recentMatches.some(
            (recent) => searchItemKey(recent) === searchItemKey(item),
          ),
      )
      .slice(0, 6);
  }, [deferredSearch, recentMatches, searchResults]);

  const panelItems = useMemo(
    () =>
      isDefaultSearch
        ? recentSearches
        : [...recentMatches, ...visibleResults],
    [isDefaultSearch, recentSearches, recentMatches, visibleResults],
  );
  const recentCount = recentMatches.length;
  const showQueryPanel =
    deferredSearch.length > 1 || recentCount > 0 || loading || failed;
  const showRecentPanel = isDefaultSearch && recentSearches.length > 0;
  const showPanel =
    open && (showRecentPanel || (!isDefaultSearch && showQueryPanel));

  useEffect(() => {
    setActiveIndex(0);
  }, [deferredSearch]);

  useEffect(() => {
    const onPointerDown = (event: MouseEvent) => {
      if (!searchRef.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const onShortcut = (event: KeyboardEvent) => {
      if (!isSearchShortcut(event)) return;
      event.preventDefault();
      event.stopPropagation();
      event.stopImmediatePropagation();
      const input = inputRef.current;
      if (!input) return;
      input.focus();
      input.select();
      setOpen(true);
    };

    document.addEventListener("mousedown", onPointerDown);
    document.addEventListener("keydown", onShortcut, true);
    return () => {
      document.removeEventListener("mousedown", onPointerDown);
      document.removeEventListener("keydown", onShortcut, true);
    };
  }, []);

  const goToResult = (item: SearchItem) => {
    onRemember(item);
    setOpen(false);
    setSearch("");
    onQueryChange("");
    router.push(item.href);
  };

  return (
    <div ref={searchRef} className="relative min-w-0 max-w-xl flex-1">
      <MdSearch
        className="pointer-events-none absolute left-3 top-1/2 size-[1.15rem] -translate-y-1/2 text-asquare-accent"
        aria-hidden
      />
      <input
        ref={inputRef}
        id="global-search"
        role="combobox"
        aria-label="Global search"
        aria-keyshortcuts={shortcut?.keys}
        aria-autocomplete="list"
        aria-expanded={showPanel}
        aria-controls={listId}
        aria-activedescendant={
          showPanel && panelItems[activeIndex]
            ? `${listId}-${searchItemKey(panelItems[activeIndex])}`
            : undefined
        }
        value={search}
        onChange={(event) => {
          setSearch(event.target.value);
          onQueryChange(event.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onKeyDown={(event) => {
          if (event.key === "Escape") {
            if (search) {
              setSearch("");
              onQueryChange("");
            } else {
              setOpen(false);
              inputRef.current?.blur();
            }
            return;
          }
          if (!showPanel) return;
          if (event.key === "ArrowDown") {
            event.preventDefault();
            setActiveIndex((index) =>
              panelItems.length ? (index + 1) % panelItems.length : 0,
            );
          } else if (event.key === "ArrowUp") {
            event.preventDefault();
            setActiveIndex((index) =>
              panelItems.length
                ? (index - 1 + panelItems.length) % panelItems.length
                : 0,
            );
          } else if (event.key === "Enter" && panelItems[activeIndex]) {
            event.preventDefault();
            goToResult(panelItems[activeIndex]);
          }
        }}
        className="w-full rounded-xl border border-asquare-border bg-asquare-muted/80 py-2 pl-10 pr-16 text-sm text-primary placeholder:text-subtle outline-none transition-colors duration-200 hover:border-asquare-border-strong focus:border-asquare-border-strong focus:bg-asquare-panel focus:ring-2 focus:ring-asquare-ring/40"
        placeholder="Search tasks, projects, meetings, chats…"
      />
      {search ? (
        <button
          type="button"
          onClick={() => {
            setSearch("");
            onQueryChange("");
            inputRef.current?.focus();
          }}
          className="absolute right-2.5 top-1/2 -translate-y-1/2 cursor-pointer rounded-md p-0.5 text-subtle transition-colors duration-200 hover:bg-asquare-input hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring"
          aria-label="Clear search"
        >
          <MdClose className="size-4" aria-hidden />
        </button>
      ) : shortcut ? (
        <kbd
          className="pointer-events-none absolute right-2.5 top-1/2 hidden -translate-y-1/2 items-center gap-0.5 rounded-md border border-asquare-border bg-asquare-panel px-1.5 py-0.5 font-sans text-[10px] font-medium text-subtle sm:inline-flex"
          aria-hidden
        >
          <span>{shortcut.modifier}</span>
          {shortcut.joiner ? <span>{shortcut.joiner}</span> : null}
          <span>{shortcut.key}</span>
        </kbd>
      ) : null}

      {showPanel ? (
        <div
          id={listId}
          role="listbox"
          aria-label={isDefaultSearch ? "Recent searches" : "Search results"}
          className="absolute top-[calc(100%+0.5rem)] z-30 w-full overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card"
        >
          {panelItems.length > 0 ? (
            panelItems.map((item, index) => {
              const { Icon, chip } = SEARCH_META[item.type];
              const active = index === activeIndex;
              const isRecent = index < recentCount;
              return (
                <Fragment key={searchItemKey(item)}>
                  {index === 0 && isRecent ? (
                    <div className="flex items-center justify-between px-3 pb-1 pt-2.5">
                      <p className="text-[10px] font-semibold uppercase tracking-wide text-subtle">
                        Recent searches
                      </p>
                      <button
                        type="button"
                        onClick={() => {
                          onClearRecent();
                          inputRef.current?.focus();
                        }}
                        className="cursor-pointer rounded-md px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-subtle transition-colors duration-200 hover:bg-asquare-input hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring"
                      >
                        Clear all
                      </button>
                    </div>
                  ) : null}
                  {index === recentCount && recentCount > 0 ? (
                    <p className="px-3 pb-1 pt-2.5 text-[10px] font-semibold uppercase tracking-wide text-subtle">
                      Results
                    </p>
                  ) : null}
                  <div
                    role="presentation"
                    className={`flex items-center pr-2 transition-colors duration-200 ${
                      active
                        ? "bg-asquare-primary-900/45 light:bg-asquare-primary-50"
                        : "hover:bg-asquare-muted"
                    }`}
                  >
                    <Link
                      id={`${listId}-${searchItemKey(item)}`}
                      role="option"
                      aria-selected={active}
                      href={item.href}
                      onMouseEnter={() => setActiveIndex(index)}
                      onClick={() => {
                        onRemember(item);
                        setOpen(false);
                        setSearch("");
                        onQueryChange("");
                      }}
                      className="flex min-w-0 flex-1 cursor-pointer items-center gap-3 px-3 py-2.5"
                    >
                      <span
                        className={`grid size-8 shrink-0 place-items-center rounded-lg ${chip}`}
                      >
                        <Icon className="size-4" aria-hidden />
                      </span>
                      <span className="min-w-0 flex-1 truncate text-sm text-primary">
                        {item.name}
                      </span>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-semibold tracking-wide ${chip}`}
                      >
                        {item.type}
                      </span>
                    </Link>
                    {isRecent ? (
                      <button
                        type="button"
                        onClick={() => onForget(item)}
                        className="ml-1 cursor-pointer rounded-md p-0.5 text-subtle transition-colors duration-200 hover:bg-asquare-input hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring"
                        aria-label={`Remove ${item.name} from recent searches`}
                      >
                        <MdClose className="size-4" aria-hidden />
                      </button>
                    ) : null}
                  </div>
                </Fragment>
              );
            })
          ) : loading ? (
            <div
              role="status"
              aria-live="polite"
              className="flex items-center gap-3 px-4 py-5 text-sm text-muted"
            >
              <span className="size-4 animate-spin rounded-full border-2 border-asquare-border border-t-asquare-accent" />
              Searching your workspace…
            </div>
          ) : (
            <div
              role="status"
              aria-live="polite"
              className="flex items-center gap-3 px-4 py-5 text-sm text-muted"
            >
              <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-asquare-muted text-asquare-primary-300">
                <MdSearchOff className="size-4" aria-hidden />
              </span>
              <p>
                {failed
                  ? "Search could not be fully loaded for "
                  : "No matches for "}
                <span className="font-medium text-primary">
                  “{deferredSearch}”
                </span>
                .{" "}
                {failed
                  ? "Try again."
                  : "Try a task, project, meeting, or chat."}
              </p>
            </div>
          )}
          {panelItems.length > 0 && (failed || truncated) ? (
            <p className="border-t border-asquare-border px-3 py-2 text-[11px] text-subtle">
              {failed
                ? "Some workspace results could not be loaded."
                : "Task or project results are limited to the first 1,000 visible records."}
            </p>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
