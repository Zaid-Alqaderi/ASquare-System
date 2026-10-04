"use client";

import { useEffect, useState } from "react";
import { FiSearch } from "react-icons/fi";
import { api } from "@/shared/lib/api";
import type { StaffMember } from "@/shared/lib/api";
import { chatErrorMessage } from "../../lib/chat-errors";
import { ChatAvatar, Spinner, inputClass } from "./chat-ui";

const DEBOUNCE_MS = 250;

/**
 * Searches the staff directory (`GET /api/internal/v1/staff`, Active employees by name). The directory includes the
 * caller, so `excludeIds` should contain the caller and anyone who should not be offered.
 */
export function StaffPicker({
  excludeIds,
  onPick,
  actionLabel,
  selectedIds,
  autoFocus = false,
}: {
  excludeIds: readonly string[];
  onPick: (person: StaffMember) => void;
  /** Label for the row action; when omitted the whole row is the button. */
  actionLabel?: string;
  selectedIds?: readonly string[];
  autoFocus?: boolean;
}) {
  const [query, setQuery] = useState("");
  const [applied, setApplied] = useState("");
  const [people, setPeople] = useState<StaffMember[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const timer = window.setTimeout(
      () => setApplied(query.trim()),
      DEBOUNCE_MS,
    );
    return () => window.clearTimeout(timer);
  }, [query]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.chat.staff
      .search({ search: applied || null, pageSize: 50 }, controller.signal)
      .then((page) => {
        setPeople(page.items);
        setError(null);
      })
      .catch((caught) => {
        if (!(caught instanceof DOMException && caught.name === "AbortError")) {
          setError(chatErrorMessage(caught, "People could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [applied]);

  const visible = people.filter(
    (person) => !excludeIds.includes(person.employeeId),
  );

  return (
    <div className="space-y-2">
      <label className="relative block">
        <span className="sr-only">Search people</span>
        <FiSearch
          aria-hidden
          className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle"
        />
        <input
          autoFocus={autoFocus}
          type="search"
          value={query}
          maxLength={100}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Search people by name"
          className={`${inputClass} pl-9`}
        />
      </label>
      {error && (
        <p role="alert" className="text-xs text-asquare-destructive">
          {error}
        </p>
      )}
      <ul
        className="max-h-64 divide-y divide-asquare-border overflow-y-auto rounded-lg border border-asquare-border"
        aria-label="People"
      >
        {loading && visible.length === 0 && (
          <li className="flex items-center justify-center gap-2 p-4 text-xs text-muted">
            <Spinner /> Searching…
          </li>
        )}
        {!loading && visible.length === 0 && !error && (
          <li className="p-4 text-center text-xs text-muted">
            No matching people.
          </li>
        )}
        {visible.map((person) => {
          const selected = selectedIds?.includes(person.employeeId) ?? false;
          return (
            <li key={person.employeeId}>
              <button
                type="button"
                onClick={() => onPick(person)}
                aria-pressed={selectedIds ? selected : undefined}
                className="flex w-full items-center gap-3 px-3 py-2 text-left text-sm transition hover:bg-asquare-muted focus-visible:bg-asquare-muted focus-visible:outline-none"
              >
                <ChatAvatar
                  name={person.displayName}
                  seed={person.employeeId}
                  employeeId={person.employeeId}
                  size="sm"
                />
                <span className="min-w-0 flex-1 truncate">
                  {person.displayName}
                </span>
                {selectedIds ? (
                  <span
                    aria-hidden
                    className={`grid h-5 w-5 place-items-center rounded-full border text-[11px] ${selected ? "border-asquare-primary bg-asquare-primary text-on-primary" : "border-asquare-border text-transparent"}`}
                  >
                    ✓
                  </span>
                ) : actionLabel ? (
                  <span className="text-xs font-semibold text-asquare-primary">
                    {actionLabel}
                  </span>
                ) : null}
              </button>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
