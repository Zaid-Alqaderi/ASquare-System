"use client";

import { useEffect, useState } from "react";
import { FiArrowLeft, FiInfo, FiMessageSquare, FiPlus } from "react-icons/fi";
import { ChatProvider, useChat } from "../hooks/ChatProvider";
import { conversationTitle } from "../lib/chat-format";
import { Composer } from "./Composer";
import { ConversationList } from "./ConversationList";
import { MembersPanel } from "./MembersPanel";
import { MessageThread } from "./MessageThread";
import { NewConversationDialog } from "./NewConversationDialog";
import { ChatAvatar, ConnectionBadge, IconButton, primaryButtonClass } from "./shared/chat-ui";

export default function Chat() {
  return (
    <ChatProvider>
      <ChatShell />
    </ChatProvider>
  );
}

function ChatShell() {
  const { state, myEmployeeId, actions } = useChat();
  const [creating, setCreating] = useState(false);
  const [detailsOpen, setDetailsOpen] = useState(false);
  const selected = state.selectedId ? state.conversations[state.selectedId] : undefined;

  // Details are per conversation: switching closes them so stale member lists are never shown.
  useEffect(() => setDetailsOpen(false), [state.selectedId]);

  const title = selected ? conversationTitle(selected, myEmployeeId) : "";
  const isGroup = selected?.type === "Group";
  const other = selected?.participants.find((p) => p.employeeId !== myEmployeeId);

  return (
    <div
      className="flex h-[calc(100vh-11rem)] min-h-[560px] overflow-hidden rounded-2xl border border-asquare-border bg-asquare-panel text-primary shadow-card"
      data-testid="chat-root"
    >
      {/* Conversation list: full width on phones until a conversation is opened. */}
      <div className={`w-full shrink-0 border-r border-asquare-border md:block md:w-[340px] ${selected ? "hidden" : "block"}`}>
        <ConversationList onNew={() => setCreating(true)} />
      </div>

      <div className={`min-w-0 flex-1 flex-col ${selected ? "flex" : "hidden md:flex"}`}>
        {state.notice && (
          <div role="status" className="flex items-center justify-between gap-3 bg-asquare-muted px-4 py-2 text-xs">
            <span>{state.notice}</span>
            <button type="button" className="font-semibold text-asquare-primary hover:underline" onClick={actions.dismissNotice}>Dismiss</button>
          </div>
        )}

        {selected ? (
          <div className="flex min-h-0 flex-1">
            <div className="flex min-w-0 flex-1 flex-col">
              <header className="flex items-center gap-3 border-b border-asquare-border px-4 py-3">
                <IconButton label="Back to conversations" className="md:hidden" onClick={() => actions.select(null)}>
                  <FiArrowLeft aria-hidden />
                </IconButton>
                <ChatAvatar name={title} seed={isGroup ? selected.id : other?.employeeId} group={isGroup} size="md" />
                <div className="min-w-0 flex-1">
                  <h2 className="truncate text-sm font-semibold" data-testid="chat-title">{title}</h2>
                  <p className="flex items-center gap-2 text-xs text-muted">
                    {isGroup ? `${selected.participants.length} members` : "Direct message"}
                    <ConnectionBadge status={state.status} />
                  </p>
                </div>
                <IconButton label={detailsOpen ? "Hide details" : "Show details"} onClick={() => setDetailsOpen((v) => !v)} aria-pressed={detailsOpen}>
                  <FiInfo aria-hidden />
                </IconButton>
              </header>
              <MessageThread key={`thread-${selected.id}`} conversation={selected} />
              <Composer key={`composer-${selected.id}`} conversationId={selected.id} />
            </div>
            {detailsOpen && (
              <div className="fixed inset-y-0 right-0 z-40 w-[min(340px,92vw)] shrink-0 border-l border-asquare-border bg-asquare-panel shadow-card lg:static lg:z-auto lg:w-[320px] lg:shadow-none">
                <MembersPanel conversation={selected} onClose={() => setDetailsOpen(false)} />
              </div>
            )}
          </div>
        ) : (
          <div className="flex flex-1 flex-col items-center justify-center gap-4 p-8 text-center">
            <span className="grid h-16 w-16 place-items-center rounded-2xl bg-asquare-muted text-3xl text-asquare-primary"><FiMessageSquare aria-hidden /></span>
            <div>
              <h2 className="text-lg font-semibold">Your messages</h2>
              <p className="mt-1 max-w-sm text-sm text-muted">Pick a conversation from the list, or start a new one with a colleague or a group.</p>
            </div>
            <button type="button" className={primaryButtonClass} onClick={() => setCreating(true)}><FiPlus aria-hidden /> New conversation</button>
          </div>
        )}
      </div>

      {creating && <NewConversationDialog onClose={() => setCreating(false)} />}
    </div>
  );
}
