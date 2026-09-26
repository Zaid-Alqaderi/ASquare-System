"use client";

import { useEffect, useRef, useState } from "react";
import { FiAlertCircle, FiEdit2, FiRefreshCw, FiTrash2, FiX } from "react-icons/fi";
import type { ChatMessage } from "@/shared/lib/api";
import { CHAT_EDIT_WINDOW_MS, CHAT_MESSAGE_MAX_LENGTH } from "@/shared/lib/api/clients/chat.client";
import { useChat } from "../hooks/ChatProvider";
import type { PendingMessage } from "../lib/chat-state";
import { formatClock } from "../lib/chat-format";
import { AttachmentView } from "./shared/AttachmentView";
import { ChatAvatar, IconButton, Spinner, primaryButtonClass, secondaryButtonClass } from "./shared/chat-ui";

/** Keeps URLs in message text clickable without ever injecting HTML (text nodes and anchors only). */
function linkify(text: string, mine: boolean) {
  const parts = text.split(/(https?:\/\/[^\s<]+)/g);
  return parts.map((part, index) =>
    /^https?:\/\//.test(part) ? (
      <a
        key={index}
        href={part}
        target="_blank"
        rel="noopener noreferrer"
        className={`break-all underline ${mine ? "text-on-primary" : "text-asquare-accent"}`}
      >
        {part}
      </a>
    ) : (
      <span key={index}>{part}</span>
    ),
  );
}

export function MessageItem({
  message,
  mine,
  showHeader,
  isGroup,
  seenBy,
}: {
  message: ChatMessage;
  mine: boolean;
  /** First message of a run by the same sender: shows the avatar and name. */
  showHeader: boolean;
  isGroup: boolean;
  /** Names of people who have read up to this message (shown under the latest own message only). */
  seenBy: string[] | null;
}) {
  const { actions } = useChat();
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(message.body ?? "");
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const editRef = useRef<HTMLTextAreaElement>(null);

  // The 15-minute edit/delete window closes on its own; re-render when it does so the buttons disappear.
  const [, tick] = useState(0);
  const age = Date.now() - new Date(message.createdAt).getTime();
  const windowOpen = mine && !message.deletedAt && age < CHAT_EDIT_WINDOW_MS;
  useEffect(() => {
    if (!windowOpen) return;
    const timer = window.setTimeout(() => tick((n) => n + 1), CHAT_EDIT_WINDOW_MS - age + 250);
    return () => window.clearTimeout(timer);
  }, [windowOpen, age]);

  useEffect(() => {
    if (editing) {
      editRef.current?.focus();
      editRef.current?.setSelectionRange(draft.length, draft.length);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [editing]);

  const save = async () => {
    const body = draft.trim();
    if (!body || body === (message.body ?? "")) {
      setEditing(false);
      return;
    }
    setBusy(true);
    setError(null);
    const result = await actions.edit(message.conversationId, message, body);
    setBusy(false);
    if (result.ok) setEditing(false);
    else setError(result.message);
  };

  const remove = async () => {
    setBusy(true);
    setError(null);
    const result = await actions.remove(message.conversationId, message);
    setBusy(false);
    if (!result.ok) {
      setError(result.message);
      setConfirmDelete(false);
    }
  };

  const bubble = mine
    ? "bg-asquare-primary text-on-primary rounded-2xl rounded-br-md"
    : "bg-asquare-muted text-primary rounded-2xl rounded-bl-md";

  return (
    <div
      data-testid="chat-message"
      data-message-id={message.id}
      data-sequence={message.sequence}
      className={`group flex gap-2 ${mine ? "flex-row-reverse" : ""} ${showHeader ? "mt-3" : "mt-0.5"}`}
    >
      <div className="w-8 shrink-0">
        {showHeader && !mine && <ChatAvatar name={message.senderDisplayName} seed={message.senderEmployeeId} size="sm" />}
      </div>
      <div className={`flex min-w-0 max-w-[78%] flex-col ${mine ? "items-end" : "items-start"}`}>
        {showHeader && (
          <span className="mb-1 flex items-baseline gap-2 px-1 text-[11px] text-muted">
            {!mine && <span className="font-semibold text-primary">{message.senderDisplayName}</span>}
            <time dateTime={message.createdAt}>{formatClock(message.createdAt)}</time>
          </span>
        )}

        {message.deletedAt ? (
          <p className="rounded-2xl border border-dashed border-asquare-border px-3 py-2 text-xs italic text-subtle" data-testid="chat-deleted">
            This message was deleted
          </p>
        ) : editing ? (
          <div className="w-full min-w-[16rem] space-y-2">
            <textarea
              ref={editRef}
              value={draft}
              rows={Math.min(8, Math.max(2, draft.split("\n").length))}
              maxLength={CHAT_MESSAGE_MAX_LENGTH}
              aria-label="Edit message"
              onChange={(event) => setDraft(event.target.value)}
              onKeyDown={(event) => {
                if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
                  event.preventDefault();
                  void save();
                } else if (event.key === "Escape") {
                  setEditing(false);
                  setDraft(message.body ?? "");
                  setError(null);
                }
              }}
              className="w-full rounded-lg border border-asquare-primary bg-asquare-bg p-2 text-sm text-primary outline-none"
            />
            <div className="flex justify-end gap-2">
              <button type="button" className={secondaryButtonClass} onClick={() => { setEditing(false); setDraft(message.body ?? ""); setError(null); }}>Cancel</button>
              <button type="button" className={primaryButtonClass} disabled={busy || !draft.trim()} onClick={() => void save()}>
                {busy ? <Spinner /> : "Save"}
              </button>
            </div>
          </div>
        ) : (
          <div className={`relative flex items-start gap-1 ${mine ? "flex-row-reverse" : ""}`}>
            <div className="flex min-w-0 flex-col gap-1.5">
              {message.body && (
                <p className={`whitespace-pre-wrap break-words px-3 py-2 text-sm leading-relaxed ${bubble}`}>
                  {linkify(message.body, mine)}
                  {message.editedAt && (
                    <span className={`ml-1.5 text-[10px] ${mine ? "text-on-primary/70" : "text-subtle"}`} title={`Edited ${formatClock(message.editedAt)}`}>
                      (edited)
                    </span>
                  )}
                </p>
              )}
              {message.attachments.map((attachment) => (
                <AttachmentView key={attachment.attachmentId} conversationId={message.conversationId} attachment={attachment} mine={mine} />
              ))}
            </div>
            {windowOpen && !confirmDelete && (
              <div className="flex shrink-0 items-center opacity-0 transition focus-within:opacity-100 group-hover:opacity-100">
                {message.body !== null && (
                  <IconButton label="Edit message" onClick={() => { setDraft(message.body ?? ""); setEditing(true); }}>
                    <FiEdit2 aria-hidden />
                  </IconButton>
                )}
                <IconButton label="Delete message" onClick={() => setConfirmDelete(true)}>
                  <FiTrash2 aria-hidden />
                </IconButton>
              </div>
            )}
          </div>
        )}

        {confirmDelete && (
          <div className="mt-1 flex items-center gap-2 text-xs" role="alertdialog" aria-label="Confirm delete">
            <span className="text-muted">Delete this message for everyone?</span>
            <button type="button" className="font-semibold text-asquare-destructive hover:underline" disabled={busy} onClick={() => void remove()}>
              {busy ? "Deleting…" : "Delete"}
            </button>
            <button type="button" className="font-semibold text-muted hover:underline" onClick={() => setConfirmDelete(false)}>Cancel</button>
          </div>
        )}
        {error && <p role="alert" className="mt-1 flex items-center gap-1 text-[11px] text-asquare-destructive"><FiAlertCircle aria-hidden />{error}</p>}
        {seenBy && seenBy.length > 0 && (
          <p data-testid="chat-seen-by" className="mt-1 px-1 text-[10px] text-subtle">
            {isGroup ? `Seen by ${seenBy.length > 3 ? `${seenBy.slice(0, 3).join(", ")} and ${seenBy.length - 3} more` : seenBy.join(", ")}` : "Seen"}
          </p>
        )}
      </div>
    </div>
  );
}

/** A message that has not been confirmed by the server yet: sending, or failed with a way to retry. */
export function PendingItem({
  conversationId,
  pending,
}: {
  conversationId: string;
  pending: PendingMessage;
}) {
  const { actions } = useChat();
  const failed = pending.status === "failed";
  return (
    <div data-testid="chat-pending" data-status={pending.status} className="mt-1 flex flex-row-reverse gap-2">
      <div className="w-8 shrink-0" />
      <div className="flex max-w-[78%] flex-col items-end gap-1.5">
        {pending.body && (
          <p className={`whitespace-pre-wrap break-words rounded-2xl rounded-br-md px-3 py-2 text-sm leading-relaxed ${failed ? "border border-asquare-destructive bg-asquare-destructive/10 text-primary" : "bg-asquare-primary/70 text-on-primary"}`}>
            {pending.body}
          </p>
        )}
        {pending.attachments.map((attachment) => (
          <span key={attachment.attachmentId} className="rounded-lg border border-asquare-border px-2 py-1 text-xs text-muted">
            {attachment.originalName}
          </span>
        ))}
        {failed ? (
          <div className="flex flex-wrap items-center justify-end gap-2 text-[11px] text-asquare-destructive" role="alert">
            <FiAlertCircle aria-hidden />
            <span>{pending.error}</span>
            {pending.retryable && (
              <button type="button" className="inline-flex items-center gap-1 font-semibold hover:underline" onClick={() => actions.retry(conversationId, pending.clientMessageId)}>
                <FiRefreshCw aria-hidden /> Retry
              </button>
            )}
            <button type="button" className="inline-flex items-center gap-1 font-semibold text-muted hover:underline" onClick={() => actions.discard(conversationId, pending.clientMessageId)}>
              <FiX aria-hidden /> Discard
            </button>
          </div>
        ) : (
          <span className="flex items-center gap-1 text-[10px] text-subtle"><Spinner className="h-3 w-3" /> Sending…</span>
        )}
      </div>
    </div>
  );
}
