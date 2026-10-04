"use client";

import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ClipboardEvent,
  type DragEvent,
  type KeyboardEvent,
} from "react";
import {
  FiAlertCircle,
  FiPaperclip,
  FiSend,
  FiSmile,
  FiX,
} from "react-icons/fi";
import { LuSticker } from "react-icons/lu";
import { formatBytes } from "@/shared/components/data-panels/format";
import type { ChatAttachment } from "@/shared/lib/api";
import {
  CHAT_ATTACHMENT_ACCEPT,
  CHAT_MESSAGE_MAX_LENGTH,
  validateChatAttachment,
} from "@/shared/lib/api/clients/chat.client";
import { useChat } from "../hooks/ChatProvider";
import { stickerBody } from "../lib/chat-expressions";
import { replyRefFrom } from "../lib/chat-format";
import { EmojiPicker, StickerPicker } from "./shared/Expressions";
import { ReplyQuote } from "./shared/ReplyQuote";
import { ChatAvatar, IconButton, Spinner } from "./shared/chat-ui";

interface Staged {
  localId: string;
  name: string;
  size: number;
  status: "uploading" | "ready" | "error";
  attachment?: ChatAttachment;
  error?: string;
}

/** Unsent text survives switching conversations (not reloads). */
const drafts = new Map<string, string>();

const TYPING_REFRESH_MS = 2500;
const TYPING_IDLE_MS = 4000;
const MAX_STAGED = 10;
const MAX_MENTION_SUGGESTIONS = 8;

/**
 * The active "@partial" query ending at the cursor, if any: walks back from the cursor over non-whitespace,
 * non-"@" characters, and only counts as a mention if that run is immediately preceded by "@" which itself
 * starts the text or follows whitespace (so an email address or a mid-word "@" never triggers it).
 */
function detectMentionTrigger(
  value: string,
  cursor: number,
): { start: number; text: string } | null {
  let i = cursor;
  while (i > 0 && value[i - 1] !== "@" && !/\s/.test(value[i - 1])) i--;
  if (i === 0 || value[i - 1] !== "@") return null;
  const start = i - 1;
  if (start > 0 && !/\s/.test(value[start - 1])) return null;
  return { start, text: value.slice(i, cursor) };
}

export function Composer({ conversationId }: { conversationId: string }) {
  const { state, myEmployeeId, actions } = useChat();
  const [text, setText] = useState(() => drafts.get(conversationId) ?? "");
  const [staged, setStaged] = useState<Staged[]>([]);
  const [dragging, setDragging] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const areaRef = useRef<HTMLTextAreaElement>(null);
  // The message being replied to, as the thread shows it now (it may have been deleted since the reply was started).
  const replyDraft = state.replyingTo[conversationId];
  const liveReply = replyDraft
    ? (state.threads[conversationId]?.messages.find(
        (m) => m.id === replyDraft.id,
      ) ?? replyDraft)
    : null;
  const replyTarget = liveReply && !liveReply.deletedAt ? liveReply : null;
  const fileInput = useRef<HTMLInputElement>(null);
  const lastTypingSent = useRef(0);
  const idleTimer = useRef<number | null>(null);
  const typingOn = useRef(false);

  // @mentions: only conversation participants can be mentioned (the server rejects anyone else), so this is built
  // from what is already loaded rather than a staff-directory search.
  const conversation = state.conversations[conversationId];
  const [mentionTrigger, setMentionTrigger] = useState<{ start: number; text: string } | null>(null);
  const [mentionActiveIndex, setMentionActiveIndex] = useState(0);
  // Accumulated across the whole draft (not just the active trigger), so a mention stays "confirmed" after the
  // popup closes; at send time only the ones whose "@name" text is still present in the message are kept.
  const confirmedMentions = useRef<Map<string, string>>(new Map());
  const mentionCandidates = useMemo(() => {
    if (!mentionTrigger) return [];
    const query = mentionTrigger.text.toLowerCase();
    return (conversation?.participants ?? [])
      .filter((person) => person.employeeId !== myEmployeeId)
      .map((person) => ({ employeeId: person.employeeId, name: person.nickname ?? person.displayName }))
      .filter((person) => person.name.toLowerCase().includes(query))
      .slice(0, MAX_MENTION_SUGGESTIONS);
  }, [mentionTrigger, conversation, myEmployeeId]);
  useEffect(() => setMentionActiveIndex(0), [mentionTrigger]);

  const stopTyping = useCallback(() => {
    if (idleTimer.current !== null) window.clearTimeout(idleTimer.current);
    idleTimer.current = null;
    if (typingOn.current) {
      typingOn.current = false;
      actions.setTyping(conversationId, false);
    }
  }, [actions, conversationId]);

  // Leaving the conversation (or the page) ends the typing indicator and keeps the draft.
  const textRef = useRef(text);
  textRef.current = text;
  useEffect(() => {
    areaRef.current?.focus();
    return () => {
      drafts.set(conversationId, textRef.current);
      stopTyping();
    };
  }, [conversationId, stopTyping]);

  // Starting a reply puts the cursor in the composer; a reply whose original was deleted meanwhile is dropped.
  const replyId = replyDraft?.id;
  useEffect(() => {
    if (replyId) areaRef.current?.focus();
  }, [replyId]);
  const originalDeleted = Boolean(liveReply?.deletedAt);
  useEffect(() => {
    if (!originalDeleted) return;
    actions.cancelReply(conversationId);
    setNotice("The message you were replying to was deleted.");
  }, [originalDeleted, actions, conversationId]);

  // Grow with the content, up to a limit.
  useEffect(() => {
    const el = areaRef.current;
    if (!el) return;
    el.style.height = "auto";
    el.style.height = `${Math.min(el.scrollHeight, 180)}px`;
  }, [text]);

  const onChange = (value: string) => {
    setText(value);
    setNotice(null);
    if (!value.trim()) {
      stopTyping();
      return;
    }
    const now = Date.now();
    if (!typingOn.current || now - lastTypingSent.current > TYPING_REFRESH_MS) {
      typingOn.current = true;
      lastTypingSent.current = now;
      actions.setTyping(conversationId, true);
    }
    if (idleTimer.current !== null) window.clearTimeout(idleTimer.current);
    idleTimer.current = window.setTimeout(stopTyping, TYPING_IDLE_MS);
  };

  const addFiles = useCallback(
    (files: File[]) => {
      if (files.length === 0) return;
      setNotice(null);
      const room = MAX_STAGED - staged.length;
      if (room <= 0) {
        setNotice(`You can attach up to ${MAX_STAGED} files per message.`);
        return;
      }
      for (const file of files.slice(0, room)) {
        const localId = crypto.randomUUID();
        const problem = validateChatAttachment(file);
        if (problem) {
          setStaged((current) => [
            ...current,
            {
              localId,
              name: file.name,
              size: file.size,
              status: "error",
              error: problem,
            },
          ]);
          continue;
        }
        setStaged((current) => [
          ...current,
          { localId, name: file.name, size: file.size, status: "uploading" },
        ]);
        // Uploaded right away: the reply only comes back after the malware scan, so "ready" means scanned Clean.
        void actions.uploadAttachment(conversationId, file).then((result) =>
          setStaged((current) =>
            current.map((item) =>
              item.localId !== localId
                ? item
                : result.ok
                  ? {
                      ...item,
                      status: "ready",
                      attachment: result.attachment,
                    }
                  : { ...item, status: "error", error: result.message },
            ),
          ),
        );
      }
      if (files.length > room)
        setNotice(`Only ${MAX_STAGED} files can be attached to one message.`);
      // Back to the message box, so Enter sends as soon as the files are scanned (not the attach button that was clicked).
      requestAnimationFrame(() => areaRef.current?.focus());
    },
    [actions, conversationId, staged.length],
  );

  const ready = staged.filter((s) => s.status === "ready" && s.attachment);
  const uploading = staged.some((s) => s.status === "uploading");
  const trimmed = text.trim();
  const tooLong = text.length > CHAT_MESSAGE_MAX_LENGTH;
  const canSend =
    (trimmed.length > 0 || ready.length > 0) && !uploading && !tooLong;

  const send = () => {
    if (!canSend) return;
    stopTyping();
    // Only a mention whose "@name" text is still present in the final message counts - typing one, then deleting
    // it, must not silently notify someone who is no longer named.
    const mentionedEmployeeIds = [...confirmedMentions.current.entries()]
      .filter(([, name]) => text.includes(`@${name}`))
      .map(([employeeId]) => employeeId);
    actions.send(
      conversationId,
      trimmed.length > 0 ? text : null,
      ready.map((s) => s.attachment!),
      replyTarget,
      mentionedEmployeeIds,
    );
    confirmedMentions.current.clear();
    drafts.delete(conversationId);
    setText("");
    setStaged((current) => current.filter((s) => s.status === "error"));
    setNotice(null);
    setMentionTrigger(null);
    areaRef.current?.focus();
  };

  /** Replaces the active "@partial" with "@Name " and remembers the pick for send(). */
  const pickMention = (candidate: { employeeId: string; name: string }) => {
    if (!mentionTrigger) return;
    const el = areaRef.current;
    const cursor = el?.selectionStart ?? mentionTrigger.start + mentionTrigger.text.length;
    const insertion = `@${candidate.name} `;
    const next = text.slice(0, mentionTrigger.start) + insertion + text.slice(cursor);
    confirmedMentions.current.set(candidate.employeeId, candidate.name);
    onChange(next);
    setMentionTrigger(null);
    const caret = mentionTrigger.start + insertion.length;
    requestAnimationFrame(() => {
      el?.focus();
      el?.setSelectionRange(caret, caret);
    });
  };

  /** Puts an emoji where the cursor is (or at the end). */
  const insertEmoji = (emoji: string) => {
    const el = areaRef.current;
    const start = el?.selectionStart ?? text.length;
    const end = el?.selectionEnd ?? text.length;
    const next = text.slice(0, start) + emoji + text.slice(end);
    onChange(next);
    requestAnimationFrame(() => {
      el?.focus();
      el?.setSelectionRange(start + emoji.length, start + emoji.length);
    });
  };

  const onKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (mentionTrigger && mentionCandidates.length > 0) {
      if (event.key === "ArrowDown") {
        event.preventDefault();
        setMentionActiveIndex((i) => (i + 1) % mentionCandidates.length);
        return;
      }
      if (event.key === "ArrowUp") {
        event.preventDefault();
        setMentionActiveIndex((i) => (i - 1 + mentionCandidates.length) % mentionCandidates.length);
        return;
      }
      if (event.key === "Enter" || event.key === "Tab") {
        event.preventDefault();
        pickMention(mentionCandidates[mentionActiveIndex]);
        return;
      }
      if (event.key === "Escape") {
        event.preventDefault();
        setMentionTrigger(null);
        return;
      }
    }
    if (event.key === "Escape" && replyTarget) {
      event.preventDefault();
      actions.cancelReply(conversationId);
      return;
    }
    if (
      event.key === "Enter" &&
      !event.shiftKey &&
      !event.nativeEvent.isComposing
    ) {
      event.preventDefault();
      send();
    }
  };

  const onPaste = (event: ClipboardEvent<HTMLTextAreaElement>) => {
    const files = Array.from(event.clipboardData.files);
    if (files.length > 0) {
      event.preventDefault();
      addFiles(files);
    }
  };

  const onDrop = (event: DragEvent<HTMLDivElement>) => {
    event.preventDefault();
    setDragging(false);
    addFiles(Array.from(event.dataTransfer.files));
  };

  const offline = state.status === "offline";

  return (
    <div
      onDragOver={(event) => {
        event.preventDefault();
        setDragging(true);
      }}
      onDragLeave={(event) => {
        if (event.currentTarget === event.target) setDragging(false);
      }}
      onDrop={onDrop}
      className={`border-t border-asquare-border p-3 transition ${dragging ? "bg-asquare-muted" : ""}`}
    >
      {replyTarget && (
        <div
          data-testid="chat-replying"
          className="mb-2 flex items-start gap-2"
        >
          <div className="min-w-0 flex-1">
            <p className="mb-1 text-[11px] font-medium text-subtle">
              Replying to
            </p>
            <ReplyQuote
              reply={replyRefFrom(replyTarget)}
              myEmployeeId={myEmployeeId}
              compact
            />
          </div>
          <IconButton
            label="Cancel reply"
            data-testid="reply-cancel"
            onClick={() => actions.cancelReply(conversationId)}
          >
            <FiX aria-hidden />
          </IconButton>
        </div>
      )}
      {staged.length > 0 && (
        <ul
          className="mb-2 flex flex-wrap gap-2"
          aria-label="Attachments to send"
        >
          {staged.map((item) => (
            <li
              key={item.localId}
              data-testid="chat-staged"
              data-status={item.status}
              className={`flex max-w-[16rem] items-center gap-2 rounded-lg border px-2.5 py-1.5 text-xs ${item.status === "error" ? "border-asquare-destructive text-asquare-destructive" : "border-asquare-border text-primary"}`}
            >
              {item.status === "uploading" ? (
                <Spinner className="h-3.5 w-3.5" />
              ) : item.status === "error" ? (
                <FiAlertCircle aria-hidden />
              ) : (
                <FiPaperclip aria-hidden />
              )}
              <span className="min-w-0">
                <span className="block truncate font-medium">{item.name}</span>
                <span className="block truncate text-[10px] text-muted">
                  {item.status === "uploading"
                    ? "Uploading and scanning…"
                    : item.status === "error"
                      ? item.error
                      : `${formatBytes(item.size)} · scanned`}
                </span>
              </span>
              <button
                type="button"
                aria-label={`Remove ${item.name}`}
                onClick={() =>
                  setStaged((current) =>
                    current.filter((s) => s.localId !== item.localId),
                  )
                }
                className="text-muted hover:text-primary"
              >
                <FiX aria-hidden />
              </button>
            </li>
          ))}
        </ul>
      )}
      {notice && (
        <p role="alert" className="mb-2 text-xs text-asquare-destructive">
          {notice}
        </p>
      )}

      <div className="flex items-end gap-2">
        <input
          ref={fileInput}
          type="file"
          multiple
          hidden
          accept={CHAT_ATTACHMENT_ACCEPT}
          data-testid="chat-file-input"
          onChange={(event) => {
            addFiles(Array.from(event.target.files ?? []));
            event.target.value = "";
          }}
        />
        <button
          type="button"
          aria-label="Attach files"
          title="Attach files (or drop / paste)"
          onClick={() => fileInput.current?.click()}
          className="grid h-10 w-10 shrink-0 place-items-center rounded-lg text-muted transition hover:bg-asquare-muted hover:text-primary"
        >
          <FiPaperclip aria-hidden />
        </button>
        <EmojiPicker onPick={insertEmoji}>
          {(toggle, open) => (
            <button
              type="button"
              aria-label="Insert emoji"
              title="Emoji"
              aria-expanded={open}
              onClick={toggle}
              data-testid="emoji-button"
              className="grid h-10 w-10 shrink-0 place-items-center rounded-lg text-muted transition hover:bg-asquare-muted hover:text-primary"
            >
              <FiSmile aria-hidden />
            </button>
          )}
        </EmojiPicker>
        <StickerPicker
          onPick={(id) =>
            actions.send(conversationId, stickerBody(id), [], replyTarget)
          }
        >
          {(toggle, open) => (
            <button
              type="button"
              aria-label="Send a sticker"
              title="Stickers"
              aria-expanded={open}
              onClick={toggle}
              data-testid="sticker-button"
              className="grid h-10 w-10 shrink-0 place-items-center rounded-lg text-muted transition hover:bg-asquare-muted hover:text-primary"
            >
              <LuSticker aria-hidden />
            </button>
          )}
        </StickerPicker>
        <div className="relative min-w-0 flex-1">
          {mentionTrigger && mentionCandidates.length > 0 && (
            <div
              role="listbox"
              aria-label="Mention someone"
              data-testid="mention-picker"
              className="absolute bottom-full left-0 z-30 mb-2 w-64 max-w-[85vw] overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel py-1 shadow-card"
            >
              {mentionCandidates.map((candidate, index) => (
                <button
                  key={candidate.employeeId}
                  type="button"
                  role="option"
                  aria-selected={index === mentionActiveIndex}
                  onMouseDown={(event) => {
                    // mousedown (not click) so the textarea never loses focus before the pick lands.
                    event.preventDefault();
                    pickMention(candidate);
                  }}
                  onMouseEnter={() => setMentionActiveIndex(index)}
                  className={`flex w-full items-center gap-2 px-3 py-1.5 text-left text-sm transition ${index === mentionActiveIndex ? "bg-asquare-muted" : ""}`}
                >
                  <ChatAvatar name={candidate.name} seed={candidate.employeeId} employeeId={candidate.employeeId} size="xs" />
                  <span className="truncate">{candidate.name}</span>
                </button>
              ))}
            </div>
          )}
          <textarea
            ref={areaRef}
            value={text}
            rows={1}
            aria-label="Message"
            data-testid="chat-composer"
            placeholder={
              offline
                ? "You are offline: messages will fail until you are back"
                : ""
            }
            onChange={(event) => {
              onChange(event.target.value);
              setMentionTrigger(
                detectMentionTrigger(event.target.value, event.target.selectionStart ?? event.target.value.length),
              );
            }}
            onClick={(event) =>
              setMentionTrigger(
                detectMentionTrigger(event.currentTarget.value, event.currentTarget.selectionStart ?? 0),
              )
            }
            onKeyDown={onKeyDown}
            onPaste={onPaste}
            onBlur={stopTyping}
            className="block max-h-44 w-full resize-none [scrollbar-width:none] [&::-webkit-scrollbar]:hidden rounded-xl border border-asquare-input bg-asquare-bg px-3 py-2.5 text-sm text-primary outline-none placeholder:text-subtle focus:border-asquare-primary focus:ring-1 focus:ring-asquare-primary"
          />
          {(tooLong || text.length > CHAT_MESSAGE_MAX_LENGTH - 400) && (
            <p
              className={`mt-1 text-right text-[10px] ${tooLong ? "text-asquare-destructive" : "text-subtle"}`}
            >
              {text.length.toLocaleString()} /{" "}
              {CHAT_MESSAGE_MAX_LENGTH.toLocaleString()}
            </p>
          )}
        </div>
        <button
          type="button"
          aria-label="Send message"
          data-testid="chat-send"
          onClick={send}
          disabled={!canSend}
          className="grid h-10 w-10 shrink-0 place-items-center rounded-lg bg-asquare-primary text-on-primary transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-40"
        >
          <FiSend aria-hidden />
        </button>
      </div>
    </div>
  );
}
