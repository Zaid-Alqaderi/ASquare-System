"use client";

import { useCallback, useEffect, useRef, useState, type ClipboardEvent, type DragEvent, type KeyboardEvent } from "react";
import { FiAlertCircle, FiPaperclip, FiSend, FiX } from "react-icons/fi";
import { formatBytes } from "@/shared/components/data-panels/format";
import type { ChatAttachment } from "@/shared/lib/api";
import {
  CHAT_ATTACHMENT_ACCEPT,
  CHAT_MESSAGE_MAX_LENGTH,
  validateChatAttachment,
} from "@/shared/lib/api/clients/chat.client";
import { useChat } from "../hooks/ChatProvider";
import { Spinner } from "./shared/chat-ui";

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

export function Composer({ conversationId }: { conversationId: string }) {
  const { state, actions } = useChat();
  const [text, setText] = useState(() => drafts.get(conversationId) ?? "");
  const [staged, setStaged] = useState<Staged[]>([]);
  const [dragging, setDragging] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const areaRef = useRef<HTMLTextAreaElement>(null);
  const fileInput = useRef<HTMLInputElement>(null);
  const lastTypingSent = useRef(0);
  const idleTimer = useRef<number | null>(null);
  const typingOn = useRef(false);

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
          setStaged((current) => [...current, { localId, name: file.name, size: file.size, status: "error", error: problem }]);
          continue;
        }
        setStaged((current) => [...current, { localId, name: file.name, size: file.size, status: "uploading" }]);
        // Uploaded right away: the reply only comes back after the malware scan, so "ready" means scanned Clean.
        void actions.uploadAttachment(conversationId, file).then((result) =>
          setStaged((current) =>
            current.map((item) =>
              item.localId !== localId
                ? item
                : result.ok
                  ? { ...item, status: "ready", attachment: result.attachment }
                  : { ...item, status: "error", error: result.message },
            ),
          ),
        );
      }
      if (files.length > room) setNotice(`Only ${MAX_STAGED} files can be attached to one message.`);
    },
    [actions, conversationId, staged.length],
  );

  const ready = staged.filter((s) => s.status === "ready" && s.attachment);
  const uploading = staged.some((s) => s.status === "uploading");
  const trimmed = text.trim();
  const tooLong = text.length > CHAT_MESSAGE_MAX_LENGTH;
  const canSend = (trimmed.length > 0 || ready.length > 0) && !uploading && !tooLong;

  const send = () => {
    if (!canSend) return;
    stopTyping();
    actions.send(conversationId, trimmed.length > 0 ? text : null, ready.map((s) => s.attachment!));
    drafts.delete(conversationId);
    setText("");
    setStaged((current) => current.filter((s) => s.status === "error"));
    setNotice(null);
    areaRef.current?.focus();
  };

  const onKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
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
      onDragOver={(event) => { event.preventDefault(); setDragging(true); }}
      onDragLeave={(event) => { if (event.currentTarget === event.target) setDragging(false); }}
      onDrop={onDrop}
      className={`border-t border-asquare-border p-3 transition ${dragging ? "bg-asquare-muted" : ""}`}
    >
      {staged.length > 0 && (
        <ul className="mb-2 flex flex-wrap gap-2" aria-label="Attachments to send">
          {staged.map((item) => (
            <li
              key={item.localId}
              data-testid="chat-staged"
              data-status={item.status}
              className={`flex max-w-[16rem] items-center gap-2 rounded-lg border px-2.5 py-1.5 text-xs ${item.status === "error" ? "border-asquare-destructive text-asquare-destructive" : "border-asquare-border text-primary"}`}
            >
              {item.status === "uploading" ? <Spinner className="h-3.5 w-3.5" /> : item.status === "error" ? <FiAlertCircle aria-hidden /> : <FiPaperclip aria-hidden />}
              <span className="min-w-0">
                <span className="block truncate font-medium">{item.name}</span>
                <span className="block truncate text-[10px] text-muted">
                  {item.status === "uploading" ? "Uploading and scanning…" : item.status === "error" ? item.error : `${formatBytes(item.size)} · scanned`}
                </span>
              </span>
              <button
                type="button"
                aria-label={`Remove ${item.name}`}
                onClick={() => setStaged((current) => current.filter((s) => s.localId !== item.localId))}
                className="text-muted hover:text-primary"
              >
                <FiX aria-hidden />
              </button>
            </li>
          ))}
        </ul>
      )}
      {notice && <p role="alert" className="mb-2 text-xs text-asquare-destructive">{notice}</p>}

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
        <div className="min-w-0 flex-1">
          <textarea
            ref={areaRef}
            value={text}
            rows={1}
            aria-label="Message"
            data-testid="chat-composer"
            placeholder={offline ? "You are offline: messages will fail until you are back" : "Write a message… (Enter to send, Shift+Enter for a new line)"}
            onChange={(event) => onChange(event.target.value)}
            onKeyDown={onKeyDown}
            onPaste={onPaste}
            onBlur={stopTyping}
            className="block max-h-44 w-full resize-none rounded-xl border border-asquare-input bg-asquare-bg px-3 py-2.5 text-sm text-primary outline-none placeholder:text-subtle focus:border-asquare-primary focus:ring-1 focus:ring-asquare-primary"
          />
          {(tooLong || text.length > CHAT_MESSAGE_MAX_LENGTH - 400) && (
            <p className={`mt-1 text-right text-[10px] ${tooLong ? "text-asquare-destructive" : "text-subtle"}`}>
              {text.length.toLocaleString()} / {CHAT_MESSAGE_MAX_LENGTH.toLocaleString()}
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
