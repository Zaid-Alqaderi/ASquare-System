"use client";

import { useMemo, useState } from "react";
import {
  FiArchive,
  FiBell,
  FiBellOff,
  FiCheckCircle,
  FiCircle,
  FiPlus,
  FiSearch,
  FiTrash2,
} from "react-icons/fi";
import type { ChatConversation } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { RelativeTime } from "@/shared/components/ui/RelativeTime";
import {
  conversationTitle,
  participantName,
  previewText,
} from "../lib/chat-format";
import { ActionMenu, type ActionMenuItem } from "./shared/ActionMenu";
import { DeactivatedMark } from "./shared/DeactivatedMark";
import { DeleteChatDialog } from "./shared/DeleteChatDialog";
import {
  desktopNotificationsSupported,
  refreshNotificationPermission,
  requestNotificationPermission,
  useDesktopNotificationPreference,
  useNotificationPermission,
} from "../lib/desktop-notifications";
import {
  ChatAvatar,
  IconButton,
  Spinner,
  secondaryButtonClass,
  inputClass,
} from "./shared/chat-ui";

export function ConversationList({ onNew }: { onNew: () => void }) {
  const { state, myEmployeeId, actions } = useChat();
  const [query, setQuery] = useState("");
  const [deleting, setDeleting] = useState<ChatConversation | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const run = async (
    action: Promise<{ ok: true } | { ok: false; message: string }>,
  ) => {
    const result = await action;
    setActionError(result.ok ? null : result.message);
  };

  const items = useMemo(() => {
    const needle = query.trim().toLowerCase();
    return Object.values(state.conversations)
      .filter((conversation) => conversation.isArchived === state.showArchived)
      .filter((conversation) => {
        if (!needle) return true;
        return (
          conversationTitle(conversation, myEmployeeId)
            .toLowerCase()
            .includes(needle) ||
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
    () =>
      Object.values(state.conversations)
        .filter((c) => !c.isArchived && !c.isMuted)
        .reduce((sum, c) => sum + c.unreadCount, 0),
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
                <span
                  data-testid="chat-total-unread"
                  className="rounded-full bg-asquare-primary px-2 py-0.5 text-[10px] font-bold text-on-primary"
                >
                  {totalUnread > 99 ? "99+" : totalUnread}
                </span>
              )}
            </h2>
          </div>
          <div className="flex items-center gap-1">
            <IconButton
              label="New conversation"
              onClick={onNew}
              className="bg-asquare-primary text-on-primary hover:bg-asquare-primary hover:text-on-primary hover:opacity-90"
            >
              <FiPlus aria-hidden />
            </IconButton>
          </div>
        </div>
        <label className="relative block">
          <span className="sr-only">Search conversations</span>
          <FiSearch
            aria-hidden
            className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle"
          />
          <input
            type="search"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search conversations"
            className={`${inputClass} pl-9`}
          />
        </label>
        <div
          role="tablist"
          aria-label="Conversation filter"
          className="flex gap-1 rounded-lg bg-asquare-muted p-1 text-xs font-semibold"
        >
          {([false, true] as const).map((archived) => (
            <button
              key={String(archived)}
              role="tab"
              aria-selected={state.showArchived === archived}
              type="button"
              onClick={() => actions.setShowArchived(archived)}
              className={`flex-1 rounded-md px-2 py-1.5 transition ${state.showArchived === archived ? "bg-asquare-panel text-primary shadow-card" : "text-muted hover:text-primary"}`}
            >
              {archived
                ? `Archived${archivedCount ? ` (${archivedCount})` : ""}`
                : "Active"}
            </button>
          ))}
        </div>
      </div>

      <div
        className="min-h-0 flex-1 overflow-y-auto"
        data-testid="chat-conversation-list"
      >
        {!state.conversationsLoaded && (
          <div className="flex items-center justify-center gap-2 p-8 text-sm text-muted">
            <Spinner /> Loading conversations…
          </div>
        )}
        {state.conversationsError && (
          <div
            role="alert"
            className="m-4 space-y-2 rounded-lg border border-asquare-destructive/40 p-3 text-xs text-asquare-destructive"
          >
            <p>{state.conversationsError}</p>
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => void actions.refresh()}
            >
              Retry
            </button>
          </div>
        )}
        {actionError && (
          <p
            role="alert"
            className="m-3 rounded-lg border border-asquare-destructive/40 p-2 text-xs text-asquare-destructive"
          >
            {actionError}
          </p>
        )}
        {state.conversationsLoaded &&
          !state.conversationsError &&
          items.length === 0 && (
            <div className="p-8 text-center text-sm text-muted">
              {query ? (
                "No conversations match your search."
              ) : state.showArchived ? (
                <span className="flex flex-col items-center gap-2">
                  <FiArchive aria-hidden className="text-2xl text-subtle" />
                  Nothing archived.
                </span>
              ) : (
                <span className="flex flex-col items-center gap-3">
                  No conversations yet.
                  <button
                    type="button"
                    onClick={onNew}
                    className={secondaryButtonClass}
                  >
                    Start one
                  </button>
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
              online={state.online}
              typing={Object.entries(state.typing[conversation.id] ?? {}).map(
                ([employeeId, entry]) => ({
                  displayName: participantName(
                    conversation,
                    employeeId,
                    entry.displayName,
                  ),
                }),
              )}
              onSelect={() => actions.select(conversation.id)}
              menu={[
                conversation.isUnread
                  ? {
                      key: "mark-read",
                      label: "Mark as read",
                      icon: <FiCheckCircle />,
                      // Re-ack at least the known cursor so a "marked unread" flag clears even when latestSequence
                      // is behind lastReadSequence (otherwise markRead used to no-op and the row stayed unread).
                      onSelect: () =>
                        actions.markRead(
                          conversation.id,
                          Math.max(
                            conversation.latestSequence,
                            conversation.lastReadSequence,
                          ),
                        ),
                    }
                  : {
                      key: "mark-unread",
                      label: "Mark as unread",
                      icon: <FiCircle />,
                      onSelect: () =>
                        void run(actions.markUnread(conversation.id)),
                    },
                {
                  key: "archive",
                  label: conversation.isArchived ? "Unarchive" : "Archive",
                  icon: <FiArchive />,
                  onSelect: () =>
                    void run(
                      actions.setArchived(
                        conversation.id,
                        !conversation.isArchived,
                      ),
                    ),
                },
                {
                  key: "mute",
                  label: conversation.isMuted
                    ? "Unmute notifications"
                    : "Mute notifications",
                  icon: conversation.isMuted ? <FiBell /> : <FiBellOff />,
                  onSelect: () =>
                    void run(
                      actions.setMuted(conversation.id, !conversation.isMuted),
                    ),
                },
                {
                  key: "delete",
                  label: "Delete chat",
                  icon: <FiTrash2 />,
                  danger: true,
                  onSelect: () => setDeleting(conversation),
                },
              ]}
            />
          ))}
        </ul>
      </div>
      {deleting && (
        <DeleteChatDialog
          conversation={deleting}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  );
}

const timeOf = (conversation: ChatConversation) =>
  conversation.lastMessage
    ? new Date(conversation.lastMessage.createdAt).getTime()
    : 0;

function ConversationRow({
  conversation,
  selected,
  myEmployeeId,
  online,
  typing,
  onSelect,
  menu,
}: {
  conversation: ChatConversation;
  selected: boolean;
  myEmployeeId: string | null;
  online: Record<string, true>;
  typing: { displayName: string }[];
  onSelect: () => void;
  menu: ActionMenuItem[];
}) {
  const title = conversationTitle(conversation, myEmployeeId);
  const isGroup = conversation.type === "Group";
  const other = conversation.participants.find(
    (p) => p.employeeId !== myEmployeeId,
  );
  const hasGroupPicture = isGroup && Boolean(conversation.pictureUpdatedAt);
  // Direct chats: the other person. Groups without a custom picture: a member's real PFP (not letter initials).
  const faceEmployeeId = hasGroupPicture
    ? undefined
    : (other?.employeeId ?? conversation.participants[0]?.employeeId);
  const unread = conversation.unreadCount;
  // "Marked as unread" has no message count, so it shows as a dot; either way the row reads as unread (bold).
  const markedOnly = conversation.isMarkedUnread && unread === 0;
  const isUnread = conversation.isUnread;
  const hasBadge = unread > 0 || markedOnly;
  const [menuOpen, setMenuOpen] = useState(false);
  // The menu trigger takes over the badge's spot while it is showing.
  const badgeFade = `transition-opacity [@media(hover:hover)]:group-hover:opacity-0 ${menuOpen ? "opacity-0" : ""}`;
  return (
    <li className="group relative" data-unread={isUnread || undefined}>
      <button
        type="button"
        onClick={onSelect}
        aria-current={selected ? "true" : undefined}
        data-conversation-id={conversation.id}
        className={`flex w-full items-center gap-3 px-4 py-3 text-left transition focus-visible:outline focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-asquare-primary ${
          selected ? "bg-asquare-muted" : "hover:bg-asquare-muted/60"
        }`}
      >
        <ChatAvatar
          name={title}
          seed={isGroup ? conversation.id : faceEmployeeId}
          group={hasGroupPicture}
          employeeId={faceEmployeeId}
          groupPicture={
            hasGroupPicture
              ? {
                  conversationId: conversation.id,
                  updatedAt: conversation.pictureUpdatedAt,
                }
              : undefined
          }
          size="md"
          online={
            !isGroup && other ? Boolean(online[other.employeeId]) : undefined
          }
        />
        <span className="min-w-0 flex-1">
          <span className="flex items-baseline justify-between gap-2">
            <span
              className={`flex min-w-0 items-center gap-1.5 text-sm ${isUnread ? "font-bold" : "font-medium"}`}
            >
              <span className="truncate">{title}</span>
              {!isGroup && other?.isDeactivated && <DeactivatedMark />}
            </span>
            {conversation.isMuted && (
              <FiBellOff
                aria-label="Muted"
                className="h-3 w-3 shrink-0 text-subtle"
              />
            )}
          </span>
          <span
            className={`mt-0.5 flex items-center justify-between gap-2 [@media(hover:none)]:pr-9 ${hasBadge ? "" : "[@media(hover:hover)]:group-hover:pr-9"}`}
          >
            <span className="flex min-w-0 flex-1 items-baseline gap-1.5 text-xs">
              <span
                className={`min-w-0 truncate ${isUnread ? "text-primary" : "text-muted"}`}
              >
                {typing.length > 0 ? (
                  <span className="italic text-asquare-primary">
                    {typing.length === 1
                      ? `${typing[0].displayName.split(" ")[0]} is typing…`
                      : "Several people are typing…"}
                  </span>
                ) : (
                  previewText(
                    conversation.lastMessage,
                    myEmployeeId,
                    isGroup,
                    conversation,
                  )
                )}
              </span>
              {conversation.lastMessage && typing.length === 0 && (
                // Kept out of the truncating text so the preview shortens instead of running under the time.
                <span
                  className={`shrink-0 whitespace-nowrap text-[11px] ${isUnread && !conversation.isMuted ? "font-semibold text-asquare-primary" : "text-subtle"}`}
                >
                  · <RelativeTime iso={conversation.lastMessage.createdAt} />
                </span>
              )}
            </span>
            {unread > 0 && (
              <span
                data-testid="chat-unread-badge"
                aria-label={`${unread} unread`}
                className={`grid h-5 min-w-5 shrink-0 place-items-center rounded-full px-1.5 text-[10px] font-bold ${conversation.isMuted ? "bg-asquare-muted text-muted" : "bg-asquare-primary text-on-primary"} ${badgeFade}`}
              >
                {unread > 99 ? "99+" : unread}
              </span>
            )}
            {markedOnly && (
              <span
                data-testid="chat-marked-unread"
                role="img"
                aria-label="Marked as unread"
                className={`h-2.5 w-2.5 shrink-0 rounded-full bg-asquare-primary ${badgeFade}`}
              />
            )}
          </span>
        </span>
      </button>
      {/* Sits in the badge slot (bottom right): hidden until the row is hovered or focused, like other chat apps. */}
      <div
        className={`absolute bottom-1.5 right-2 rounded-full bg-asquare-panel transition-opacity duration-150 focus-within:opacity-100 group-hover:opacity-100 [@media(hover:none)]:opacity-100 ${menuOpen ? "opacity-100" : "opacity-0"}`}
      >
        <ActionMenu
          label={`Actions for ${title}`}
          items={menu}
          testId="chat-row-menu"
          onOpenChange={setMenuOpen}
        />
      </div>
    </li>
  );
}

/**
 * Browser desktop notifications for new messages while this tab is hidden or another conversation is open. A plain
 * per-device on/off toggle, not a scheduled do-not-disturb system: nothing like that existed in this codebase to
 * build on, and this covers the actual ask (turn it on, turn it off) without inventing a bigger feature.
 */
function DesktopNotificationsToggle() {
  const preference = useDesktopNotificationPreference();
  const enabled = preference.enabled;
  const permission = useNotificationPermission();
  const [busy, setBusy] = useState(false);

  if (!desktopNotificationsSupported()) return null;

  const toggle = async () => {
    setBusy(true);
    try {
      if (enabled) {
        await preference.update(false);
        return;
      }
      const result = await requestNotificationPermission();
      refreshNotificationPermission();
      if (result === "granted") await preference.update(true);
    } catch {
      // The persisted value remains unchanged; the next click retries.
    } finally {
      setBusy(false);
    }
  };

  const label =
    preference.error
      ? "Chat notification preference could not be saved; try again"
      : permission === "denied"
      ? "Desktop notifications are blocked in your browser's site settings"
      : enabled
        ? "Turn off desktop notifications"
        : "Turn on desktop notifications for new messages";

  return (
    <IconButton
      label={label}
      aria-pressed={enabled}
      disabled={busy || preference.loading || permission === "denied"}
      onClick={() => void toggle()}
      data-testid="desktop-notifications-toggle"
      className={enabled ? "text-asquare-primary" : undefined}
    >
      {enabled ? <FiBell aria-hidden /> : <FiBellOff aria-hidden />}
    </IconButton>
  );
}
