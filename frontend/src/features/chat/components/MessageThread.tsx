"use client";

import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { FiArrowDown } from "react-icons/fi";
import type { ChatConversation, ChatMessage } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { formatDayLabel, participantName, sameDay } from "../lib/chat-format";
import { useChatDisplayPrefs } from "../lib/chat-prefs";
import { MessageItem, PendingItem } from "./MessageItem";
import { PinnedBar } from "./PinnedBar";
import { Spinner, secondaryButtonClass } from "./shared/chat-ui";

const NEAR_BOTTOM_PX = 96;
const NEAR_TOP_PX = 80;
const GROUP_GAP_MS = 5 * 60 * 1000;

export function MessageThread({
  conversation,
}: {
  conversation: ChatConversation;
}) {
  const { state, myEmployeeId, actions } = useChat();
  const thread = state.threads[conversation.id];
  const messages = useMemo(() => thread?.messages ?? [], [thread?.messages]);
  const pending = thread?.pending ?? [];
  const prefs = useChatDisplayPrefs(conversation.id);
  const typing = prefs.showTyping
    ? Object.entries(state.typing[conversation.id] ?? {}).map(
        ([employeeId, entry]) => ({ employeeId, ...entry }),
      )
    : [];

  const scroller = useRef<HTMLDivElement>(null);
  const bottomRef = useRef<HTMLDivElement>(null);
  const [atBottom, setAtBottom] = useState(true);
  const [newBelow, setNewBelow] = useState(0);
  const atBottomRef = useRef(true);
  const lastCount = useRef(0);
  const prependAnchor = useRef<{ height: number; top: number } | null>(null);
  const firstScroll = useRef(true);

  const scrollToBottom = useCallback((smooth: boolean) => {
    bottomRef.current?.scrollIntoView({
      behavior: smooth ? "smooth" : "auto",
      block: "end",
    });
  }, []);

  const onScroll = useCallback(() => {
    const el = scroller.current;
    if (!el) return;
    const near =
      el.scrollHeight - el.scrollTop - el.clientHeight < NEAR_BOTTOM_PX;
    atBottomRef.current = near;
    setAtBottom(near);
    if (near) setNewBelow(0);
    if (el.scrollTop < NEAR_TOP_PX && thread?.hasMore && !thread.loadingOlder) {
      prependAnchor.current = { height: el.scrollHeight, top: el.scrollTop };
      void actions.loadOlder(conversation.id);
    }
  }, [actions, conversation.id, thread?.hasMore, thread?.loadingOlder]);

  // New content: stick to the bottom if we were there (or the newest message is mine); otherwise count what is below.
  useLayoutEffect(() => {
    const el = scroller.current;
    if (!el || !thread?.loaded) return;

    if (prependAnchor.current) {
      // Older history was inserted above: keep the same message under the cursor.
      el.scrollTop =
        el.scrollHeight -
        prependAnchor.current.height +
        prependAnchor.current.top;
      prependAnchor.current = null;
      lastCount.current = messages.length + pending.length;
      return;
    }

    const total = messages.length + pending.length;
    const last = pending.length > 0 ? null : messages[messages.length - 1];
    const lastIsMine =
      pending.length > 0 || last?.senderEmployeeId === myEmployeeId;
    if (firstScroll.current) {
      scrollToBottom(false);
      firstScroll.current = false;
    } else if (total > lastCount.current) {
      if (atBottomRef.current || lastIsMine) scrollToBottom(true);
      else setNewBelow((n) => n + (total - lastCount.current));
    }
    lastCount.current = total;
  }, [messages, pending.length, thread?.loaded, myEmployeeId, scrollToBottom]);

  // Mark as read when the newest message is on screen in a visible tab.
  const latest = messages[messages.length - 1];
  useEffect(() => {
    if (!latest) return;
    const mark = () => {
      if (document.visibilityState === "visible" && atBottomRef.current)
        actions.markRead(conversation.id, latest.sequence);
    };
    mark();
    document.addEventListener("visibilitychange", mark);
    return () => document.removeEventListener("visibilitychange", mark);
  }, [actions, conversation.id, latest, atBottom]);

  // Read receipts: under my newest message, who has read at least that far.
  const others = conversation.participants.filter(
    (p) => p.employeeId !== myEmployeeId,
  );
  const lastMine = [...messages]
    .reverse()
    .find((m) => m.senderEmployeeId === myEmployeeId && !m.deletedAt);
  const isGroup = conversation.type === "Group";
  // Sent -> Delivered -> Seen. A group is "Delivered" once everyone else has it, and names who has seen it.
  const receipt = useMemo(() => {
    if (!lastMine || !prefs.showReadStatus || others.length === 0) return null;
    const readers = others.filter(
      (p) => p.lastReadSequence >= lastMine.sequence,
    );
    if (readers.length > 0) {
      if (!isGroup) return "Seen";
      const names = readers.map(
        (p) => (p.nickname ?? p.displayName).split(" ")[0],
      );
      return `Seen by ${names.length > 3 ? `${names.slice(0, 3).join(", ")} and ${names.length - 3} more` : names.join(", ")}`;
    }
    return others.every((p) => p.lastDeliveredSequence >= lastMine.sequence)
      ? "Delivered"
      : "Sent";
  }, [lastMine, others, prefs.showReadStatus, isGroup]);
  const rows = useMemo(() => buildRows(messages), [messages]);

  if (!thread || (thread.loading && !thread.loaded)) {
    return (
      <div className="flex flex-1 items-center justify-center gap-2 text-sm text-muted">
        <Spinner /> Loading messages…
      </div>
    );
  }
  if (thread.error && !thread.loaded) {
    return (
      <div
        role="alert"
        className="flex flex-1 flex-col items-center justify-center gap-3 p-6 text-center text-sm text-asquare-destructive"
      >
        {thread.error}
        <button
          type="button"
          className={secondaryButtonClass}
          onClick={() => void actions.reloadThread(conversation.id)}
        >
          Retry
        </button>
      </div>
    );
  }

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <PinnedBar conversationId={conversation.id} />
      <div className="relative min-h-0 flex-1">
        <div
          ref={scroller}
          onScroll={onScroll}
          className="absolute inset-0 overflow-y-auto overflow-x-hidden px-4 py-4"
          data-testid="chat-thread"
          aria-live="polite"
          aria-label="Messages"
        >
          {thread.loadingOlder && (
            <div className="flex justify-center py-2 text-muted">
              <Spinner />
            </div>
          )}
          {!thread.hasMore && messages.length > 0 && (
            <p className="pb-2 text-center text-[11px] text-subtle">
              {isGroup
                ? "This is the start of the group's history for you."
                : "This is the start of your conversation."}
            </p>
          )}
          {thread.hasMore && !thread.loadingOlder && (
            <div className="flex justify-center pb-2">
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => void actions.loadOlder(conversation.id)}
              >
                Load earlier messages
              </button>
            </div>
          )}
          {messages.length === 0 && pending.length === 0 && (
            <p className="py-16 text-center text-sm text-muted">
              No messages yet. Say hello!
            </p>
          )}

          {rows.map((row) =>
            row.kind === "day" ? (
              <div
                key={row.key}
                className="my-4 flex items-center gap-3 text-[11px] font-medium text-subtle"
                role="separator"
              >
                <span className="h-px flex-1 bg-asquare-border" />
                {formatDayLabel(row.iso)}
                <span className="h-px flex-1 bg-asquare-border" />
              </div>
            ) : (
              <MessageItem
                key={row.message.id}
                message={row.message}
                mine={row.message.senderEmployeeId === myEmployeeId}
                showHeader={row.showHeader}
                receipt={
                  lastMine && row.message.id === lastMine.id ? receipt : null
                }
              />
            ),
          )}

          {pending.map((item) => (
            <PendingItem
              key={item.clientMessageId}
              conversationId={conversation.id}
              pending={item}
            />
          ))}

          {typing.length > 0 && (
            <div
              data-testid="chat-typing"
              className="mt-3 flex items-center gap-2 px-1 text-xs italic text-muted"
              aria-live="polite"
            >
              <span aria-hidden className="flex gap-0.5">
                {[0, 150, 300].map((delay) => (
                  <span
                    key={delay}
                    className="h-1.5 w-1.5 animate-bounce rounded-full bg-asquare-primary"
                    style={{ animationDelay: `${delay}ms` }}
                  />
                ))}
              </span>
              {typingLabel(
                typing.map((t) =>
                  participantName(conversation, t.employeeId, t.displayName),
                ),
              )}
            </div>
          )}
          <div ref={bottomRef} />
        </div>

        {!atBottom && (
          <button
            type="button"
            onClick={() => {
              scrollToBottom(true);
              setNewBelow(0);
            }}
            className="absolute bottom-3 left-1/2 inline-flex -translate-x-1/2 items-center gap-1.5 rounded-full bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary shadow-card"
          >
            <FiArrowDown aria-hidden />
            {newBelow > 0
              ? `${newBelow} new message${newBelow === 1 ? "" : "s"}`
              : "Jump to latest"}
          </button>
        )}
      </div>
    </div>
  );
}

type Row =
  | { kind: "day"; key: string; iso: string }
  | { kind: "message"; message: ChatMessage; showHeader: boolean };

function buildRows(messages: ChatMessage[]): Row[] {
  const rows: Row[] = [];
  let previous: ChatMessage | null = null;
  for (const message of messages) {
    const date = new Date(message.createdAt);
    const newDay = !previous || !sameDay(new Date(previous.createdAt), date);
    if (newDay)
      rows.push({
        kind: "day",
        key: `day-${message.id}`,
        iso: message.createdAt,
      });
    const showHeader =
      newDay ||
      !previous ||
      previous.senderEmployeeId !== message.senderEmployeeId ||
      date.getTime() - new Date(previous.createdAt).getTime() > GROUP_GAP_MS;
    rows.push({ kind: "message", message, showHeader });
    previous = message;
  }
  return rows;
}

function typingLabel(names: string[]): string {
  const first = names.map((n) => n.split(" ")[0]);
  if (first.length === 1) return `${first[0]} is typing…`;
  if (first.length === 2) return `${first[0]} and ${first[1]} are typing…`;
  return "Several people are typing…";
}
