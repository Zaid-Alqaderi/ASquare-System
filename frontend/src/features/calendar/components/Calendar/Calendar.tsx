"use client";

import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import {
  FiCalendar,
  FiChevronLeft,
  FiChevronRight,
  FiClock,
  FiFilter,
  FiMapPin,
  FiPlus,
} from "react-icons/fi";
import Link from "next/link";
import { Badge, PageIcon, Panel } from "@/shared/components/ui";
import { PAGE_HREFS } from "@/shared/config";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  CalendarEntryDetail,
  CalendarEntryListItem,
  CalendarEntryType,
  CalendarListFilter,
  CalendarListResult,
  CalendarStatusFilter,
  CalendarTimePhase,
} from "@/shared/lib/api";
import {
  CALENDAR_LIST_FILTERS,
  CALENDAR_STATUS_FILTERS,
} from "@/shared/lib/api/types/calendar.types";
import { Notice } from "@/shared/components/data-panels/Notice";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { formatDateOnly } from "@/shared/components/data-panels/format";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canCreateAnyCalendarEntry,
  canViewClientMeetings,
} from "@/shared/lib/authorization";
import { CalendarEntryDetailModal } from "./CalendarEntryDetailModal";
import { CalendarEntryFormModal } from "./CalendarEntryFormModal";
import {
  ENTRY_TYPE_DOT,
  ENTRY_TYPE_LABEL,
  FILTER_LABEL,
  LOCATION_LABEL,
  STATUS_TONE,
  dayKey,
  entryDayKeys,
  formatTimeOnly,
  formatWhen,
  hasEntryEnded,
  isProject,
  pad,
} from "./calendar.utils";

/** Meetings that ended more than this many days ago no longer clutter the month grid (list view still shows them). */
const CALENDAR_PAST_HORIZON_DAYS = 3;

const weekDays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const MONTH_PAGE_SIZE = 100;
const MONTH_MAX_PAGES = 10;
const LIST_PAGE_SIZE = 25;
const SEARCH_DEBOUNCE_MS = 300;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/** Which entry type a "create" started from the given filter should default to. */
const defaultTypeFor = (filter: CalendarListFilter): CalendarEntryType => {
  switch (filter) {
    case "Projects":
      return "Project";
    case "Events":
      return "EventDate";
    case "ClientMeetings":
      return "ClientMeeting";
    case "OnSiteMeetings":
      return "OnSiteMeeting";
    default:
      return "DepartmentMeeting";
  }
};

export default function Calendar({
  initialFilter = "All",
  initialView = "month",
  createRequest = 0,
}: {
  initialFilter?: CalendarListFilter;
  initialView?: "month" | "list";
  /** Incremented by a "New ..." button elsewhere to open the create form. */
  createRequest?: number;
}) {
  const directory = useEmployeeDirectory();
  const permissions = useEffectivePermissions();
  const canCreate = canCreateAnyCalendarEntry(permissions);
  const visibleFilters = canViewClientMeetings(permissions)
    ? CALENDAR_LIST_FILTERS
    : CALENDAR_LIST_FILTERS.filter((value) => value !== "ClientMeetings");
  const today = useMemo(() => new Date(), []);
  const view = initialView;
  const [cursor, setCursor] = useState(
    () => new Date(today.getFullYear(), today.getMonth(), 1),
  );
  const [selectedDay, setSelectedDay] = useState(dayKey(today));
  const [filter, setFilter] = useState<CalendarListFilter>(initialFilter);
  const [status, setStatus] = useState<CalendarStatusFilter>("Scheduled");
  const [departmentId, setDepartmentId] = useState("");
  const [search, setSearch] = useState("");
  const [appliedSearch, setAppliedSearch] = useState("");
  const [timePhase, setTimePhase] = useState<CalendarTimePhase | "">("");
  const [page, setPage] = useState(1);

  const [monthEntries, setMonthEntries] = useState<CalendarEntryListItem[]>([]);
  const [listResult, setListResult] = useState<CalendarListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const [creating, setCreating] = useState(false);
  const [selected, setSelected] = useState<CalendarEntryDetail | null>(null);
  const [opening, setOpening] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);
  const openEntry = useCallback(
    async (id: string) => {
      setOpening(true);
      setError(null);
      try {
        const detail = await api.calendar.byId(id);
        if (detail) {
          setSelected(detail);
        } else {
          setError("That entry no longer exists or is not visible to you.");
          reload();
        }
      } catch (caught) {
        setError(describeApiError(caught, "The entry could not be opened."));
      } finally {
        setOpening(false);
      }
    },
    [reload],
  );

  // "New ..." from the shell, and the legacy /calendar?create=1 deep link.
  useEffect(() => {
    if (createRequest > 0 && canCreate) setCreating(true);
  }, [canCreate, createRequest]);
  useEffect(() => {
    if (!canCreate) return;
    if (new URLSearchParams(window.location.search).get("create") !== "1")
      return;
    setCreating(true);
    window.history.replaceState(null, "", window.location.pathname);
  }, [canCreate]);

  useEffect(() => {
    const entryId = new URLSearchParams(window.location.search).get("entry");
    if (entryId) void openEntry(entryId);
  }, [openEntry]);

  useEffect(() => {
    if (filter === "ClientMeetings" && !canViewClientMeetings(permissions)) {
      setFilter("All");
      setPage(1);
    }
  }, [filter, permissions]);

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setAppliedSearch(search.trim());
      setPage(1);
    }, SEARCH_DEBOUNCE_MS);
    return () => window.clearTimeout(handle);
  }, [search]);

  // The month grid always shows 6 weeks, so the query covers every visible cell.
  const cells = useMemo(() => {
    const first = new Date(cursor.getFullYear(), cursor.getMonth(), 1);
    return Array.from({ length: 42 }, (_, index) => {
      const date = new Date(first);
      date.setDate(1 - first.getDay() + index);
      return date;
    });
  }, [cursor]);
  const rangeFrom = dayKey(cells[0]);
  const rangeTo = dayKey(cells[41]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);

    const common = {
      filter,
      status,
      departmentId: departmentId || null,
      search: appliedSearch || null,
    } as const;

    (async () => {
      try {
        if (view === "month") {
          const collected: CalendarEntryListItem[] = [];
          for (
            let pageNumber = 1;
            pageNumber <= MONTH_MAX_PAGES;
            pageNumber += 1
          ) {
            const result = await api.calendar.list(
              {
                ...common,
                from: rangeFrom,
                to: rangeTo,
                page: pageNumber,
                pageSize: MONTH_PAGE_SIZE,
              },
              controller.signal,
            );
            collected.push(...result.items);
            if (collected.length >= result.totalCount) break;
          }
          setMonthEntries(collected);
        } else {
          setListResult(
            await api.calendar.list(
              {
                ...common,
                timePhase: timePhase || null,
                page,
                pageSize: LIST_PAGE_SIZE,
              },
              controller.signal,
            ),
          );
        }
        setError(null);
      } catch (caught) {
        if (!isAbort(caught))
          setError(
            describeApiError(caught, "The calendar could not be loaded."),
          );
      } finally {
        if (!controller.signal.aborted) setLoading(false);
      }
    })();

    return () => controller.abort();
  }, [
    view,
    filter,
    status,
    departmentId,
    appliedSearch,
    timePhase,
    page,
    rangeFrom,
    rangeTo,
    reloadKey,
  ]);

  const pastHorizonKey = useMemo(() => {
    const cutoff = new Date(today);
    cutoff.setDate(cutoff.getDate() - CALENDAR_PAST_HORIZON_DAYS);
    return dayKey(cutoff);
  }, [today]);

  const entriesByDay = useMemo(() => {
    const map = new Map<string, CalendarEntryListItem[]>();
    for (const entry of monthEntries) {
      const days = entryDayKeys(entry);
      const lastDay = days[days.length - 1];
      // Meetings that fully ended more than CALENDAR_PAST_HORIZON_DAYS ago are hidden from the grid.
      if (!lastDay || lastDay < pastHorizonKey) continue;
      for (const key of days) {
        map.set(key, [...(map.get(key) ?? []), entry]);
      }
    }
    return map;
  }, [monthEntries, pastHorizonKey]);

  const selectedEntries = entriesByDay.get(selectedDay) ?? [];
  const todayKey = dayKey(today);
  const monthKeyPrefix = `${cursor.getFullYear()}-${pad(cursor.getMonth() + 1)}`;
  const inMonthCount = new Set(
    monthEntries
      .filter((entry) =>
        entryDayKeys(entry).some((key) => key.startsWith(monthKeyPrefix)),
      )
      .map((e) => e.id),
  ).size;
  const nextUp = useMemo(() => {
    const upcoming = monthEntries
      .map((entry) => ({
        entry,
        days: entryDayKeys(entry).filter((key) => key >= todayKey),
      }))
      .filter((item) => item.days.length > 0)
      .sort((a, b) => a.days[0].localeCompare(b.days[0]));
    return upcoming[0];
  }, [monthEntries, todayKey]);

  const shiftMonth = (delta: number) => {
    const next = new Date(cursor.getFullYear(), cursor.getMonth() + delta, 1);
    setCursor(next);
    setSelectedDay(dayKey(next));
  };

  const listTotalPages = listResult
    ? Math.max(1, Math.ceil(listResult.totalCount / listResult.pageSize))
    : 1;

  const startCreate = () => {
    setCreating(true);
  };

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-2xl border border-asquare-border bg-gradient-to-br from-asquare-primary-700 via-asquare-primary-600 to-asquare-primary-500 p-6 text-on-primary shadow-lg transition-all duration-300 hover:-translate-y-1 hover:shadow-2xl md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <div className="mb-3 flex items-center gap-2 text-sm font-medium text-on-primary/85">
              <FiCalendar /> Planning workspace
            </div>
            <h2 className="text-2xl font-semibold tracking-tight md:text-3xl">
              {cursor.toLocaleDateString("en-US", {
                month: "long",
                year: "numeric",
              })}
            </h2>
            <p className="mt-2 max-w-xl text-sm leading-6 text-on-primary/85">
              Meetings, events and projects from one calendar.
            </p>
          </div>
          {canCreate ? (
            <button
              type="button"
              onClick={startCreate}
              className="inline-flex items-center gap-2 rounded-xl bg-asquare-tertiary px-4 py-2.5 text-sm font-semibold text-on-tertiary shadow-sm transition hover:bg-asquare-primary-100"
            >
              <FiPlus /> Create event
            </button>
          ) : null}
        </div>
        {view === "month" && (
          <div className="mt-7 grid gap-3 sm:grid-cols-3">
            <Summary
              label="Scheduled this month"
              value={`${inMonthCount} item${inMonthCount === 1 ? "" : "s"}`}
            />
            <Summary
              label="Today's focus"
              value={`${entriesByDay.get(todayKey)?.length ?? 0} item${(entriesByDay.get(todayKey)?.length ?? 0) === 1 ? "" : "s"}`}
            />
            <Summary
              label="Next up"
              value={
                nextUp
                  ? `${formatDateOnly(nextUp.days[0])}`
                  : "Nothing scheduled"
              }
            />
          </div>
        )}
      </section>

      {notice && <Notice tone="info">{notice}</Notice>}
      {error && (
        <Notice
          tone="error"
          action={
            <button
              type="button"
              onClick={reload}
              className="font-semibold underline"
            >
              Retry
            </button>
          }
        >
          {error}
        </Notice>
      )}
      {directory.failed && (
        <Notice tone="warning">
          The employee directory could not be loaded, so participant pickers are
          empty.
        </Notice>
      )}

      <Panel
        title={
          <span className="flex items-center gap-2">
            <PageIcon page="calendar" className="text-lg" />
            {view === "month" ? "Calendar" : "Schedule"}
          </span>
        }
        sub={
          view === "month"
            ? "Choose a date to see its schedule."
            : "Every entry that matches the filters."
        }
        action={
          <div className="flex rounded-lg border border-asquare-border p-0.5 text-xs font-semibold">
            {(
              [
                { mode: "month", href: PAGE_HREFS.calendar, label: "Month" },
                { mode: "list", href: PAGE_HREFS.meetings, label: "List" },
              ] as const
            ).map(({ mode, href, label }) => (
              <Link
                key={mode}
                href={href}
                className={`rounded-md px-3 py-1.5 transition ${view === mode ? "bg-asquare-primary text-on-primary" : "text-muted hover:bg-asquare-primary/15"}`}
              >
                {label}
              </Link>
            ))}
          </div>
        }
      >
        <div className="space-y-4 p-4 sm:p-5">
          <div className="flex flex-wrap items-center justify-between gap-3">
            {view === "month" ? (
              <div className="flex items-center gap-2">
                <IconButton
                  label="Previous month"
                  onClick={() => shiftMonth(-1)}
                >
                  <FiChevronLeft />
                </IconButton>
                <IconButton label="Next month" onClick={() => shiftMonth(1)}>
                  <FiChevronRight />
                </IconButton>
                <button
                  type="button"
                  onClick={() => {
                    setCursor(
                      new Date(today.getFullYear(), today.getMonth(), 1),
                    );
                    setSelectedDay(todayKey);
                  }}
                  className="ml-1 rounded-lg bg-asquare-muted px-3 py-2 text-xs font-semibold text-primary transition hover:bg-asquare-primary/20"
                >
                  Today
                </button>
              </div>
            ) : (
              <select
                aria-label="Time"
                value={timePhase}
                onChange={(event) => {
                  setTimePhase(event.target.value as CalendarTimePhase | "");
                  setPage(1);
                }}
                className="rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
              >
                <option value="">Any time</option>
                <option value="Upcoming">Upcoming</option>
                <option value="Past">Past</option>
              </select>
            )}
            <div className="flex flex-wrap items-center gap-2 text-xs text-muted">
              <FiFilter className="text-asquare-accent" />
              <select
                aria-label="Department"
                value={departmentId}
                onChange={(event) => {
                  setDepartmentId(event.target.value);
                  setPage(1);
                }}
                className="rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
              >
                <option value="">All teams</option>
                {SEEDED_DEPARTMENTS.map((department) => (
                  <option key={department.id} value={department.id}>
                    {department.label}
                  </option>
                ))}
              </select>
              <select
                aria-label="Status"
                value={status}
                onChange={(event) => {
                  setStatus(event.target.value as CalendarStatusFilter);
                  setPage(1);
                }}
                className="rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
              >
                {CALENDAR_STATUS_FILTERS.map((value) => (
                  <option key={value} value={value}>
                    {value === "Any" ? "Any status" : value}
                  </option>
                ))}
              </select>
              <input
                type="search"
                placeholder="Search"
                maxLength={100}
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                className="w-36 rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
              />
            </div>
          </div>

          <div className="flex flex-wrap gap-2">
            {visibleFilters.map((value) => (
              <button
                type="button"
                key={value}
                onClick={() => {
                  setFilter(value);
                  setPage(1);
                }}
                className={`rounded-full px-3 py-1.5 text-xs font-semibold transition ${filter === value ? "bg-asquare-primary text-on-primary shadow-sm" : "bg-asquare-muted text-muted hover:bg-asquare-primary/10 hover:text-asquare-accent"}`}
              >
                {FILTER_LABEL[value]}
              </button>
            ))}
          </div>

          {view === "month" ? (
            <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_360px]">
              <div className="space-y-3">
                <div className="overflow-x-auto">
                  <div className="min-w-[630px] overflow-hidden rounded-xl border border-asquare-border">
                    <div className="grid grid-cols-7 bg-asquare-muted">
                      {weekDays.map((day) => (
                        <div
                          key={day}
                          className="border-b border-r border-asquare-border px-2 py-3 text-center text-[10px] font-bold uppercase tracking-wider text-subtle last:border-r-0"
                        >
                          {day}
                        </div>
                      ))}
                    </div>
                    <div className="grid grid-cols-7">
                      {cells.map((date) => {
                        const key = dayKey(date);
                        return (
                          <CalendarDay
                            key={key}
                            date={date}
                            inMonth={date.getMonth() === cursor.getMonth()}
                            isToday={key === todayKey}
                            selected={key === selectedDay}
                            entries={entriesByDay.get(key) ?? []}
                            onSelect={() => setSelectedDay(key)}
                          />
                        );
                      })}
                    </div>
                  </div>
                </div>
                {loading && <p className="text-xs text-subtle">Loading...</p>}
                <div className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted">
                  {(Object.keys(ENTRY_TYPE_LABEL) as CalendarEntryType[]).map(
                    (type) => (
                      <span key={type} className="flex items-center gap-1.5">
                        <span
                          className={`h-2 w-2 rounded-full ${ENTRY_TYPE_DOT[type]}`}
                        />
                        {ENTRY_TYPE_LABEL[type]}
                      </span>
                    ),
                  )}
                </div>
              </div>

              <div className="rounded-xl border border-asquare-border">
                <div className="border-b border-asquare-border px-5 py-4">
                  <h3 className="font-semibold text-primary">
                    {formatDateOnly(selectedDay)}
                  </h3>
                  <p className="mt-1 text-xs text-muted">
                    {selectedEntries.length
                      ? `${selectedEntries.length} scheduled item${selectedEntries.length > 1 ? "s" : ""}`
                      : "No scheduled items"}
                  </p>
                </div>
                <div className="divide-y divide-asquare-border">
                  {selectedEntries.length ? (
                    selectedEntries.map((entry) => (
                      <EntryCard
                        key={entry.id}
                        entry={entry}
                        disabled={opening}
                        onOpen={() => openEntry(entry.id)}
                      />
                    ))
                  ) : (
                    <div className="p-8 text-center">
                      <FiCalendar className="mx-auto text-2xl text-subtle" />
                      <p className="mt-3 text-sm font-medium text-muted">
                        Nothing planned
                      </p>
                      <p className="mt-1 text-xs text-subtle">
                        Choose another date or create a new event.
                      </p>
                    </div>
                  )}
                </div>
              </div>
            </div>
          ) : (
            <div>
              <div className="overflow-x-auto">
                <table className="w-full min-w-[720px]">
                  <thead className="table-head">
                    <tr>
                      <th className="px-5 py-3">Title</th>
                      <th>Type</th>
                      <th>When</th>
                      <th>Department</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    {loading && !listResult && (
                      <tr>
                        <td
                          colSpan={5}
                          className="px-5 py-8 text-center text-xs text-subtle"
                        >
                          Loading...
                        </td>
                      </tr>
                    )}
                    {listResult &&
                      listResult.items.length === 0 &&
                      !loading && (
                        <tr>
                          <td
                            colSpan={5}
                            className="px-5 py-8 text-center text-xs text-subtle"
                          >
                            Nothing matches these filters.
                          </td>
                        </tr>
                      )}
                    {listResult?.items.map((entry) => (
                      <tr
                        key={entry.id}
                        tabIndex={0}
                        onClick={() => openEntry(entry.id)}
                        onKeyDown={(event) => {
                          if (event.key === "Enter") void openEntry(entry.id);
                        }}
                        className="cursor-pointer border-b border-asquare-border last:border-0 hover:bg-asquare-primary/10"
                      >
                        <td className="px-5 py-4">
                          <p className="font-medium">{entry.title}</p>
                          {entry.clientNameSnapshot && (
                            <p className="text-xs text-subtle">
                              {entry.clientNameSnapshot}
                            </p>
                          )}
                        </td>
                        <td className="text-xs">
                          <span className="flex items-center gap-1.5">
                            <span
                              className={`h-2 w-2 rounded-full ${ENTRY_TYPE_DOT[entry.entryType]}`}
                            />
                            {ENTRY_TYPE_LABEL[entry.entryType]}
                          </span>
                        </td>
                        <td className="text-xs text-muted">
                          {formatWhen(entry)}
                        </td>
                        <td className="text-xs">
                          {entry.department?.name ??
                            (entry.projectScope === "CompanyWide"
                              ? "Company-wide"
                              : "-")}
                        </td>
                        <td>
                          <span className="flex items-center gap-1.5">
                            <Badge tone={STATUS_TONE[entry.status]}>
                              {entry.status}
                            </Badge>
                            {hasEntryEnded(entry) && (
                              <Badge tone={entry.status === "Scheduled" ? "amber" : "slate"}>
                                {entry.status === "Scheduled" ? "Overdue" : "Finished"}
                              </Badge>
                            )}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              {listResult && listResult.totalCount > 0 && (
                <div className="mt-3 flex items-center justify-between text-xs text-muted">
                  <span>
                    {listResult.totalCount} entr
                    {listResult.totalCount === 1 ? "y" : "ies"} - page{" "}
                    {listResult.page} of {listTotalPages}
                  </span>
                  <div className="flex gap-2">
                    <button
                      type="button"
                      disabled={page <= 1 || loading}
                      onClick={() => setPage((current) => current - 1)}
                      className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
                    >
                      Previous
                    </button>
                    <button
                      type="button"
                      disabled={page >= listTotalPages || loading}
                      onClick={() => setPage((current) => current + 1)}
                      className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
                    >
                      Next
                    </button>
                  </div>
                </div>
              )}
            </div>
          )}
        </div>
      </Panel>

      {creating && (
        <CalendarEntryFormModal
          entryType={defaultTypeFor(filter)}
          defaultDate={view === "month" ? selectedDay : undefined}
          people={directory.people}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => setCreating(false)}
          onSaved={(created) => {
            setCreating(false);
            setNotice(`"${created.title}" added to the calendar.`);
            reload();
            setSelected(created);
          }}
        />
      )}

      {selected && (
        <CalendarEntryDetailModal
          initial={selected}
          people={directory.people}
          nameOf={directory.nameOf}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => {
            setSelected(null);
            const url = new URL(window.location.href);
            if (url.searchParams.has("entry")) {
              url.searchParams.delete("entry");
              window.history.replaceState(
                null,
                "",
                `${url.pathname}${url.search}${url.hash}`,
              );
            }
            reload();
          }}
          onChanged={() => reload()}
        />
      )}
    </div>
  );
}

function Summary({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-white/10 p-3 backdrop-blur">
      <p className="text-xs text-on-primary/80">{label}</p>
      <p className="mt-1 text-xl font-semibold">{value}</p>
    </div>
  );
}

function IconButton({
  children,
  label,
  onClick,
}: {
  children: ReactNode;
  label: string;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      onClick={onClick}
      className="grid h-9 w-9 place-items-center rounded-lg border border-asquare-border text-muted transition hover:border-asquare-border-strong hover:bg-asquare-primary/10 hover:text-asquare-accent"
    >
      {children}
    </button>
  );
}

function EntryCard({
  entry,
  disabled,
  onOpen,
}: {
  entry: CalendarEntryListItem;
  disabled: boolean;
  onOpen: () => void;
}) {
  const project = isProject(entry);
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onOpen}
      className="block w-full p-5 text-left transition hover:bg-asquare-primary/10 disabled:opacity-60"
    >
      <div className="flex items-start gap-3">
        <span
          className={`mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full ${ENTRY_TYPE_DOT[entry.entryType]}`}
        />
        <div className="min-w-0">
          <p className="font-semibold text-primary">{entry.title}</p>
          <p className="mt-1 flex flex-wrap items-center gap-2 text-xs text-muted">
            {ENTRY_TYPE_LABEL[entry.entryType]}
            <Badge tone={STATUS_TONE[entry.status]}>{entry.status}</Badge>
          </p>
        </div>
      </div>
      <dl className="mt-4 space-y-2 pl-5 text-xs text-muted">
        <Info icon={<FiClock />} text={entryTimeText(entry)} />
        {!project && (
          <Info icon={<FiMapPin />} text={LOCATION_LABEL[entry.locationType]} />
        )}
        {entry.department && (
          <div className="flex items-center">{entry.department.name}</div>
        )}
        {entry.clientNameSnapshot && (
          <div>Client: {entry.clientNameSnapshot}</div>
        )}
      </dl>
    </button>
  );
}

function entryTimeText(entry: CalendarEntryListItem): string {
  if (entry.isAllDay || isProject(entry)) {
    return entry.startDate && entry.endDate && entry.startDate !== entry.endDate
      ? `All day (${formatDateOnly(entry.startDate)} - ${formatDateOnly(entry.endDate)})`
      : "All day";
  }
  return `${formatTimeOnly(entry.startsAt, entry.timeZoneId)} - ${formatTimeOnly(entry.endsAt, entry.timeZoneId)}${entry.timeZoneId ? ` (${entry.timeZoneId})` : ""}`;
}

function Info({ icon, text }: { icon: ReactNode; text: string }) {
  return (
    <div className="flex items-center gap-2">
      <span className="text-subtle">{icon}</span>
      <span>{text}</span>
    </div>
  );
}

function CalendarDay({
  date,
  inMonth,
  isToday,
  selected,
  entries,
  onSelect,
}: {
  date: Date;
  inMonth: boolean;
  isToday: boolean;
  selected: boolean;
  entries: CalendarEntryListItem[];
  onSelect: () => void;
}) {
  return (
    <button
      type="button"
      onClick={onSelect}
      className={`min-h-24 border-b border-r border-asquare-border p-2.5 text-left transition last:border-r-0 ${inMonth ? "hover:bg-asquare-primary/10" : "bg-asquare-muted text-subtle"} ${selected ? "bg-asquare-primary/10 ring-2 ring-inset ring-asquare-ring" : ""}`}
    >
      <span
        className={`grid h-7 w-7 place-items-center rounded-full text-xs font-semibold ${selected ? "bg-asquare-primary text-on-primary" : isToday ? "bg-asquare-primary/15 text-asquare-accent" : inMonth ? "text-muted" : "text-subtle"}`}
      >
        {date.getDate()}
      </span>
      {entries.length > 0 && (
        <div className="mt-3 space-y-1.5">
          {entries.slice(0, 2).map((entry) => (
            <span
              key={entry.id}
              className={`flex items-center gap-1.5 truncate text-[10px] font-medium ${entry.status === "Scheduled" ? "text-muted" : "text-subtle line-through"}`}
            >
              <span
                className={`h-1.5 w-1.5 shrink-0 rounded-full ${ENTRY_TYPE_DOT[entry.entryType]}`}
              />
              {entry.title}
            </span>
          ))}
          {entries.length > 2 && (
            <span className="text-[10px] font-semibold text-asquare-accent">
              +{entries.length - 2} more
            </span>
          )}
        </div>
      )}
    </button>
  );
}
