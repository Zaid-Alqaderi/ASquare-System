"use client";

import type { ChatReplyTo } from "@/shared/lib/api";
import { replyPreviewText } from "../../lib/chat-format";

/**
 * The quote shown above a reply (and in the composer while replying). A deleted or unavailable original is shown as such
 * and is not clickable; otherwise clicking scrolls to the original when it is on screen.
 */
export function ReplyQuote({
  reply,
  myEmployeeId,
  mine = false,
  onJump,
  compact = false,
  nameOf,
}: {
  reply: ChatReplyTo;
  myEmployeeId: string | null;
  /** The reply itself is my message (draws the quote for my side of the thread). */
  mine?: boolean;
  onJump?: (messageId: string) => void;
  compact?: boolean;
  /** Shows the name the reader knows the sender by (a nickname) instead of the name the server stored. */
  nameOf?: (employeeId: string, fallback: string) => string;
}) {
  const unavailable = reply.isDeleted || reply.isRedacted;
  const who = unavailable
    ? null
    : reply.senderEmployeeId && reply.senderEmployeeId === myEmployeeId
      ? "You"
      : nameOf && reply.senderEmployeeId
        ? nameOf(reply.senderEmployeeId, reply.senderDisplayName ?? "")
        : reply.senderDisplayName;
  const text = replyPreviewText(reply);
  const body = (
    <>
      {who && (
        <span className="block truncate text-[11px] font-semibold text-asquare-primary">
          {who}
        </span>
      )}
      <span
        className={`block text-xs ${compact ? "truncate" : "line-clamp-2 break-words"} ${unavailable ? "italic text-subtle" : "text-muted"}`}
      >
        {text}
      </span>
    </>
  );
  const shape = `min-w-0 max-w-full border-l-2 border-asquare-primary/70 bg-asquare-muted/60 px-2.5 py-1 text-left ${compact ? "rounded-r-md" : "rounded-lg"}`;

  if (unavailable || !onJump) {
    return (
      <div
        data-testid="chat-reply-quote"
        data-unavailable={unavailable || undefined}
        className={shape}
      >
        {body}
      </div>
    );
  }
  return (
    <button
      type="button"
      data-testid="chat-reply-quote"
      aria-label={`Go to the message from ${who ?? "an earlier message"}`}
      onClick={() => onJump(reply.messageId)}
      className={`${shape} transition hover:bg-asquare-muted ${mine ? "self-end" : "self-start"}`}
    >
      {body}
    </button>
  );
}
