"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { PAGE_HREFS } from "@/shared/config";
import {
  rankSearchItems,
  searchItemKey,
} from "@/shared/helpers/workspace-search.helpers";
import { api, collectPages } from "@/shared/lib/api";
import type {
  CalendarListFilter,
  ProjectSummary,
  TaskDetail,
} from "@/shared/lib/api";
import type { ChatSearchItem } from "@/shared/stores/chat-search.store";
import type { SearchItem } from "@/shared/types";

const PAGE_SIZE = 100;
const MAX_INDEX_PAGES = 10;
const QUERY_DEBOUNCE_MS = 250;
const RESULT_LIMIT = 6;
const MEETING_FILTERS: CalendarListFilter[] = [
  "DepartmentMeetings",
  "ClientMeetings",
  "OnSiteMeetings",
];

interface SearchIndex {
  tasks: TaskDetail[];
  projects: ProjectSummary[];
  truncated: boolean;
  failed: boolean;
}

interface WorkspaceSearchState {
  results: SearchItem[];
  validatedRecentSearches: SearchItem[];
  loading: boolean;
  failed: boolean;
  truncated: boolean;
}

const taskItem = (task: TaskDetail): SearchItem => ({
  id: task.id,
  type: "Task",
  name: task.title,
  href: `${PAGE_HREFS.tasks}?task=${encodeURIComponent(task.id)}`,
});

const projectItem = (project: ProjectSummary): SearchItem => ({
  id: project.id,
  type: "Project",
  name: project.name,
  href: `/projects/${encodeURIComponent(project.id)}`,
});

const meetingItem = (meeting: { id: string; title: string }): SearchItem => ({
  id: meeting.id,
  type: "Meeting",
  name: meeting.title,
  href: `${PAGE_HREFS.meetings}?entry=${encodeURIComponent(meeting.id)}`,
});

const chatItem = (chat: ChatSearchItem): SearchItem => ({
  id: chat.conversationId,
  type: "Chat",
  name: chat.title,
  href: `${PAGE_HREFS.chat}?c=${encodeURIComponent(chat.conversationId)}`,
});

async function loadIndex(signal: AbortSignal): Promise<SearchIndex> {
  const [tasks, projects] = await Promise.allSettled([
    collectPages(
      (page) =>
        api.tasks.list(
          { page, pageSize: PAGE_SIZE, includeArchived: false },
          signal,
        ),
      MAX_INDEX_PAGES,
    ),
    collectPages(
      (page) =>
        api.projects.list(
          { page, pageSize: PAGE_SIZE, includeArchived: false },
          signal,
        ),
      MAX_INDEX_PAGES,
    ),
  ]);

  return {
    tasks: tasks.status === "fulfilled" ? tasks.value.items : [],
    projects: projects.status === "fulfilled" ? projects.value.items : [],
    truncated:
      (tasks.status === "fulfilled" && tasks.value.truncated) ||
      (projects.status === "fulfilled" && projects.value.truncated),
    failed: tasks.status === "rejected" || projects.status === "rejected",
  };
}

async function searchMeetings(query: string, signal: AbortSignal) {
  const pages = await Promise.allSettled(
    MEETING_FILTERS.map((filter) =>
      api.calendar.list(
        {
          filter,
          status: "Any",
          search: query,
          page: 1,
          pageSize: RESULT_LIMIT,
        },
        signal,
      ),
    ),
  );
  return {
    items: pages.flatMap((page) =>
      page.status === "fulfilled" ? page.value.items.map(meetingItem) : [],
    ),
    failed: pages.some((page) => page.status === "rejected"),
  };
}

async function validateRecentItem(
  item: SearchItem,
  signal: AbortSignal,
): Promise<SearchItem | null> {
  switch (item.type) {
    case "Task": {
      const task = await api.tasks.byId(item.id, signal);
      return task ? taskItem(task) : null;
    }
    case "Project": {
      const project = await api.projects.overview(item.id, signal);
      return project ? projectItem(project.project) : null;
    }
    case "Meeting": {
      const meeting = await api.calendar.byId(item.id, signal);
      return meeting &&
        (meeting.entryType === "DepartmentMeeting" ||
          meeting.entryType === "ClientMeeting" ||
          meeting.entryType === "OnSiteMeeting")
        ? meetingItem(meeting)
        : null;
    }
    case "Chat":
      return null;
  }
}

export function useWorkspaceSearch(
  query: string,
  recentSearches: SearchItem[],
  chatItems: ChatSearchItem[],
): WorkspaceSearchState {
  const [remoteResults, setRemoteResults] = useState<SearchItem[]>([]);
  const [validatedRemoteRecentSearches, setValidatedRemoteRecentSearches] =
    useState<SearchItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [failed, setFailed] = useState(false);
  const [truncated, setTruncated] = useState(false);
  const indexPromise = useRef<Promise<SearchIndex> | null>(null);
  const indexController = useRef<AbortController | null>(null);
  const normalizedQuery = query.trim().toLowerCase();

  const chats = useMemo(
    () => new Map(chatItems.map((item) => [item.conversationId, item])),
    [chatItems],
  );
  const chatResults = useMemo(
    () =>
      rankSearchItems(chatItems.map(chatItem), normalizedQuery, RESULT_LIMIT),
    [chatItems, normalizedQuery],
  );

  useEffect(
    () => () => {
      indexController.current?.abort();
    },
    [],
  );

  useEffect(() => {
    const remoteRecentSearches = recentSearches.filter(
      (item) => item.type !== "Chat",
    );
    if (remoteRecentSearches.length === 0) {
      setValidatedRemoteRecentSearches([]);
      return;
    }

    const controller = new AbortController();
    void Promise.allSettled(
      remoteRecentSearches.map((item) =>
        validateRecentItem(item, controller.signal),
      ),
    ).then((outcomes) => {
      if (controller.signal.aborted) return;
      const valid = outcomes.flatMap((outcome) =>
        outcome.status === "fulfilled" && outcome.value ? [outcome.value] : [],
      );
      setValidatedRemoteRecentSearches(valid);
    });
    return () => controller.abort();
  }, [recentSearches]);

  useEffect(() => {
    if (normalizedQuery.length < 2) {
      setRemoteResults([]);
      setLoading(false);
      setFailed(false);
      setTruncated(false);
      return;
    }

    const queryController = new AbortController();
    const handle = window.setTimeout(() => {
      setLoading(true);
      setFailed(false);

      if (!indexPromise.current) {
        indexController.current = new AbortController();
        indexPromise.current = loadIndex(indexController.current.signal).catch(
          (error) => {
            indexPromise.current = null;
            throw error;
          },
        );
      }

      void Promise.allSettled([
        indexPromise.current,
        searchMeetings(normalizedQuery, queryController.signal),
      ]).then((outcomes) => {
        if (queryController.signal.aborted) return;

        const [indexOutcome, meetingsOutcome] = outcomes;
        const items: SearchItem[] = [];
        if (indexOutcome.status === "fulfilled") {
          items.push(
            ...indexOutcome.value.tasks.map(taskItem),
            ...indexOutcome.value.projects.map(projectItem),
          );
          setTruncated(indexOutcome.value.truncated);
          if (indexOutcome.value.failed) indexPromise.current = null;
        } else {
          setTruncated(false);
        }
        if (meetingsOutcome.status === "fulfilled") {
          items.push(...meetingsOutcome.value.items);
        }

        setRemoteResults(rankSearchItems(items, normalizedQuery, RESULT_LIMIT));
        setFailed(
          outcomes.some((outcome) => outcome.status === "rejected") ||
            (indexOutcome.status === "fulfilled" && indexOutcome.value.failed) ||
            (meetingsOutcome.status === "fulfilled" &&
              meetingsOutcome.value.failed),
        );
        setLoading(false);
      });
    }, QUERY_DEBOUNCE_MS);

    return () => {
      window.clearTimeout(handle);
      queryController.abort();
    };
  }, [normalizedQuery]);

  const results = useMemo(
    () =>
      rankSearchItems(
        [...remoteResults, ...chatResults],
        normalizedQuery,
        RESULT_LIMIT,
      ),
    [chatResults, normalizedQuery, remoteResults],
  );
  const validatedRecentSearches = useMemo(() => {
    const remote = new Map(
      validatedRemoteRecentSearches.map((item) => [searchItemKey(item), item]),
    );
    const valid = recentSearches.flatMap((item) => {
      if (item.type === "Chat") {
        const chat = chats.get(item.id);
        return chat ? [chatItem(chat)] : [];
      }
      const current = remote.get(searchItemKey(item));
      return current ? [current] : [];
    });
    return valid.filter(
      (item, index, all) =>
        all.findIndex(
          (candidate) => searchItemKey(candidate) === searchItemKey(item),
        ) === index,
    );
  }, [chats, recentSearches, validatedRemoteRecentSearches]);

  return {
    results,
    validatedRecentSearches,
    loading,
    failed,
    truncated,
  };
}
