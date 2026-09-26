"use client";

import { useMemo, useState } from "react";
import { FiArchive, FiPlus, FiSearch } from "react-icons/fi";
import type { ChatConversation } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { conversationTitle, formatListTime, previewText } from "../lib/chat-format";
import { ChatAvatar, ConnectionBadge, IconButton, Spinner, secondaryButtonClass, inputClass } from "./shared/chat-ui";

export function ConversationList({ onNew }: { onNew: () => void }) {
  const { state, myEmployeeId, actions } = useChat();
  const [query, setQuery] = useState("");

  const items = useMemo(() => {
    const needle = query.trim().toLowerCase();
    return Object.values(state.conversations)
      .filter((conversation) => conversation.isArchived === state.showArchived)
      .filter((conversation) => {
        if (!needle) return true;
        return (
          conversationTitle(conversation, myEmployeeId).toLowerCase().includes(needle) ||
          (conversation.lastMessage?.body ?? "").toLowerCase().includes(needle)
        );
      })
      .sort((a, b) => timeOf(b) - timeOf(a));
  }, [state.conversations, state.showArchived, query, myEmployeeId]);

  const archivedCount = useMemo(
    () => Object.values(state.conversations).filter((c) => c.isArchived).length,
    [state.conversations],
  );
  const totalUnread = useMemo(
    () => Object.values(state.conversations).filter((c) => !c.isArchived).reduce((sum, c) => sum + c.unreadCount, 0),
    [state.conversations],
  );

  return (
    <div className="flex h-full min-h-0 flex-col">
      <div className="space-y-3 border-b border-asquare-border p-4">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="flex items-center gap-2 text-base font-semibold">
              Messages
              {totalUnread > 0 && (
                <span data-testid="chat-total-unread" className="rounded-full bg-asquare-primary px-2 py-0.5 text-[10px] font-bold text-on-primary">
                  {totalUnread > 99 ? "99+" : totalUnread}
                </span>
              )}
            </h2>
            <ConnectionBadge status={state.status} />
          </div>
          <IconButton label="New conversation" onClick={onNew} className="bg-asquare-primary text-on-primary hover:bg-asquare-primary hover:text-on-primary hover:opacity-90">
            <FiPlus aria-hidden />
          </IconButton>
        </div>
        <label className="relative block">
          <span className="sr-only">Search conversations</span>
          <FiSearch aria-hidden className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle" />
          <input
            type="search"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search conversations"
            className={`${inputClass} pl-9`}
          />
        </label>
        <div role="tablist" aria-label="Conversation filter" className="flex gap-1 rounded-lg bg-asquare-muted p-1 text-xs font-semibold">
          {([false, true] as const).map((archived) => (
            <button
              key={String(archived)}
              role="tab"
              aria-selected={state.showArchived === archived}
              type="button"
              onClick={() => actions.setShowArchived(archived)}
              className={`flex-1 rounded-md px-2 py-1.5 transition ${state.showArchived === archived ? "bg-asquare-panel text-primary shadow-card" : "text-muted hover:text-primary"}`}
            >
              {archived ? `Archived${archivedCount ? ` (${archivedCount})` : ""}` : "Active"}
            </button>
          ))}
        </div>
      </div>

      <div className="min-h-0 flex-1 overflow-y-auto" data-testid="chat-conversation-list">
        {!state.conversationsLoaded && (
          <div className="flex items-center justify-center gap-2 p-8 text-sm text-muted"><Spinner /> Loading conversations…</div>
        )}
        {state.conversationsError && (
          <div role="alert" className="m-4 space-y-2 rounded-lg border border-asquare-destructive/40 p-3 text-xs text-asquare-destructive">
            <p>{state.conversationsError}</p>
            <button type="button" className={secondaryButtonClass} onClick={() => void actions.refresh()}>Retry</button>
          </div>
        )}
        {state.conversationsLoaded && !state.conversationsError && items.length === 0 && (
          <div className="p-8 text-center text-sm text-muted">
            {query ? "No conversations match your search." : state.showArchived ? (
              <span className="flex flex-col items-center gap-2"><FiArchive aria-hidden className="text-2xl text-subtle" />Nothing archived.</span>
            ) : (
              <span className="flex flex-col items-center gap-3">
                No conversations yet.
                <button type="button" onClick={onNew} className={secondaryButtonClass}>Start one</button>
              </span>
            )}
          </div>
        )}
        <ul>
          {items.map((conversation) => (
            <ConversationRow
              key={conversation.id}
              conversation={conversation}
              selected={state.selectedId === conversation.id}
              myEmployeeId={myEmployeeId}
              typing={Object.values(state.typing[conversation.id] ?? {})}
              onSelect={() => actions.select(conversation.id)}
            />
          ))}
        </ul>
      </div>
    </div>
  );
}

const timeOf = (conversation: ChatConversation) =>
  conversation.lastMessage ? new Date(conversation.lastMessage.createdAt).getTime() : 0;

function ConversationRow({
  conversation,
  selected,
  myEmployeeId,
  typing,
  onSelect,
}: {
  conversation: ChatConversation;
  selected: boolean;
  myEmployeeId: string | null;
  typing: { displayName: string }[];
  onSelect: () => void;
}) {
  const title = conversationTitle(conversation, myEmployeeId);
  const isGroup = conversation.type === "Group";
  const other = conversation.participants.find((p) => p.employeeId !== myEmployeeId);
  const unread = conversation.unreadCount;
  return (
    <li>
      <button
        type="button"
        onClick={onSelect}
        aria-current={selected ? "true" : undefined}
        data-conversation-id={conversation.id}
        className={`flex w-full items-center gap-3 px-4 py-3 text-left transition focus-visible:outline focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-asquare-primary ${
          selected ? "bg-asquare-muted" : "hover:bg-asquare-muted/60"
        }`}
      >
        <ChatAvatar name={title} seed={isGroup ? conversation.id : other?.employeeId} group={isGroup} size="md" />
        <span className="min-w-0 flex-1">
          <span className="flex items-baseline justify-between gap-2">
            <span className={`truncate text-sm ${unread > 0 ? "font-bold" : "font-medium"}`}>{title}</span>
            <span className={`shrink-0 text-[11px] ${unread > 0 ? "font-semibold text-asquare-primary" : "text-subtle"}`}>
              {formatListTime(conversation.lastMessage?.createdAt)}
            </span>
          </span>
          <span className="mt-0.5 flex items-center justify-between gap-2">
            <span className={`truncate text-xs ${unread > 0 ? "text-primary" : "text-muted"}`}>
              {typing.length > 0 ? (
                <span className="italic text-asquare-primary">
                  {typing.length === 1 ? `${typing[0].displayName.split(" ")[0]} is typing…` : "Several people are typing…"}
                </span>
              ) : (
                previewText(conversation.lastMessage, myEmployeeId, isGroup)
              )}
            </span>
            {unread > 0 && (
              <span
                data-testid="chat-unread-badge"
                aria-label={`${unread} unread`}
                className="grid h-5 min-w-5 shrink-0 place-items-center rounded-full bg-asquare-primary px-1.5 text-[10px] font-bold text-on-primary"
              >
                {unread > 99 ? "99+" : unread}
              </span>
            )}
          </span>
        </span>
      </button>
    </li>
  );
}
