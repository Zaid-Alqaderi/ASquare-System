"use client";

import { useMemo, useState } from "react";
import { FiAlertCircle, FiCheck, FiSearch } from "react-icons/fi";
import type { ChatMessage } from "@/shared/lib/api";
import { useChat } from "../../hooks/ChatProvider";
import { conversationTitle, previewText } from "../../lib/chat-format";
import { parseSticker } from "../../lib/chat-expressions";
import { ChatAvatar, ChatDialog, inputClass } from "./chat-ui";

/** One line describing the message being forwarded. */
function summary(message: ChatMessage): string {
  const sticker = parseSticker(message.body);
  if (sticker) return `Sticker ${sticker.glyph}`;
  if (message.body?.trim()) return message.body.replace(/\s+/g, " ").trim();
  if (message.attachments.length > 0) {
    return message.attachments.length === 1
      ? message.attachments[0].originalName
      : `${message.attachments.length} attachments`;
  }
  return "Message";
}

/**
 * Sends a message's text to another conversation. Attachments cannot be forwarded: an upload is scoped to the
 * conversation it was staged in and the person who staged it (the server rejects anyone else's, or a different
 * conversation's, attachment id), so there is no "reuse this file" call to make. Forwarding a message that has
 * attachments sends the text only, and says so up front rather than silently dropping the files.
 */
export function ForwardMessageDialog({
  message,
  onClose,
}: {
  message: ChatMessage;
  onClose: () => void;
}) {
  const { state, actions } = useChat();
  const [query, setQuery] = useState("");
  const [sentTo, setSentTo] = useState<Set<string>>(new Set());
  const [error, setError] = useState<string | null>(null);

  const sticker = parseSticker(message.body);
  const text = sticker ? message.body : message.body?.trim() || null;
  const hasAttachments = message.attachments.length > 0;

  const targets = useMemo(() => {
    const needle = query.trim().toLowerCase();
    return Object.values(state.conversations)
      .filter((c) => !c.isArchived && c.id !== message.conversationId)
      .filter((c) => !needle || conversationTitle(c, null).toLowerCase().includes(needle))
      .sort((a, b) => (b.lastMessage?.createdAt ?? "").localeCompare(a.lastMessage?.createdAt ?? ""));
  }, [state.conversations, query, message.conversationId]);

  const forwardTo = (conversationId: string) => {
    if (!text) {
      setError("There is no text to forward on this message.");
      return;
    }
    actions.send(conversationId, text, [], null);
    setSentTo((current) => new Set(current).add(conversationId));
  };

  return (
    <ChatDialog title="Forward message" onClose={onClose} widthClass="max-w-sm">
      <div className="space-y-3 p-4">
        <div className="rounded-lg bg-asquare-muted p-2.5 text-xs text-muted">
          <p className="line-clamp-2">{summary(message)}</p>
        </div>
        {hasAttachments && (
          <p className="flex items-start gap-1.5 rounded-lg border border-asquare-warning/40 bg-asquare-warning/10 p-2 text-[11px] text-asquare-warning">
            <FiAlertCircle aria-hidden className="mt-0.5 shrink-0" />
            {text
              ? "Only the text will be forwarded. Attachments can't be sent to another conversation."
              : "This message has no text, only attachments, which can't be forwarded to another conversation."}
          </p>
        )}
        <label className="relative block">
          <span className="sr-only">Search conversations</span>
          <FiSearch aria-hidden className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle" />
          <input
            autoFocus
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search conversations"
            className={`${inputClass} pl-9`}
          />
        </label>
        {error && <p role="alert" className="text-xs text-asquare-destructive">{error}</p>}
        <ul className="max-h-72 space-y-0.5 overflow-y-auto">
          {targets.length === 0 && <li className="px-1 py-6 text-center text-xs text-muted">No conversations match.</li>}
          {targets.map((conversation) => {
            const title = conversationTitle(conversation, null);
            const isGroup = conversation.type === "Group";
            const other = conversation.participants[0];
            const sent = sentTo.has(conversation.id);
            return (
              <li key={conversation.id}>
                <button
                  type="button"
                  disabled={!text}
                  onClick={() => forwardTo(conversation.id)}
                  className="flex w-full items-center gap-3 rounded-lg px-2 py-2 text-left transition hover:bg-asquare-muted/60 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <ChatAvatar
                    name={title}
                    seed={isGroup ? conversation.id : other?.employeeId}
                    group={isGroup}
                    employeeId={isGroup ? undefined : other?.employeeId}
                    groupPicture={isGroup ? { conversationId: conversation.id, updatedAt: conversation.pictureUpdatedAt } : undefined}
                    size="sm"
                  />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium">{title}</span>
                    <span className="block truncate text-[11px] text-muted">
                      {previewText(conversation.lastMessage, null, isGroup)}
                    </span>
                  </span>
                  {sent && (
                    <span className="flex items-center gap-1 text-[11px] font-semibold text-asquare-success">
                      <FiCheck aria-hidden /> Sent
                    </span>
                  )}
                </button>
              </li>
            );
          })}
        </ul>
      </div>
    </ChatDialog>
  );
}
