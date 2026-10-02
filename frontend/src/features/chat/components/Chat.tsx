"use client";

import { Suspense, useEffect, useRef, useState } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { FiArrowLeft, FiInfo, FiMessageSquare, FiPlus } from "react-icons/fi";
import { useChat } from "../hooks/ChatProvider";
import { conversationTitle, participantName } from "../lib/chat-format";
import { useChatDisplayPrefs } from "../lib/chat-prefs";
import { Composer } from "./Composer";
import { ConversationList } from "./ConversationList";
import { ConversationDetails } from "./ConversationDetails";
import { DeactivatedMark } from "./shared/DeactivatedMark";
import { MessageThread } from "./MessageThread";
import { NewConversationDialog } from "./NewConversationDialog";
import {
  ChatAvatar,
  ConnectionBadge,
  PresenceLabel,
  IconButton,
  primaryButtonClass,
} from "./shared/chat-ui";

export default function ChatShell() {
  const { state, myEmployeeId, actions } = useChat();
  const [creating, setCreating] = useState(false);
  const [detailsOpen, setDetailsOpen] = useState(false);
  const selected = state.selectedId
    ? state.conversations[state.selectedId]
    : undefined;



  // Details are per conversation: switching closes them so stale member lists are never shown.
  useEffect(() => setDetailsOpen(false), [state.selectedId]);

  const title = selected ? conversationTitle(selected, myEmployeeId) : "";
  const isGroup = selected?.type === "Group";
  const other = selected?.participants.find(
    (p) => p.employeeId !== myEmployeeId,
  );
  const peerOnline = Boolean(other && state.online[other.employeeId]);
  // Who is typing right now (by the name I know them by), unless I chose to hide typing status for this chat.
  const prefs = useChatDisplayPrefs(selected?.id ?? "");
  const typingNames =
    selected && prefs.showTyping
      ? Object.entries(state.typing[selected.id] ?? {}).map(
          ([employeeId, entry]) =>
            participantName(selected, employeeId, entry.displayName).split(
              " ",
            )[0],
        )
      : [];
  const onlineCount = selected
    ? selected.participants.filter(
        (p) => p.employeeId !== myEmployeeId && state.online[p.employeeId],
      ).length
    : 0;

  return (
    <div
      className="flex min-h-0 flex-1 overflow-hidden bg-asquare-panel text-primary"
      data-testid="chat-root"
    >
      {/* Conversation list: full width on phones until a conversation is opened. */}
      <div
        className={`w-full shrink-0 border-r border-asquare-border md:block md:w-[340px] ${selected ? "hidden" : "block"}`}
      >
        <ConversationList onNew={() => setCreating(true)} />
      </div>

      <div
        className={`min-w-0 flex-1 flex-col ${selected ? "flex" : "hidden md:flex"}`}
      >
        {state.notice && (
          <div
            role="status"
            className="flex items-center justify-between gap-3 bg-asquare-muted px-4 py-2 text-xs"
          >
            <span>{state.notice}</span>
            <button
              type="button"
              className="font-semibold text-asquare-primary hover:underline"
              onClick={actions.dismissNotice}
            >
              Dismiss
            </button>
          </div>
        )}

        {selected ? (
          <div className="flex min-h-0 flex-1">
            <div className="flex min-w-0 flex-1 flex-col">
              <header className="flex items-center gap-3 border-b border-asquare-border px-4 py-3">
                <IconButton
                  label="Back to conversations"
                  className="md:hidden"
                  onClick={() => actions.select(null)}
                >
                  <FiArrowLeft aria-hidden />
                </IconButton>
                <ChatAvatar
                  name={title}
                  seed={isGroup ? selected.id : other?.employeeId}
                  group={isGroup}
                  employeeId={isGroup ? undefined : other?.employeeId}
                  groupPicture={
                    isGroup
                      ? {
                          conversationId: selected.id,
                          updatedAt: selected.pictureUpdatedAt,
                        }
                      : undefined
                  }
                  size="md"
                  online={
                    !isGroup && other
                      ? Boolean(state.online[other.employeeId])
                      : undefined
                  }
                />
                <div className="min-w-0 flex-1">
                  <h2 className="flex items-center gap-1.5 text-sm font-semibold">
                    <span className="truncate" data-testid="chat-title">
                      {title}
                    </span>
                    {!isGroup && other?.isDeactivated && <DeactivatedMark />}
                  </h2>
                  <p className="flex items-center gap-2 text-xs text-muted">
                    {typingNames.length > 0 ? (
                      <span
                        className="italic text-asquare-primary"
                        data-testid="chat-header-typing"
                      >
                        {typingNames.length === 1
                          ? `${typingNames[0]} is typing…`
                          : "Several people are typing…"}
                      </span>
                    ) : isGroup ? (
                      <span>
                        {selected.participants.length} members
                        {onlineCount > 0 && ` · ${onlineCount} online`}
                      </span>
                    ) : (
                      <PresenceLabel online={peerOnline} />
                    )}
                    {/* My own link to the server: only worth showing when it is not healthy. */}
                    {state.status !== "connected" && (
                      <ConnectionBadge status={state.status} />
                    )}
                  </p>
                </div>
                <IconButton
                  label={detailsOpen ? "Hide details" : "Show details"}
                  onClick={() => setDetailsOpen((v) => !v)}
                  aria-pressed={detailsOpen}
                >
                  <FiInfo aria-hidden />
                </IconButton>
              </header>
              <MessageThread
                key={`thread-${selected.id}`}
                conversation={selected}
              />
              <Composer
                key={`composer-${selected.id}`}
                conversationId={selected.id}
              />
            </div>
            {detailsOpen && (
              <div className="fixed inset-y-0 right-0 z-40 w-[min(340px,92vw)] shrink-0 border-l border-asquare-border bg-asquare-panel shadow-card lg:static lg:z-auto lg:w-[320px] lg:shadow-none">
                <ConversationDetails
                  conversation={selected}
                  onClose={() => setDetailsOpen(false)}
                />
              </div>
            )}
          </div>
        ) : (
          <div className="flex flex-1 flex-col items-center justify-center gap-4 p-8 text-center">
            <span className="grid h-16 w-16 place-items-center rounded-2xl bg-asquare-muted text-3xl text-asquare-primary">
              <FiMessageSquare aria-hidden />
            </span>
            <div>
              <h2 className="text-lg font-semibold">Your messages</h2>
              <p className="mt-1 max-w-sm text-sm text-muted">
                Pick a conversation from the list, or start a new one with a
                colleague or a group.
              </p>
            </div>
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => setCreating(true)}
            >
              <FiPlus aria-hidden /> New conversation
            </button>
          </div>
        )}
      </div>

      {creating && <NewConversationDialog onClose={() => setCreating(false)} />}
      <Suspense fallback={null}>
        <DeepLinkWatcher
          conversationsLoaded={state.conversationsLoaded}
          conversations={state.conversations}
          onFound={actions.select}
        />
      </Suspense>
    </div>
  );
}

/**
 * Opened from a notification or a "jump to chat" search result: /communication/chat?c=<conversationId>. Watches the
 * param (not just the URL at mount) so picking another chat result while already on this page still works.
 * `useSearchParams` opts its subtree out of prerendering, so it is isolated here behind its own Suspense boundary.
 */
function DeepLinkWatcher({
  conversationsLoaded,
  conversations,
  onFound,
}: {
  conversationsLoaded: boolean;
  conversations: Record<string, unknown>;
  onFound: (conversationId: string) => void;
}) {
  const router = useRouter();
  const pathname = usePathname();
  const wantedConversationId = useSearchParams().get("c");
  const handledRef = useRef<string | null>(null);
  const onFoundRef = useRef(onFound);
  onFoundRef.current = onFound;

  useEffect(() => {
    if (!wantedConversationId || !conversationsLoaded) return;
    // Already applied this deep link. history.replaceState does not clear useSearchParams; without this guard,
    // select → re-render → effect → select loops until "Maximum update depth exceeded".
    if (handledRef.current === wantedConversationId) return;
    if (!conversations[wantedConversationId]) return;

    handledRef.current = wantedConversationId;
    onFoundRef.current(wantedConversationId);
    router.replace(pathname, { scroll: false });
  }, [
    wantedConversationId,
    conversationsLoaded,
    conversations,
    router,
    pathname,
  ]);

  useEffect(() => {
    if (!wantedConversationId) handledRef.current = null;
  }, [wantedConversationId]);

  return null;
}
