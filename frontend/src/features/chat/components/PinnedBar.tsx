"use client";

import { useState } from "react";
import { BsPinAngleFill } from "react-icons/bs";
import { FiChevronDown, FiChevronUp } from "react-icons/fi";
import { Spinner } from "./shared/chat-ui";
import type { ChatMessage } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { parseSticker } from "../lib/chat-expressions";
import { participantName } from "../lib/chat-format";
import { RelativeTime } from "@/shared/components/ui/RelativeTime";
import { jumpToMessage } from "./MessageItem";

/** One line describing a pinned message. */
function summary(message: ChatMessage): string {
  const sticker = parseSticker(message.body);
  if (sticker) return `Sticker ${sticker.glyph}`;
  if (message.body?.trim()) return message.body.replace(/\s+/g, " ").trim();
  if (message.attachments.length > 0)
    return message.attachments.length === 1
      ? message.attachments[0].originalName
      : `${message.attachments.length} attachments`;
  return "Message";
}

/**
 * The conversation's pinned messages: a slim bar with the newest pin, expandable into the full list. Clicking a pin
 * scrolls to it when it is loaded in the thread (older ones can still be read here, and unpinned from their menu).
 */
export function PinnedBar({ conversationId }: { conversationId: string }) {
  const { state, actions, myEmployeeId } = useChat();
  const [open, setOpen] = useState(false);
  const [jumping, setJumping] = useState<string | null>(null);
  const pinned = state.pinned[conversationId] ?? [];
  if (pinned.length === 0) return null;
  const who = (message: ChatMessage) =>
    message.senderEmployeeId === myEmployeeId
      ? "You"
      : participantName(
          state.conversations[conversationId],
          message.senderEmployeeId,
          message.senderDisplayName,
        );

  // A pin older than the currently loaded history is not in the DOM yet: page back until it is, then scroll to it.
  const goTo = async (message: ChatMessage) => {
    if (document.querySelector(`[data-message-id="${message.id}"]`)) {
      jumpToMessage(message.id);
      return;
    }
    setJumping(message.id);
    const loaded = await actions.ensureMessageLoaded(
      conversationId,
      message.id,
      message.sequence,
    );
    setJumping(null);
    if (loaded) jumpToMessage(message.id);
  };

  return (
    <section
      aria-label="Pinned messages"
      data-testid="pinned-bar"
      className="border-b border-asquare-border bg-asquare-panel"
    >
      <button
        type="button"
        aria-expanded={open}
        title={open ? "Hide pinned messages" : "Show pinned messages"}
        onClick={() => setOpen((v) => !v)}
        className="flex w-full items-center gap-2 px-4 py-2 text-left text-xs transition hover:bg-asquare-muted/60 focus-visible:outline focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-asquare-primary"
      >
        <BsPinAngleFill aria-hidden className="shrink-0 text-asquare-accent" />
        <span className="shrink-0 font-semibold text-primary">
          {pinned.length === 1
            ? "Pinned message"
            : `${pinned.length} pinned messages`}
        </span>
        {!open && (
          <span className="min-w-0 flex-1 truncate text-muted">
            {who(pinned[0])}: {summary(pinned[0])}
          </span>
        )}
        {open ? (
          <FiChevronUp aria-hidden className="ml-auto shrink-0" />
        ) : (
          <FiChevronDown aria-hidden className="shrink-0" />
        )}
      </button>
      {open && (
        <ul className="max-h-56 divide-y divide-asquare-border overflow-y-auto border-t border-asquare-border">
          {pinned.map((message) => (
            <li key={message.id}>
              <button
                type="button"
                title="Go to message"
                disabled={jumping === message.id}
                onClick={() => void goTo(message)}
                className="flex w-full items-center gap-2 px-4 py-2 text-left text-xs transition hover:bg-asquare-muted/60 disabled:cursor-wait"
              >
                <span className="min-w-0 flex-1">
                  <span className="flex items-baseline gap-2 text-[11px] text-muted">
                    <span className="font-semibold text-primary">
                      {who(message)}
                    </span>
                    <RelativeTime iso={message.createdAt} />
                  </span>
                  <span className="line-clamp-2 text-primary">
                    {summary(message)}
                  </span>
                </span>
                {jumping === message.id && (
                  <Spinner className="h-3.5 w-3.5 shrink-0" />
                )}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
