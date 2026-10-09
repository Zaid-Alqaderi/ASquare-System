"use client";

import { useEffect, useRef, useState } from "react";
import { BsPinAngle, BsPinAngleFill } from "react-icons/bs";
import {
  FiAlertCircle,
  FiCopy,
  FiEdit2,
  FiRefreshCw,
  FiShare,
  FiTrash2,
  FiX,
} from "react-icons/fi";
import type { ChatMessage } from "@/shared/lib/api";
import {
  CHAT_EDIT_WINDOW_MS,
  CHAT_MESSAGE_MAX_LENGTH,
} from "@/shared/lib/api/clients/chat.client";
import { useChat } from "../hooks/ChatProvider";
import type { PendingMessage } from "../lib/chat-state";
import { formatClock, participantName } from "../lib/chat-format";
import { RelativeTime } from "@/shared/components/ui/RelativeTime";
import { parseSticker } from "../lib/chat-expressions";
import { AttachmentView } from "./shared/AttachmentView";
import { ReplyQuote } from "./shared/ReplyQuote";
import { ReactionChips } from "./shared/Expressions";
import { MessageActions } from "./MessageActions";
import { DeactivatedMark } from "./shared/DeactivatedMark";
import type { ActionMenuItem } from "./shared/ActionMenu";
import {
  DeleteMessageDialog,
  type DeleteScope,
} from "./shared/DeleteMessageDialog";
import { ForwardMessageDialog } from "./shared/ForwardMessageDialog";
import { copyText } from "../lib/clipboard";
import { ProfileAvatarLink } from "@/shared/components/ui";
import {
  ChatAvatar,
  IconButton,
  Spinner,
  primaryButtonClass,
  secondaryButtonClass,
} from "./shared/chat-ui";

const FLASH_MS = 1400;
const JUMP_SETTLE_ATTEMPTS = 20;

function flashMessage(target: HTMLElement) {
  target.scrollIntoView({ behavior: "smooth", block: "center" });
  target.dataset.flash = "true";
  window.setTimeout(() => delete target.dataset.flash, FLASH_MS);
}

function queryMessage(messageId: string) {
  return document.querySelector<HTMLElement>(
    `[data-testid="chat-thread"] [data-message-id="${messageId}"]`,
  );
}

/**
 * The thread is virtualized, so a loaded message's row is only in the DOM near the current scroll position. The
 * open MessageThread registers a fallback here that asks its virtualizer to scroll the row into range; once it
 * mounts (which can take a frame or two, as its real height gets measured), we flash it the same way.
 */
const jumpFallbacks = new Map<string, (messageId: string) => boolean>();

export function registerMessageJumpFallback(
  conversationId: string,
  fallback: (messageId: string) => boolean,
) {
  jumpFallbacks.set(conversationId, fallback);
}

export function unregisterMessageJumpFallback(conversationId: string) {
  jumpFallbacks.delete(conversationId);
}

/** Scrolls to a message that is already loaded in the thread and highlights it briefly. Older ones are not fetched. */
export function jumpToMessage(messageId: string) {
  const target = queryMessage(messageId);
  if (target) {
    flashMessage(target);
    return;
  }
  for (const scrollIntoRange of jumpFallbacks.values()) {
    if (!scrollIntoRange(messageId)) continue;
    let attempt = 0;
    const settle = () => {
      const mounted = queryMessage(messageId);
      if (mounted) {
        flashMessage(mounted);
      } else if (attempt++ < JUMP_SETTLE_ATTEMPTS) {
        window.requestAnimationFrame(settle);
      }
    };
    window.requestAnimationFrame(settle);
    return;
  }
}

const escapeRegExp = (value: string) => value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

/** Keeps URLs clickable and @mentions highlighted, without ever injecting HTML (text nodes and elements only). */
function linkify(text: string, mine: boolean, mentionNames: readonly string[]) {
  const mentionPattern =
    mentionNames.length > 0
      ? new RegExp(`(@(?:${mentionNames.map(escapeRegExp).join("|")})\\b)`)
      : null;
  const urlPattern = /(https?:\/\/[^\s<]+)/g;
  const parts = mentionPattern
    ? text.split(new RegExp(`${mentionPattern.source}|${urlPattern.source}`, "g"))
    : text.split(urlPattern);
  return parts.map((part, index) => {
    if (!part) return null;
    if (/^https?:\/\//.test(part)) {
      return (
        <a
          key={index}
          href={part}
          target="_blank"
          rel="noopener noreferrer"
          className={`break-all underline ${mine ? "text-on-primary" : "text-asquare-accent"}`}
        >
          {part}
        </a>
      );
    }
    if (mentionPattern && new RegExp(`^${mentionPattern.source}$`).test(part)) {
      return (
        <span
          key={index}
          className={`rounded px-0.5 font-semibold ${mine ? "bg-white/20 text-on-primary" : "bg-asquare-primary/15 text-asquare-primary"}`}
        >
          {part}
        </span>
      );
    }
    return <span key={index}>{part}</span>;
  });
}

export function MessageItem({
  message,
  mine,
  showHeader,
  receipt,
}: {
  message: ChatMessage;
  mine: boolean;
  /** First message of a run by the same sender: shows the avatar and name. */
  showHeader: boolean;
  /** "Sent" / "Delivered" / "Seen…" line, shown under my latest message only. */
  receipt: string | null;
}) {
  const { state, actions, myEmployeeId } = useChat();
  const senderName = participantName(
    state.conversations[message.conversationId],
    message.senderEmployeeId,
    message.senderDisplayName,
  );
  const senderDeactivated = Boolean(
    state.conversations[message.conversationId]?.participants.find(
      (p) => p.employeeId === message.senderEmployeeId,
    )?.isDeactivated,
  );
  // The names to highlight in the body, and whether one of them is me (a message that names me stands out more).
  const mentionNames = message.mentionedEmployeeIds.map((id) =>
    participantName(state.conversations[message.conversationId], id, ""),
  ).filter(Boolean);
  const iAmMentioned = Boolean(myEmployeeId && message.mentionedEmployeeIds.includes(myEmployeeId));
  const [editing, setEditing] = useState(false);
  // Touch screens have no hover: tapping a message shows its actions, tapping elsewhere hides them.
  const rowRef = useRef<HTMLDivElement>(null);
  const [touchActions, setTouchActions] = useState(false);
  const onBubbleTap = (event: React.MouseEvent) => {
    if (!window.matchMedia("(hover: none)").matches) return;
    if ((event.target as HTMLElement).closest("a, button, [role=menu]")) return;
    setTouchActions((open) => !open);
  };
  useEffect(() => {
    if (!touchActions) return;
    const close = (event: PointerEvent) => {
      if (!rowRef.current?.contains(event.target as Node))
        setTouchActions(false);
    };
    document.addEventListener("pointerdown", close);
    return () => document.removeEventListener("pointerdown", close);
  }, [touchActions]);
  const [draft, setDraft] = useState(message.body ?? "");
  const [deleting, setDeleting] = useState(false);
  const [forwarding, setForwarding] = useState(false);
  const [copied, setCopied] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const editRef = useRef<HTMLTextAreaElement>(null);

  // The 15-minute edit/delete window closes on its own; re-render when it does so the buttons disappear.
  const [, tick] = useState(0);
  const age = Date.now() - new Date(message.createdAt).getTime();
  const windowOpen = mine && !message.deletedAt && age < CHAT_EDIT_WINDOW_MS;
  useEffect(() => {
    if (!windowOpen) return;
    const timer = window.setTimeout(
      () => tick((n) => n + 1),
      CHAT_EDIT_WINDOW_MS - age + 250,
    );
    return () => window.clearTimeout(timer);
  }, [windowOpen, age]);

  useEffect(() => {
    if (!editing) return;
    const el = editRef.current;
    if (!el) return;
    el.focus();
    // Read the length from the DOM, not the `draft` state: the cursor only needs to move to the end once, when
    // editing starts, and depending on `draft` here would also refocus on every keystroke.
    el.setSelectionRange(el.value.length, el.value.length);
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

  const remove = async (scope: DeleteScope) => {
    setError(null);
    const result =
      scope === "everyone"
        ? await actions.remove(message.conversationId, message)
        : await actions.hideForMe(message.conversationId, message);
    if (result.ok) setDeleting(false);
    else setError(result.message);
  };

  const togglePin = async () => {
    setError(null);
    const result = await actions.setPinned(
      message.conversationId,
      message,
      !message.pinnedAt,
    );
    if (!result.ok) setError(result.message);
  };

  const copy = async (text: string) => {
    if (await copyText(text)) {
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1500);
    } else {
      setError("The text could not be copied.");
    }
  };

  const sticker = parseSticker(message.body);
  // Text can be copied; a sticker or an attachment-only message has none. Edit is for my own plain text only.
  const copyable = message.body && !sticker ? message.body : null;
  // `message.body !== null` already excludes attachment-only messages (no caption to edit); attachments themselves
  // are never editable, but a caption alongside them is ordinary text and goes through the same edit as any message.
  const canEdit = windowOpen && message.body !== null && !sticker;
  const menu: ActionMenuItem[] = [
    ...(copyable
      ? [
          {
            key: "copy",
            label: "Copy text",
            icon: <FiCopy />,
            onSelect: () => void copy(copyable),
          },
        ]
      : []),
    {
      key: "pin",
      label: message.pinnedAt ? "Unpin message" : "Pin message",
      icon: message.pinnedAt ? <BsPinAngleFill /> : <BsPinAngle />,
      onSelect: () => void togglePin(),
    },
    ...(canEdit
      ? [
          {
            key: "edit",
            label: "Edit message",
            icon: <FiEdit2 />,
            onSelect: () => {
              setDraft(message.body ?? "");
              setEditing(true);
            },
          },
        ]
      : []),
    {
      key: "forward",
      label: "Forward…",
      icon: <FiShare />,
      onSelect: () => setForwarding(true),
    },
    {
      key: "delete",
      label: "Delete…",
      icon: <FiTrash2 />,
      danger: true,
      onSelect: () => setDeleting(true),
    },
  ];
  const bubble = mine
    ? "bg-asquare-primary text-on-primary rounded-2xl rounded-br-md"
    : "bg-asquare-muted text-primary rounded-2xl rounded-bl-md";

  return (
    <div
      data-testid="chat-message"
      data-message-id={message.id}
      data-sequence={message.sequence}
      ref={rowRef}
      data-mentions-me={iAmMentioned || undefined}
      className={`group flex gap-2 rounded-lg px-1 transition-colors duration-500 data-[flash=true]:bg-asquare-primary/10 ${mine ? "flex-row-reverse" : ""} ${showHeader ? "mt-3" : "mt-0.5"} ${iAmMentioned && !mine ? "bg-asquare-primary/5" : ""}`}
    >
      <div className="w-8 shrink-0">
        {showHeader && !mine && (
          <ProfileAvatarLink employeeId={message.senderEmployeeId}>
            <ChatAvatar
              name={senderName}
              seed={message.senderEmployeeId}
              employeeId={message.senderEmployeeId}
              size="sm"
            />
          </ProfileAvatarLink>
        )}
      </div>
      <div
        className={`flex min-w-0 max-w-[78%] flex-col ${mine ? "items-end" : "items-start"}`}
      >
        {showHeader && (
          <span className="mb-1 flex items-baseline gap-2 px-1 text-[11px] text-muted">
            {!mine && (
              <span
                className="font-semibold text-primary"
                title={
                  senderName === message.senderDisplayName
                    ? undefined
                    : message.senderDisplayName
                }
              >
                {senderName}
                {senderDeactivated && <DeactivatedMark className="ml-1" />}
              </span>
            )}
            <RelativeTime iso={message.createdAt} />
          </span>
        )}

        {message.deletedAt ? (
          <div className="group/tombstone relative w-fit max-w-full">
            <p
              className="rounded-2xl border border-dashed border-asquare-border px-3 py-2 text-xs italic text-subtle"
              data-testid="chat-deleted"
            >
              This message was deleted
            </p>
            {/* A deleted message can no longer be reacted to or edited, but it can still be cleared from my own view. */}
            <div
              className={`absolute top-1/2 z-10 -translate-y-1/2 opacity-0 transition-opacity duration-150 focus-within:opacity-100 group-hover/tombstone:opacity-100 [@media(hover:none)]:opacity-100 ${mine ? "right-full mr-1" : "left-full ml-1"}`}
            >
              <IconButton
                label="Remove from your view"
                title="Delete for me"
                data-testid="hide-tombstone"
                onClick={() =>
                  void actions.hideForMe(message.conversationId, message)
                }
              >
                <FiX aria-hidden />
              </IconButton>
            </div>
          </div>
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
                if (
                  event.key === "Enter" &&
                  !event.shiftKey &&
                  !event.nativeEvent.isComposing
                ) {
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
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => {
                  setEditing(false);
                  setDraft(message.body ?? "");
                  setError(null);
                }}
              >
                Cancel
              </button>
              <button
                type="button"
                className={primaryButtonClass}
                disabled={busy || !draft.trim()}
                onClick={() => void save()}
              >
                {busy ? <Spinner /> : "Save"}
              </button>
            </div>
          </div>
        ) : (
          <div
            className="relative flex w-fit max-w-full min-w-0 flex-col gap-1.5"
            onClick={onBubbleTap}
          >
            {message.pinnedAt && (
              <span
                data-testid="pinned-indicator"
                className={`flex items-center gap-1 px-1 text-[10px] font-medium text-asquare-accent ${mine ? "justify-end" : ""}`}
              >
                <BsPinAngleFill aria-hidden /> Pinned
              </span>
            )}
            {message.replyTo && (
              <ReplyQuote
                reply={message.replyTo}
                myEmployeeId={myEmployeeId}
                mine={mine}
                onJump={jumpToMessage}
                nameOf={(id, fallback) =>
                  participantName(
                    state.conversations[message.conversationId],
                    id,
                    fallback,
                  )
                }
              />
            )}
            {sticker && (
              <span
                role="img"
                aria-label={`Sticker: ${sticker.label}`}
                data-testid="chat-sticker"
                className="select-none px-1 text-7xl leading-none"
              >
                {sticker.glyph}
              </span>
            )}
            {message.body && !sticker && (
              <p
                className={`whitespace-pre-wrap break-words px-3 py-2 text-sm leading-relaxed ${bubble}`}
              >
                {linkify(message.body, mine, mentionNames)}
                {message.editedAt && (
                  <span
                    className={`ml-1.5 text-[10px] ${mine ? "text-on-primary/70" : "text-subtle"}`}
                    title={`Edited ${formatClock(message.editedAt)}`}
                  >
                    (edited)
                  </span>
                )}
              </p>
            )}
            {message.attachments.map((attachment) => (
              <AttachmentView
                key={attachment.attachmentId}
                conversationId={message.conversationId}
                attachment={attachment}
                mine={mine}
              />
            ))}
            <MessageActions
              message={message}
              mine={mine}
              menu={menu}
              touchOpen={touchActions}
            />
          </div>
        )}

        {!message.deletedAt && <ReactionChips message={message} mine={mine} />}
        {copied && (
          <p role="status" className="mt-1 px-1 text-[11px] text-muted">
            Copied
          </p>
        )}
        {deleting && (
          <DeleteMessageDialog
            mine={mine}
            canDeleteForEveryone={windowOpen}
            onDelete={remove}
            onClose={() => setDeleting(false)}
          />
        )}
        {forwarding && (
          <ForwardMessageDialog message={message} onClose={() => setForwarding(false)} />
        )}
        {error && (
          <p
            role="alert"
            className="mt-1 flex items-center gap-1 text-[11px] text-asquare-destructive"
          >
            <FiAlertCircle aria-hidden />
            {error}
          </p>
        )}
        {receipt && (
          <p
            data-testid="chat-receipt"
            className="mt-1 px-1 text-[10px] text-subtle"
          >
            {receipt}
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
  const { actions, myEmployeeId } = useChat();
  const failed = pending.status === "failed";
  return (
    <div
      data-testid="chat-pending"
      data-status={pending.status}
      className="mt-1 flex flex-row-reverse gap-2"
    >
      <div className="w-8 shrink-0" />
      <div className="flex max-w-[78%] flex-col items-end gap-1.5">
        {pending.replyTo && (
          <ReplyQuote
            reply={pending.replyTo}
            myEmployeeId={myEmployeeId}
            mine
          />
        )}
        {pending.body && (
          <p
            className={`whitespace-pre-wrap break-words rounded-2xl rounded-br-md px-3 py-2 text-sm leading-relaxed ${failed ? "border border-asquare-destructive bg-asquare-destructive/10 text-primary" : "bg-asquare-primary/70 text-on-primary"}`}
          >
            {pending.body}
          </p>
        )}
        {pending.attachments.map((attachment) => (
          <span
            key={attachment.attachmentId}
            className="rounded-lg border border-asquare-border px-2 py-1 text-xs text-muted"
          >
            {attachment.originalName}
          </span>
        ))}
        {failed ? (
          <div
            className="flex flex-wrap items-center justify-end gap-2 text-[11px] text-asquare-destructive"
            role="alert"
          >
            <FiAlertCircle aria-hidden />
            <span>{pending.error}</span>
            {pending.retryable && (
              <button
                type="button"
                className="inline-flex items-center gap-1 font-semibold hover:underline"
                onClick={() =>
                  actions.retry(conversationId, pending.clientMessageId)
                }
              >
                <FiRefreshCw aria-hidden /> Retry
              </button>
            )}
            <button
              type="button"
              className="inline-flex items-center gap-1 font-semibold text-muted hover:underline"
              onClick={() =>
                actions.discard(conversationId, pending.clientMessageId)
              }
            >
              <FiX aria-hidden /> Discard
            </button>
          </div>
        ) : (
          <span className="flex items-center gap-1 text-[10px] text-subtle">
            <Spinner className="h-3 w-3" /> Sending…
          </span>
        )}
      </div>
    </div>
  );
}
