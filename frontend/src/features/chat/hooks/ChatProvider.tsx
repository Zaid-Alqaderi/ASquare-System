"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useReducer,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { api, InternalApiError } from "@/shared/lib/api";
import type { ChatAttachment, ChatConversation, ChatMessage, ChatRealtimeEvent } from "@/shared/lib/api";
import { ChatConnection } from "../lib/chat-connection";
import {
  chatErrorMessage,
  isRetryableSendError,
  isStaleMessageError,
} from "../lib/chat-errors";
import {
  chatReducer,
  initialChatState,
  type ChatState,
  type PendingMessage,
} from "../lib/chat-state";

const PAGE_SIZE = 50;
const LIST_REFRESH_DEBOUNCE_MS = 700;

export type ActionResult = { ok: true } | { ok: false; message: string };
const ok: ActionResult = { ok: true };
const fail = (error: unknown, fallback?: string): ActionResult => ({
  ok: false,
  message: chatErrorMessage(error, fallback),
});

export interface ChatActions {
  select: (conversationId: string | null) => void;
  setShowArchived: (value: boolean) => void;
  dismissNotice: () => void;
  refresh: () => Promise<void>;
  loadOlder: (conversationId: string) => Promise<void>;
  reloadThread: (conversationId: string) => Promise<void>;
  send: (conversationId: string, body: string | null, attachments: ChatAttachment[]) => void;
  retry: (conversationId: string, clientMessageId: string) => void;
  discard: (conversationId: string, clientMessageId: string) => void;
  edit: (conversationId: string, message: ChatMessage, body: string) => Promise<ActionResult>;
  remove: (conversationId: string, message: ChatMessage) => Promise<ActionResult>;
  markRead: (conversationId: string, sequence: number) => void;
  setTyping: (conversationId: string, isTyping: boolean) => void;
  createDirect: (employeeId: string) => Promise<ActionResult>;
  createGroup: (title: string, memberEmployeeIds: string[]) => Promise<ActionResult>;
  addMember: (conversationId: string, employeeId: string) => Promise<ActionResult>;
  removeMember: (conversationId: string, employeeId: string) => Promise<ActionResult>;
  setRole: (conversationId: string, employeeId: string, role: "Administrator" | "Member") => Promise<ActionResult>;
  transferOwnership: (conversationId: string, employeeId: string) => Promise<ActionResult>;
  leave: (conversationId: string) => Promise<ActionResult>;
  setArchived: (conversationId: string, archived: boolean) => Promise<ActionResult>;
  uploadAttachment: (conversationId: string, file: File) => Promise<{ ok: true; attachment: ChatAttachment } | { ok: false; message: string }>;
  /** Object URL of an attachment's bytes (cached), for image previews and downloads. */
  attachmentUrl: (conversationId: string, attachmentId: string) => Promise<string>;
}

interface ChatContextValue {
  state: ChatState;
  myEmployeeId: string | null;
  actions: ChatActions;
}

const ChatContext = createContext<ChatContextValue | null>(null);

export function useChat(): ChatContextValue {
  const value = useContext(ChatContext);
  if (!value) throw new Error("useChat must be used inside <ChatProvider>.");
  return value;
}

export function ChatProvider({ children }: { children: ReactNode }) {
  const [state, dispatch] = useReducer(chatReducer, initialChatState);
  const stateRef = useRef(state);
  stateRef.current = state;

  const myIdRef = useRef<string | null>(null);
  const myEmployeeId = useMyEmployeeId(myIdRef);

  const connectionRef = useRef<ChatConnection | null>(null);
  const listTimer = useRef<number | null>(null);
  const readSent = useRef<Map<string, number>>(new Map());
  const urlCache = useRef<Map<string, Promise<string>>>(new Map());
  const threadInFlight = useRef<Set<string>>(new Set());

  // ---- loading ----------------------------------------------------------------------------------------------------

  const loadConversations = useCallback(async () => {
    try {
      // Always ask for archived ones too: archiving is a per-person view flag the UI filters on.
      dispatch({ type: "conversationsLoaded", conversations: await api.chat.conversations.list(true) });
    } catch (error) {
      dispatch({ type: "conversationsError", message: chatErrorMessage(error, "Conversations could not be loaded.") });
    }
  }, []);

  const scheduleListRefresh = useCallback(
    (delay = LIST_REFRESH_DEBOUNCE_MS) => {
      if (listTimer.current !== null) window.clearTimeout(listTimer.current);
      listTimer.current = window.setTimeout(() => {
        listTimer.current = null;
        void loadConversations();
      }, delay);
    },
    [loadConversations],
  );

  const loadThread = useCallback(async (conversationId: string, refresh = false) => {
    if (threadInFlight.current.has(conversationId)) return;
    threadInFlight.current.add(conversationId);
    dispatch({ type: "threadLoading", conversationId });
    try {
      const newestFirst = await api.chat.messages.list(conversationId, { limit: PAGE_SIZE });
      dispatch({
        type: "threadLoaded",
        conversationId,
        messages: [...newestFirst].reverse(),
        hasMore: newestFirst.length >= PAGE_SIZE,
        replace: refresh,
      });
    } catch (error) {
      if (error instanceof InternalApiError && error.status === 404) {
        // Not a member any more (removed, or left in another tab): drop it rather than show a broken thread.
        dispatch({ type: "conversationRemoved", conversationId, notice: "You are no longer in that conversation." });
      } else {
        dispatch({ type: "threadError", conversationId, message: chatErrorMessage(error, "Messages could not be loaded.") });
      }
    } finally {
      threadInFlight.current.delete(conversationId);
    }
  }, []);

  const loadOlder = useCallback(async (conversationId: string) => {
    const thread = stateRef.current.threads[conversationId];
    if (!thread || thread.loadingOlder || !thread.hasMore || thread.messages.length === 0) return;
    dispatch({ type: "threadLoading", conversationId, older: true });
    try {
      const page = await api.chat.messages.list(conversationId, {
        beforeSequence: thread.messages[0].sequence,
        limit: PAGE_SIZE,
      });
      dispatch({
        type: "threadOlderLoaded",
        conversationId,
        messages: [...page].reverse(),
        hasMore: page.length >= PAGE_SIZE,
      });
    } catch (error) {
      dispatch({ type: "threadError", conversationId, message: chatErrorMessage(error, "Older messages could not be loaded.") });
    }
  }, []);

  const resync = useCallback(async () => {
    await loadConversations();
    const selected = stateRef.current.selectedId;
    if (selected) await loadThread(selected, true);
  }, [loadConversations, loadThread]);

  // ---- realtime -----------------------------------------------------------------------------------------------------

  const handleEvent = useCallback(
    (event: ChatRealtimeEvent) => {
      const me = myIdRef.current;
      if (event.eventType.startsWith("message.") && event.message) {
        dispatch({ type: "messageUpsert", message: event.message, fromEvent: true, myEmployeeId: me });
        // The server's unread number replaces the local guess.
        scheduleListRefresh(event.eventType === "message.created" ? 1500 : LIST_REFRESH_DEBOUNCE_MS);
        if (!stateRef.current.conversations[event.conversationId]) scheduleListRefresh(150);
      } else if (event.eventType === "read.updated") {
        dispatch({
          type: "readLocal",
          conversationId: event.conversationId,
          sequence: event.sequence,
          employeeId: event.actorEmployeeId,
          isMe: event.actorEmployeeId === me,
        });
      } else {
        // conversation.membershipChanged and anything unknown: refetch who is where.
        scheduleListRefresh(150);
        const selected = stateRef.current.selectedId;
        if (selected && selected === event.conversationId) void loadThread(selected, true);
      }
    },
    [loadThread, scheduleListRefresh],
  );

  useEffect(() => {
    const connection = new ChatConnection({
      onEvent: handleEvent,
      onTyping: (event) => {
        if (event.employeeId === myIdRef.current) return;
        dispatch({
          type: "typing",
          conversationId: event.conversationId,
          employeeId: event.employeeId,
          displayName: event.displayName,
          isTyping: event.isTyping,
          now: Date.now(),
        });
      },
      onStatus: (status) => dispatch({ type: "status", status }),
      onResync: () => void resync(),
    });
    connectionRef.current = connection;
    void loadConversations();
    connection.start();
    const pruneTimer = window.setInterval(() => dispatch({ type: "typingPrune", now: Date.now() }), 1000);
    const urls = urlCache.current;
    return () => {
      connection.stop();
      connectionRef.current = null;
      window.clearInterval(pruneTimer);
      if (listTimer.current !== null) window.clearTimeout(listTimer.current);
      for (const promise of urls.values()) void promise.then((url) => URL.revokeObjectURL(url)).catch(() => undefined);
      urls.clear();
    };
  }, [handleEvent, loadConversations, resync]);

  // ---- sending ------------------------------------------------------------------------------------------------------

  const attemptSend = useCallback(async (conversationId: string, pending: PendingMessage) => {
    dispatch({ type: "pendingUpdated", conversationId, clientMessageId: pending.clientMessageId, patch: { status: "sending", error: null } });
    try {
      const message = await api.chat.messages.send(conversationId, {
        clientMessageId: pending.clientMessageId,
        body: pending.body,
        attachmentIds: pending.attachments.map((a) => a.attachmentId),
      });
      dispatch({
        type: "messageConfirmed",
        conversationId,
        clientMessageId: pending.clientMessageId,
        message,
        myEmployeeId: myIdRef.current,
      });
      scheduleListRefresh(1500);
    } catch (error) {
      dispatch({
        type: "pendingUpdated",
        conversationId,
        clientMessageId: pending.clientMessageId,
        patch: {
          status: "failed",
          error: chatErrorMessage(error, "The message could not be sent."),
          retryable: isRetryableSendError(error),
        },
      });
    }
  }, [scheduleListRefresh]);

  const actions = useMemo<ChatActions>(() => {
    const findMember = (conversationId: string) => stateRef.current.conversations[conversationId];

    const refreshAfter = async (result: Promise<unknown>): Promise<ActionResult> => {
      try {
        await result;
        await loadConversations();
        return ok;
      } catch (error) {
        void loadConversations();
        return fail(error);
      }
    };

    return {
      select: (conversationId) => {
        dispatch({ type: "select", conversationId });
        if (conversationId && !stateRef.current.threads[conversationId]?.loaded) void loadThread(conversationId);
      },
      setShowArchived: (value) => dispatch({ type: "showArchived", value }),
      dismissNotice: () => dispatch({ type: "notice", message: null }),
      refresh: resync,
      loadOlder,
      reloadThread: (conversationId) => loadThread(conversationId, true),

      send: (conversationId, body, attachments) => {
        const pending: PendingMessage = {
          clientMessageId: crypto.randomUUID(),
          body: body && body.trim() ? body : null,
          attachments,
          createdAt: new Date().toISOString(),
          status: "sending",
          error: null,
          retryable: true,
        };
        dispatch({ type: "pendingAdded", conversationId, pending });
        void attemptSend(conversationId, pending);
      },
      retry: (conversationId, clientMessageId) => {
        const pending = stateRef.current.threads[conversationId]?.pending.find((p) => p.clientMessageId === clientMessageId);
        // Same clientMessageId on purpose: if the first attempt actually reached the server, it returns that message.
        if (pending) void attemptSend(conversationId, pending);
      },
      discard: (conversationId, clientMessageId) =>
        dispatch({ type: "pendingRemoved", conversationId, clientMessageId }),

      edit: async (conversationId, message, body) => {
        try {
          const updated = await api.chat.messages.edit(conversationId, message.id, {
            body,
            expectedVersion: message.rowVersion,
          });
          dispatch({ type: "messageUpsert", message: updated, fromEvent: false, myEmployeeId: myIdRef.current });
          return ok;
        } catch (error) {
          if (isStaleMessageError(error)) void loadThread(conversationId, true);
          return fail(error, "The message could not be edited.");
        }
      },
      remove: async (conversationId, message) => {
        try {
          await api.chat.messages.delete(conversationId, message.id, message.rowVersion);
          dispatch({
            type: "messageUpsert",
            message: { ...message, body: null, attachments: [], deletedAt: new Date().toISOString() },
            fromEvent: false,
            myEmployeeId: myIdRef.current,
          });
          return ok;
        } catch (error) {
          if (isStaleMessageError(error)) void loadThread(conversationId, true);
          return fail(error, "The message could not be deleted.");
        }
      },

      markRead: (conversationId, sequence) => {
        const conversation = findMember(conversationId);
        const known = Math.max(readSent.current.get(conversationId) ?? 0, conversation?.lastReadSequence ?? 0);
        if (!conversation || sequence <= known) return;
        readSent.current.set(conversationId, sequence);
        dispatch({ type: "readLocal", conversationId, sequence, employeeId: myIdRef.current ?? "", isMe: true });
        api.chat.messages.markRead(conversationId, sequence).catch(() => {
          // e.g. the cursor was ahead of what the server has: forget it and re-read the truth.
          readSent.current.delete(conversationId);
          scheduleListRefresh(300);
        });
      },
      setTyping: (conversationId, isTyping) => connectionRef.current?.setTyping(conversationId, isTyping),

      createDirect: async (employeeId) => {
        try {
          const conversation: ChatConversation = await api.chat.conversations.createDirect(employeeId);
          dispatch({ type: "conversationUpserted", conversation });
          dispatch({ type: "select", conversationId: conversation.id });
          void loadThread(conversation.id);
          return ok;
        } catch (error) {
          return fail(error, "The conversation could not be started.");
        }
      },
      createGroup: async (title, memberEmployeeIds) => {
        try {
          const conversation = await api.chat.conversations.createGroup({ title, memberEmployeeIds });
          dispatch({ type: "conversationUpserted", conversation });
          dispatch({ type: "select", conversationId: conversation.id });
          void loadThread(conversation.id);
          return ok;
        } catch (error) {
          return fail(error, "The group could not be created.");
        }
      },
      addMember: (conversationId, employeeId) => refreshAfter(api.chat.members.add(conversationId, employeeId)),
      removeMember: (conversationId, employeeId) => refreshAfter(api.chat.members.remove(conversationId, employeeId)),
      setRole: (conversationId, employeeId, role) =>
        refreshAfter(api.chat.members.setRole(conversationId, employeeId, role)),
      transferOwnership: (conversationId, employeeId) =>
        refreshAfter(api.chat.members.transferOwnership(conversationId, employeeId)),
      leave: async (conversationId) => {
        try {
          await api.chat.conversations.leave(conversationId);
          dispatch({ type: "conversationRemoved", conversationId, notice: "You left the group." });
          void loadConversations();
          return ok;
        } catch (error) {
          return fail(error, "You could not leave the group.");
        }
      },
      setArchived: (conversationId, archived) =>
        refreshAfter(
          archived ? api.chat.conversations.archive(conversationId) : api.chat.conversations.unarchive(conversationId),
        ),

      uploadAttachment: async (conversationId, file) => {
        try {
          return { ok: true, attachment: await api.chat.attachments.upload({ conversationId, file }) };
        } catch (error) {
          return { ok: false, message: chatErrorMessage(error, "The file could not be uploaded.") };
        }
      },
      attachmentUrl: (conversationId, attachmentId) => {
        const cache = urlCache.current;
        let promise = cache.get(attachmentId);
        if (!promise) {
          promise = api.chat.attachments
            .download(conversationId, attachmentId)
            .then(({ blob }) => URL.createObjectURL(blob));
          promise.catch(() => cache.delete(attachmentId));
          cache.set(attachmentId, promise);
        }
        return promise;
      },
    };
  }, [attemptSend, loadConversations, loadOlder, loadThread, resync, scheduleListRefresh]);

  const value = useMemo(() => ({ state, myEmployeeId, actions }), [state, myEmployeeId, actions]);
  return <ChatContext.Provider value={value}>{children}</ChatContext.Provider>;
}

/** The caller's employee id (from GET /api/v1/me), mirrored into a ref for use inside stable callbacks. */
function useMyEmployeeId(ref: { current: string | null }) {
  const [id, setId] = useState<string | null>(null);
  useEffect(() => {
    const controller = new AbortController();
    api.session
      .me(controller.signal)
      .then((me) => {
        ref.current = me.employeeId;
        setId(me.employeeId);
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [ref]);
  return id;
}
