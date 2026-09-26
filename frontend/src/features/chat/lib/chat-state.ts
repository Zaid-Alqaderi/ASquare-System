import type {
  ChatAttachment,
  ChatConversation,
  ChatMessage,
} from "@/shared/lib/api";
import type { ChatConnectionStatus } from "./chat-connection";
import { lastMessageFrom } from "./chat-format";

/** A message this client has sent (or is sending) that the server has not confirmed yet. */
export interface PendingMessage {
  /** UUID v4, reused on retry so the server can de-duplicate (idempotent send). */
  clientMessageId: string;
  body: string | null;
  attachments: ChatAttachment[];
  createdAt: string;
  status: "sending" | "failed";
  error: string | null;
  /** False when the failure cannot be fixed by sending the same thing again. */
  retryable: boolean;
}

export interface ThreadState {
  /** Ascending by sequence. */
  messages: ChatMessage[];
  pending: PendingMessage[];
  /** More history exists before the oldest loaded message. */
  hasMore: boolean;
  loading: boolean;
  loadingOlder: boolean;
  loaded: boolean;
  error: string | null;
}

export interface TypingEntry {
  displayName: string;
  /** epoch ms after which the indicator is dropped even if no "stopped" arrives */
  expiresAt: number;
}

export interface ChatState {
  conversations: Record<string, ChatConversation>;
  conversationsLoaded: boolean;
  conversationsError: string | null;
  threads: Record<string, ThreadState>;
  typing: Record<string, Record<string, TypingEntry>>;
  status: ChatConnectionStatus;
  selectedId: string | null;
  showArchived: boolean;
  /** Shown once in the UI, e.g. "You were removed from Marketing". */
  notice: string | null;
}

export const emptyThread = (): ThreadState => ({
  messages: [],
  pending: [],
  hasMore: false,
  loading: false,
  loadingOlder: false,
  loaded: false,
  error: null,
});

export const initialChatState: ChatState = {
  conversations: {},
  conversationsLoaded: false,
  conversationsError: null,
  threads: {},
  typing: {},
  status: "idle",
  selectedId: null,
  showArchived: false,
  notice: null,
};

export type ChatAction =
  | { type: "status"; status: ChatConnectionStatus }
  | { type: "conversationsLoaded"; conversations: ChatConversation[] }
  | { type: "conversationsError"; message: string }
  | { type: "conversationUpserted"; conversation: ChatConversation }
  | { type: "conversationRemoved"; conversationId: string; notice?: string }
  | { type: "select"; conversationId: string | null }
  | { type: "showArchived"; value: boolean }
  | { type: "notice"; message: string | null }
  | { type: "threadLoading"; conversationId: string; older?: boolean }
  | { type: "threadLoaded"; conversationId: string; messages: ChatMessage[]; hasMore: boolean; replace: boolean }
  | { type: "threadOlderLoaded"; conversationId: string; messages: ChatMessage[]; hasMore: boolean }
  | { type: "threadError"; conversationId: string; message: string }
  | { type: "messageUpsert"; message: ChatMessage; fromEvent: boolean; myEmployeeId: string | null }
  | { type: "pendingAdded"; conversationId: string; pending: PendingMessage }
  | { type: "pendingUpdated"; conversationId: string; clientMessageId: string; patch: Partial<PendingMessage> }
  | { type: "pendingRemoved"; conversationId: string; clientMessageId: string }
  | { type: "messageConfirmed"; conversationId: string; clientMessageId: string; message: ChatMessage; myEmployeeId: string | null }
  | { type: "readLocal"; conversationId: string; sequence: number; employeeId: string; isMe: boolean }
  | { type: "typing"; conversationId: string; employeeId: string; displayName: string; isTyping: boolean; now: number }
  | { type: "typingPrune"; now: number };

export const TYPING_TTL_MS = 6000;

/** Insert or replace by id, keep ascending sequence order, never lose an already-known newer state. */
export function mergeMessages(existing: ChatMessage[], incoming: ChatMessage[]): ChatMessage[] {
  if (incoming.length === 0) return existing;
  const byId = new Map(existing.map((message) => [message.id, message]));
  for (const message of incoming) byId.set(message.id, message);
  return [...byId.values()].sort((a, b) => a.sequence - b.sequence);
}

function withThread(state: ChatState, conversationId: string, update: (thread: ThreadState) => ThreadState): ChatState {
  const thread = state.threads[conversationId] ?? emptyThread();
  return { ...state, threads: { ...state.threads, [conversationId]: update(thread) } };
}

function bumpConversationFromMessage(
  conversation: ChatConversation,
  message: ChatMessage,
  isSelected: boolean,
  myEmployeeId: string | null,
  fromEvent: boolean,
): ChatConversation {
  const isNewest = message.sequence >= conversation.latestSequence;
  const isPreview = conversation.lastMessage?.sequence === message.sequence;
  const mine = message.senderEmployeeId === myEmployeeId;
  let next = conversation;
  if (isNewest) {
    // A brand-new message from someone else counts as unread unless the conversation is open on screen (the read
    // marker then clears it). The server's number replaces this guess on the next list refresh.
    const isCreate = message.sequence > conversation.latestSequence;
    next = {
      ...next,
      latestSequence: message.sequence,
      lastMessage: lastMessageFrom(message),
      unreadCount: next.unreadCount + (fromEvent && isCreate && !mine && !isSelected && !message.deletedAt ? 1 : 0),
      isArchived: isCreate ? false : next.isArchived, // a new message unarchives the conversation for everyone
    };
  } else if (isPreview) {
    next = { ...next, lastMessage: lastMessageFrom(message) };
  }
  return next;
}

export function chatReducer(state: ChatState, action: ChatAction): ChatState {
  switch (action.type) {
    case "status":
      return { ...state, status: action.status };

    case "conversationsLoaded": {
      const conversations: Record<string, ChatConversation> = {};
      for (const conversation of action.conversations) conversations[conversation.id] = conversation;
      const selectedGone = state.selectedId !== null && !conversations[state.selectedId];
      return {
        ...state,
        conversations,
        conversationsLoaded: true,
        conversationsError: null,
        selectedId: selectedGone ? null : state.selectedId,
        notice: selectedGone && state.notice === null ? "You are no longer in that conversation." : state.notice,
      };
    }

    case "conversationsError":
      return { ...state, conversationsError: action.message, conversationsLoaded: true };

    case "conversationUpserted":
      return {
        ...state,
        conversations: { ...state.conversations, [action.conversation.id]: action.conversation },
      };

    case "conversationRemoved": {
      const { [action.conversationId]: _removed, ...rest } = state.conversations;
      void _removed;
      const { [action.conversationId]: _thread, ...threads } = state.threads;
      void _thread;
      return {
        ...state,
        conversations: rest,
        threads,
        selectedId: state.selectedId === action.conversationId ? null : state.selectedId,
        notice: action.notice ?? state.notice,
      };
    }

    case "select":
      return { ...state, selectedId: action.conversationId };

    case "showArchived":
      return { ...state, showArchived: action.value };

    case "notice":
      return { ...state, notice: action.message };

    case "threadLoading":
      return withThread(state, action.conversationId, (thread) =>
        action.older
          ? { ...thread, loadingOlder: true, error: null }
          : { ...thread, loading: !thread.loaded, error: null },
      );

    case "threadLoaded":
      return withThread(state, action.conversationId, (thread) => ({
        ...thread,
        // A refresh replaces the newest window (picking up edits and deletes) but keeps older history already loaded.
        messages: action.replace
          ? mergeMessages(
              thread.messages.filter((m) => action.messages.length === 0 || m.sequence < action.messages[0].sequence),
              action.messages,
            )
          : mergeMessages(thread.messages, action.messages),
        // Once history is loaded, only paging older can change whether more exists.
        hasMore: thread.loaded ? thread.hasMore : action.hasMore,
        loading: false,
        loaded: true,
        error: null,
      }));

    case "threadOlderLoaded":
      return withThread(state, action.conversationId, (thread) => ({
        ...thread,
        messages: mergeMessages(thread.messages, action.messages),
        hasMore: action.hasMore,
        loadingOlder: false,
      }));

    case "threadError":
      // A thread for a conversation we no longer know about (removed meanwhile) must not be re-created.
      if (!state.conversations[action.conversationId]) return state;
      return withThread(state, action.conversationId, (thread) => ({
        ...thread,
        loading: false,
        loadingOlder: false,
        error: action.message,
      }));

    case "messageUpsert": {
      const { message } = action;
      const thread = state.threads[message.conversationId];
      let next = state;
      if (thread?.loaded) {
        next = withThread(next, message.conversationId, (t) => {
          // The live copy of my own message arrives before/around the POST response: drop the matching pending bubble.
          const mine = message.senderEmployeeId === action.myEmployeeId;
          let pending = t.pending;
          if (action.fromEvent && mine && !t.messages.some((m) => m.id === message.id)) {
            const index = t.pending.findIndex(
              (p) =>
                (p.body ?? "").trim() === (message.body ?? "").trim() &&
                p.attachments.length === message.attachments.length,
            );
            if (index >= 0) pending = t.pending.filter((_, i) => i !== index);
          }
          return { ...t, messages: mergeMessages(t.messages, [message]), pending };
        });
      }
      const conversation = state.conversations[message.conversationId];
      if (conversation) {
        const isSelected = state.selectedId === message.conversationId;
        next = {
          ...next,
          conversations: {
            ...next.conversations,
            [conversation.id]: bumpConversationFromMessage(
              conversation,
              message,
              isSelected,
              action.myEmployeeId,
              action.fromEvent,
            ),
          },
        };
      }
      return next;
    }

    case "pendingAdded":
      return withThread(state, action.conversationId, (t) => ({ ...t, pending: [...t.pending, action.pending] }));

    case "pendingUpdated":
      return withThread(state, action.conversationId, (t) => ({
        ...t,
        pending: t.pending.map((p) => (p.clientMessageId === action.clientMessageId ? { ...p, ...action.patch } : p)),
      }));

    case "pendingRemoved":
      return withThread(state, action.conversationId, (t) => ({
        ...t,
        pending: t.pending.filter((p) => p.clientMessageId !== action.clientMessageId),
      }));

    case "messageConfirmed": {
      const removed = withThread(state, action.conversationId, (t) => ({
        ...t,
        pending: t.pending.filter((p) => p.clientMessageId !== action.clientMessageId),
      }));
      return chatReducer(removed, {
        type: "messageUpsert",
        message: action.message,
        fromEvent: false,
        myEmployeeId: action.myEmployeeId,
      });
    }

    case "readLocal": {
      const conversation = state.conversations[action.conversationId];
      if (!conversation) return state;
      const participants = conversation.participants.map((p) =>
        p.employeeId === action.employeeId && p.lastReadSequence < action.sequence
          ? { ...p, lastReadSequence: action.sequence }
          : p,
      );
      const mine = action.isMe && action.sequence > conversation.lastReadSequence;
      return {
        ...state,
        conversations: {
          ...state.conversations,
          [conversation.id]: {
            ...conversation,
            participants,
            lastReadSequence: mine ? action.sequence : conversation.lastReadSequence,
            unreadCount: mine && action.sequence >= conversation.latestSequence ? 0 : conversation.unreadCount,
          },
        },
      };
    }

    case "typing": {
      const forConversation = { ...(state.typing[action.conversationId] ?? {}) };
      if (action.isTyping) {
        forConversation[action.employeeId] = {
          displayName: action.displayName,
          expiresAt: action.now + TYPING_TTL_MS,
        };
      } else {
        delete forConversation[action.employeeId];
      }
      return { ...state, typing: { ...state.typing, [action.conversationId]: forConversation } };
    }

    case "typingPrune": {
      let changed = false;
      const typing: ChatState["typing"] = {};
      for (const [conversationId, entries] of Object.entries(state.typing)) {
        const kept: Record<string, TypingEntry> = {};
        for (const [employeeId, entry] of Object.entries(entries)) {
          if (entry.expiresAt > action.now) kept[employeeId] = entry;
          else changed = true;
        }
        typing[conversationId] = kept;
      }
      return changed ? { ...state, typing } : state;
    }

    default:
      return state;
  }
}
