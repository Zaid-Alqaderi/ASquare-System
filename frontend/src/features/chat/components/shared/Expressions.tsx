"use client";

import {
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { createPortal } from "react-dom";
import { FiPlus, FiSmile } from "react-icons/fi";
import type { ChatMessage } from "@/shared/lib/api";
import { useChat } from "../../hooks/ChatProvider";
import {
  EMOJI_GROUPS,
  QUICK_REACTIONS,
  STICKERS,
  reactionEmoji,
  reactionLabel,
} from "../../lib/chat-expressions";
import { participantName } from "../../lib/chat-format";
import { IconButton } from "./chat-ui";

/** Closes when you click elsewhere or press Escape. */
export function usePopover() {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return;
    const onDown = (event: MouseEvent) => {
      if (ref.current && !ref.current.contains(event.target as Node))
        setOpen(false);
    };
    const onKey = (event: KeyboardEvent) =>
      event.key === "Escape" && setOpen(false);
    document.addEventListener("mousedown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("mousedown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);
  return { open, setOpen, ref };
}

const MENU_MARGIN = 8;

/**
 * Every emoji in one scrollable grid with a tab per category (the tabs jump to a category). Used both to react to a
 * message and to put an emoji into the message being written.
 */
export function EmojiGrid({
  onPick,
  heightClass = "h-64",
  actionLabel,
}: {
  onPick: (emoji: string) => void;
  heightClass?: string;
  /** Screen-reader text for each emoji button, e.g. "React with". */
  actionLabel?: string;
}) {
  const scroller = useRef<HTMLDivElement>(null);
  const jump = (name: string) => {
    const box = scroller.current;
    const target = box?.querySelector<HTMLElement>(`[data-group="${name}"]`);
    if (box && target)
      box.scrollTo({
        top: target.offsetTop - box.offsetTop,
        behavior: "smooth",
      });
  };
  return (
    <div>
      <nav
        aria-label="Emoji categories"
        className="mb-2 flex gap-0.5 border-b border-asquare-border pb-1"
      >
        {EMOJI_GROUPS.map((group) => (
          <button
            key={group.name}
            type="button"
            title={group.name}
            aria-label={group.name}
            onClick={() => jump(group.name)}
            className="grid h-8 w-8 shrink-0 place-items-center rounded-lg text-base opacity-70 transition hover:bg-asquare-muted hover:opacity-100"
          >
            <span aria-hidden>{group.icon}</span>
          </button>
        ))}
      </nav>
      <div
        ref={scroller}
        className={`${heightClass} space-y-3 overflow-y-auto pr-1`}
        data-testid="emoji-grid"
      >
        {EMOJI_GROUPS.map((group) => (
          <section key={group.name} data-group={group.name}>
            <h4 className="sticky top-0 z-10 mb-1 bg-asquare-panel py-0.5 text-[10px] font-semibold uppercase tracking-wide text-muted">
              {group.name}
            </h4>
            <div className="grid grid-cols-8 gap-0.5">
              {group.emojis.map((emoji) => (
                <button
                  key={emoji}
                  type="button"
                  title={emoji}
                  aria-label={actionLabel ? `${actionLabel} ${emoji}` : emoji}
                  onClick={() => onPick(emoji)}
                  className="grid h-8 w-8 place-items-center rounded-lg text-xl transition hover:bg-asquare-muted"
                >
                  {emoji}
                </button>
              ))}
            </div>
          </section>
        ))}
      </div>
    </div>
  );
}

/**
 * Reacting to a message: a small pill with the usual reactions and a "+" that opens every emoji. The menu is drawn in a
 * portal with fixed coordinates taken from the button, then clamped to the window: inside the scrolling thread it would
 * be clipped (the first message) or run off the edge (left-aligned messages).
 */
export function ReactionPicker({
  message,
  onOpenChange,
}: {
  message: ChatMessage;
  onOpenChange?: (open: boolean) => void;
}) {
  const { actions, myEmployeeId } = useChat();
  const [open, setOpen] = useState(false);
  const [expanded, setExpanded] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);
  const buttonRef = useRef<HTMLDivElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);
  const mine = message.reactions.find(
    (r) => myEmployeeId && r.employeeIds.includes(myEmployeeId),
  )?.reaction;
  useEffect(() => onOpenChange?.(open), [open, onOpenChange]);

  // Place the menu above the button (below it when there is no room), centred, and inside the window. It is placed
  // again when it grows into the full emoji grid.
  useLayoutEffect(() => {
    if (!open || !buttonRef.current || !menuRef.current) return;
    const button = buttonRef.current.getBoundingClientRect();
    const menu = menuRef.current.getBoundingClientRect();
    const left = Math.min(
      Math.max(MENU_MARGIN, button.left + button.width / 2 - menu.width / 2),
      window.innerWidth - menu.width - MENU_MARGIN,
    );
    const above = button.top - menu.height - 6;
    const top =
      above >= MENU_MARGIN
        ? above
        : Math.max(
            MENU_MARGIN,
            Math.min(
              button.bottom + 6,
              window.innerHeight - menu.height - MENU_MARGIN,
            ),
          );
    setPos({ top, left });
  }, [open, expanded]);

  useEffect(() => {
    if (!open) return;
    const close = () => {
      setOpen(false);
      setExpanded(false);
    };
    const onDown = (event: MouseEvent) => {
      const target = event.target as Node;
      if (
        !buttonRef.current?.contains(target) &&
        !menuRef.current?.contains(target)
      )
        close();
    };
    const onKey = (event: KeyboardEvent) => event.key === "Escape" && close();
    document.addEventListener("mousedown", onDown);
    document.addEventListener("keydown", onKey);
    window.addEventListener("resize", close);
    // Any scroll (the thread included) moves the message away, but scrolling INSIDE the emoji grid must not close it.
    const onScroll = (event: Event) => {
      if (!menuRef.current?.contains(event.target as Node)) close();
    };
    window.addEventListener("scroll", onScroll, true);
    return () => {
      document.removeEventListener("mousedown", onDown);
      document.removeEventListener("keydown", onKey);
      window.removeEventListener("resize", close);
      window.removeEventListener("scroll", onScroll, true);
    };
  }, [open]);

  const choose = async (emoji: string) => {
    setError(null);
    const result = await actions.react(message.conversationId, message, emoji);
    if (result.ok) {
      setOpen(false);
      setExpanded(false);
    } else setError(result.message);
  };

  return (
    <div ref={buttonRef} className="relative">
      <IconButton
        label="React to message"
        aria-expanded={open}
        aria-haspopup="menu"
        onClick={() => {
          setPos(null);
          setExpanded(false);
          setOpen(!open);
        }}
        data-testid="react-button"
      >
        <FiSmile aria-hidden />
      </IconButton>
      {open &&
        createPortal(
          <div
            ref={menuRef}
            role="menu"
            aria-label="Reactions"
            data-testid="reaction-menu"
            style={{
              position: "fixed",
              top: pos?.top ?? 0,
              left: pos?.left ?? 0,
              visibility: pos ? "visible" : "hidden",
            }}
            className={`z-[60] border border-asquare-border bg-asquare-panel shadow-card ${
              expanded
                ? "w-80 max-w-[92vw] rounded-2xl p-3"
                : "flex gap-0.5 rounded-full p-1"
            }`}
          >
            {expanded ? (
              <EmojiGrid
                onPick={(emoji) => void choose(emoji)}
                actionLabel="React with"
              />
            ) : (
              <>
                {QUICK_REACTIONS.map((reaction) => (
                  <button
                    key={reaction.emoji}
                    type="button"
                    role="menuitem"
                    title={reaction.label}
                    aria-label={reaction.label}
                    aria-pressed={mine === reaction.emoji}
                    data-reaction={reaction.emoji}
                    onClick={() => void choose(reaction.emoji)}
                    className={`grid h-9 w-9 place-items-center rounded-full text-xl transition hover:scale-125 hover:bg-asquare-muted ${mine === reaction.emoji ? "bg-asquare-muted" : ""}`}
                  >
                    <span aria-hidden>{reaction.emoji}</span>
                  </button>
                ))}
                <button
                  type="button"
                  role="menuitem"
                  title="More reactions"
                  aria-label="More reactions"
                  data-testid="reaction-more"
                  onClick={() => {
                    setPos(null);
                    setExpanded(true);
                  }}
                  className="grid h-9 w-9 place-items-center rounded-full bg-asquare-muted/60 text-muted transition hover:bg-asquare-muted hover:text-primary"
                >
                  <FiPlus aria-hidden />
                </button>
              </>
            )}
            {error && (
              <span
                role="alert"
                className={`text-xs text-asquare-destructive ${expanded ? "mt-2 block" : "self-center px-2"}`}
              >
                {error}
              </span>
            )}
          </div>,
          document.body,
        )}
    </div>
  );
}

/** Reaction counts under a message; click one to add, switch to or clear yours. */
export function ReactionChips({
  message,
  mine,
}: {
  message: ChatMessage;
  mine: boolean;
}) {
  const { state, actions, myEmployeeId } = useChat();
  const [error, setError] = useState<string | null>(null);
  const [open, setOpen] = useState<string | null>(null);
  if (message.reactions.length === 0) return null;
  const conversation = state.conversations[message.conversationId];
  const nameOf = (id: string) =>
    id === myEmployeeId ? "You" : participantName(conversation, id, "Someone");

  return (
    <div
      className={`mt-1 flex flex-wrap gap-1 ${mine ? "justify-end" : ""}`}
      data-testid="reaction-chips"
    >
      {message.reactions.map((summary) => {
        const iReacted =
          !!myEmployeeId && summary.employeeIds.includes(myEmployeeId);
        const names = summary.employeeIds.map(nameOf);
        return (
          <div
            key={summary.reaction}
            className="relative"
            onMouseEnter={() => setOpen(summary.reaction)}
            onMouseLeave={() => setOpen((current) => (current === summary.reaction ? null : current))}
          >
          <button
            type="button"
            data-reaction={summary.reaction}
            aria-pressed={iReacted}
            aria-label={`${reactionLabel(summary.reaction)}: ${names.join(", ")}${iReacted ? ". Click to remove yours." : ""}`}
            onFocus={() => setOpen(summary.reaction)}
            onBlur={() => setOpen((current) => (current === summary.reaction ? null : current))}
            onClick={async () => {
              const result = await actions.react(
                message.conversationId,
                message,
                summary.reaction,
              );
              setError(result.ok ? null : result.message);
            }}
            className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs transition hover:bg-asquare-muted ${iReacted ? "border-asquare-primary bg-asquare-muted font-semibold text-primary" : "border-asquare-border text-muted"}`}
          >
            <span aria-hidden>{reactionEmoji(summary.reaction)}</span>
            {summary.count}
          </button>
          {open === summary.reaction && (
            <div
              role="tooltip"
              className={`absolute bottom-full z-30 mb-1.5 w-max max-w-56 rounded-lg border border-asquare-border bg-asquare-panel px-2.5 py-1.5 text-[11px] text-primary shadow-card ${mine ? "right-0" : "left-0"}`}
            >
              <p className="font-semibold">{reactionLabel(summary.reaction)}</p>
              <p className="text-muted">{names.join(", ")}</p>
            </div>
          )}
          </div>
        );
      })}
      {error && (
        <span role="alert" className="text-[11px] text-asquare-destructive">
          {error}
        </span>
      )}
    </div>
  );
}

function Popup({ children, label }: { children: ReactNode; label: string }) {
  return (
    <div
      role="dialog"
      aria-label={label}
      className="absolute bottom-full left-0 z-30 mb-2 w-80 max-w-[85vw] rounded-2xl border border-asquare-border bg-asquare-panel p-3 shadow-card"
    >
      {children}
    </div>
  );
}

/** Emoji grid that inserts into the message being written. */
export function EmojiPicker({
  onPick,
  children,
}: {
  onPick: (emoji: string) => void;
  children: (toggle: () => void, open: boolean) => ReactNode;
}) {
  const { open, setOpen, ref } = usePopover();
  return (
    <div ref={ref} className="relative">
      {children(() => setOpen(!open), open)}
      {open && (
        <Popup label="Emoji">
          <EmojiGrid onPick={onPick} />
        </Popup>
      )}
    </div>
  );
}

/** Sticker grid: choosing one sends it straight away. */
export function StickerPicker({
  onPick,
  children,
}: {
  onPick: (stickerId: string) => void;
  children: (toggle: () => void, open: boolean) => ReactNode;
}) {
  const { open, setOpen, ref } = usePopover();
  return (
    <div ref={ref} className="relative">
      {children(() => setOpen(!open), open)}
      {open && (
        <Popup label="Stickers">
          <div className="grid max-h-64 grid-cols-4 gap-1 overflow-y-auto">
            {STICKERS.map((sticker) => (
              <button
                key={sticker.id}
                type="button"
                title={sticker.label}
                aria-label={`Send sticker: ${sticker.label}`}
                data-sticker={sticker.id}
                onClick={() => {
                  onPick(sticker.id);
                  setOpen(false);
                }}
                className="grid h-16 place-items-center rounded-xl text-4xl transition hover:scale-110 hover:bg-asquare-muted"
              >
                {sticker.glyph}
              </button>
            ))}
          </div>
        </Popup>
      )}
    </div>
  );
}
