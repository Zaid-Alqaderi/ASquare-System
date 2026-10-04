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
import { useChatUnreadStore } from "@/shared/stores/chat-unread.store";
import { useChatSearchStore } from "@/shared/stores/chat-search.store";
import type {
  ChatAttachment,
  ChatConversation,
  ChatMessage,
  ChatReactionType,
  ChatRealtimeEvent,
} from "@/shared/lib/api";
import { ChatConnection } from "../lib/chat-connection";
import { notifyNewMessage } from "../lib/desktop-notifications";
import {
  conversationTitle,
  lastMessageFrom,
  previewText,
  replyRefFrom,
} from "../lib/chat-format";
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
  /**
   * Loads older pages until a specific message is present (or history runs out). For a pinned message older than
   * what is currently loaded, so "go to message" works regardless of what is already on screen. Returns whether it
   * ended up loaded.
   */
  ensureMessageLoaded: (
    conversationId: string,
    messageId: string,
    sequence: number,
  ) => Promise<boolean>;
  reloadThread: (conversationId: string) => Promise<void>;
  /** `replyTo` quotes that message (it must belong to `conversationId`); `mentionedEmployeeIds` go on the message
   * carrying the body, i.e. only the first part when multiple attachments split into several messages. */
  send: (
    conversationId: string,
    body: string | null,
    attachments: ChatAttachment[],
    replyTo?: ChatMessage | null,
    mentionedEmployeeIds?: string[],
  ) => void;
  /** Makes the composer of that message's conversation reply to it. */
  startReply: (message: ChatMessage) => void;
  cancelReply: (conversationId: string) => void;
  retry: (conversationId: string, clientMessageId: string) => void;
  discard: (conversationId: string, clientMessageId: string) => void;
  edit: (
    conversationId: string,
    message: ChatMessage,
    body: string,
  ) => Promise<ActionResult>;
  remove: (
    conversationId: string,
    message: ChatMessage,
  ) => Promise<ActionResult>;
  /** "Delete for me": hides the message from my view only. */
  hideForMe: (
    conversationId: string,
    message: ChatMessage,
  ) => Promise<ActionResult>;
  /** Pins or unpins the message for everyone in the conversation. */
  setPinned: (
    conversationId: string,
    message: ChatMessage,
    pinned: boolean,
  ) => Promise<ActionResult>;
  /** Toggles: reacting with the type you already chose clears it; another type replaces it. */
  react: (
    conversationId: string,
    message: ChatMessage,
    reaction: ChatReactionType,
  ) => Promise<ActionResult>;
  markRead: (conversationId: string, sequence: number) => void;
  setTyping: (conversationId: string, isTyping: boolean) => void;
  createDirect: (employeeId: string) => Promise<ActionResult>;
  createGroup: (
    title: string,
    memberEmployeeIds: string[],
    description?: string,
  ) => Promise<ActionResult>;
  /** Groups: rename and set or clear the description (Owner or Administrator). */
  updateGroupDetails: (
    conversationId: string,
    title: string,
    description: string,
  ) => Promise<ActionResult>;
  /** Groups: set or replace the picture (Owner or Administrator). */
  setGroupPicture: (
    conversationId: string,
    file: File,
  ) => Promise<ActionResult>;
  removeGroupPicture: (conversationId: string) => Promise<ActionResult>;
  /** Direct: my private nickname for the other person. Group: that member's shared nickname. Blank clears it. */
  setNickname: (
    conversationId: string,
    employeeId: string,
    nickname: string,
  ) => Promise<ActionResult>;
  /** My own mute flag for the conversation. */
  setMuted: (conversationId: string, muted: boolean) => Promise<ActionResult>;
  addMember: (
    conversationId: string,
    employeeId: string,
  ) => Promise<ActionResult>;
  removeMember: (
    conversationId: string,
    employeeId: string,
  ) => Promise<ActionResult>;
  setRole: (
    conversationId: string,
    employeeId: string,
    role: "Administrator" | "Member",
  ) => Promise<ActionResult>;
  transferOwnership: (
    conversationId: string,
    employeeId: string,
  ) => Promise<ActionResult>;
  leave: (conversationId: string) => Promise<ActionResult>;
  setArchived: (
    conversationId: string,
    archived: boolean,
  ) => Promise<ActionResult>;
  /** Flags the conversation as unread for me only (the read cursor is untouched). Closes it if it is open. */
  markUnread: (conversationId: string) => Promise<ActionResult>;
  /** Hides the conversation and clears its history for me only. I stay a member; a new message brings it back. */
  deleteForMe: (conversationId: string) => Promise<ActionResult>;
  uploadAttachment: (
    conversationId: string,
    file: File,
  ) => Promise<
    { ok: true; attachment: ChatAttachment } | { ok: false; message: string }
  >;
  /** Object URL of an attachment's bytes (cached), for image previews and downloads. */
  attachmentUrl: (
    conversationId: string,
    attachmentId: string,
  ) => Promise<string>;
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
  // The tail of each conversation's send queue (attemptSend never rejects, so the chain never breaks).
  const sendQueue = useRef(new Map<string, Promise<void>>());
  const myEmployeeId = useMyEmployeeId(myIdRef);

  const connectionRef = useRef<ChatConnection | null>(null);
  const listTimer = useRef<number | null>(null);
  const readSent = useRef<Map<string, number>>(new Map());
  /** Ignores a late "marked unread" push after we already cleared the flag (mark-unread / mark-read race). */
  const ignoreMarkedUnreadUntil = useRef<Map<string, number>>(new Map());
  const urlCache = useRef<Map<string, Promise<string>>>(new Map());
  const threadInFlight = useRef<Set<string>>(new Set());

  // ---- loading ----------------------------------------------------------------------------------------------------

  const loadConversations = useCallback(async () => {
    try {
      // Always ask for archived ones too: archiving is a per-person view flag the UI filters on.
      dispatch({
        type: "conversationsLoaded",
        conversations: await api.chat.conversations.list(true),
      });
    } catch (error) {
      dispatch({
        type: "conversationsError",
        message: chatErrorMessage(error, "Conversations could not be loaded."),
      });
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

  const loadThread = useCallback(
    async (conversationId: string, refresh = false) => {
      if (threadInFlight.current.has(conversationId)) return;
      threadInFlight.current.add(conversationId);
      dispatch({ type: "threadLoading", conversationId });
      // Pins are cosmetic: a failure just leaves the bar empty until the next load.
      api.chat.messages
        .listPinned(conversationId)
        .then((messages) =>
          dispatch({ type: "pinnedLoaded", conversationId, messages }),
        )
        .catch(() => undefined);
      try {
        const newestFirst = await api.chat.messages.list(conversationId, {
          limit: PAGE_SIZE,
        });
        dispatch({
          type: "threadLoaded",
          conversationId,
          messages: [...newestFirst].reverse(),
          hasMore: newestFirst.length >= PAGE_SIZE,
          replace: refresh,
        });
      } catch (error) {
        if (error instanceof InternalApiError && error.status === 404) {
          // Not a member any more (removed, or left in another tab): drop it rather than show a broken thread. If it is
          // already gone (we left it ourselves) there is nothing to do, and the existing notice must stay.
          if (stateRef.current.conversations[conversationId]) {
            dispatch({
              type: "conversationRemoved",
              conversationId,
              notice: "You are no longer in that conversation.",
            });
          }
        } else {
          dispatch({
            type: "threadError",
            conversationId,
            message: chatErrorMessage(error, "Messages could not be loaded."),
          });
        }
      } finally {
        threadInFlight.current.delete(conversationId);
      }
    },
    [],
  );

  const loadOlder = useCallback(async (conversationId: string) => {
    const thread = stateRef.current.threads[conversationId];
    if (
      !thread ||
      thread.loadingOlder ||
      !thread.hasMore ||
      thread.messages.length === 0
    )
      return;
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
      dispatch({
        type: "threadError",
        conversationId,
        message: chatErrorMessage(error, "Older messages could not be loaded."),
      });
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
        dispatch({
          type: "messageUpsert",
          message: event.message,
          fromEvent: true,
          myEmployeeId: me,
        });
        if (event.eventType === "message.created" && event.message.senderEmployeeId !== me) {
          const conversation = stateRef.current.conversations[event.conversationId];
          const isOpen =
            document.visibilityState === "visible" && stateRef.current.selectedId === event.conversationId;
          notifyNewMessage({
            conversationId: event.conversationId,
            title: conversation ? conversationTitle(conversation, me) : event.message.senderDisplayName,
            body: previewText(event.message ? lastMessageFrom(event.message) : null, me, conversation?.type === "Group"),
            isCurrentlyOpenAndVisible: isOpen,
          });
        }
        // The server's unread number replaces the local guess.
        scheduleListRefresh(
          event.eventType === "message.created"
            ? 1500
            : LIST_REFRESH_DEBOUNCE_MS,
        );
        if (!stateRef.current.conversations[event.conversationId])
          scheduleListRefresh(150);
      } else if (event.eventType === "delivery.updated") {
        dispatch({
          type: "deliveryUpdated",
          conversationId: event.conversationId,
          employeeId: event.actorEmployeeId,
          sequence: event.sequence,
        });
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
        if (
          selected &&
          selected === event.conversationId &&
          stateRef.current.conversations[selected]
        ) {
          void loadThread(selected, true);
        }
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
      onReaction: (event) =>
        dispatch({
          type: "reactionsUpdated",
          conversationId: event.conversationId,
          messageId: event.messageId,
          reactions: event.reactions,
        }),
      onUnread: (event) => {
        if (event.employeeId !== myIdRef.current) return;
        if (event.isMarkedUnread) {
          const until =
            ignoreMarkedUnreadUntil.current.get(event.conversationId) ?? 0;
          if (Date.now() < until) return;
        } else {
          ignoreMarkedUnreadUntil.current.delete(event.conversationId);
        }
        dispatch({
          type: "unreadChanged",
          conversationId: event.conversationId,
          isMarkedUnread: event.isMarkedUnread,
        });
      },
      onPresence: (event) =>
        dispatch({
          type: "presenceChanged",
          employeeId: event.employeeId,
          isOnline: event.isOnline,
        }),
      onOnlinePeers: (employeeIds) =>
        dispatch({ type: "presenceSnapshot", employeeIds }),
      onStatus: (status) => dispatch({ type: "status", status }),
      onResync: () => void resync(),
    });
    connectionRef.current = connection;
    void loadConversations();
    connection.start();
    const pruneTimer = window.setInterval(
      () => dispatch({ type: "typingPrune", now: Date.now() }),
      1000,
    );
    const urls = urlCache.current;
    return () => {
      connection.stop();
      connectionRef.current = null;
      window.clearInterval(pruneTimer);
      if (listTimer.current !== null) window.clearTimeout(listTimer.current);
      for (const promise of urls.values())
        void promise
          .then((url) => URL.revokeObjectURL(url))
          .catch(() => undefined);
      urls.clear();
    };
  }, [handleEvent, loadConversations, resync]);

  // ---- sending ------------------------------------------------------------------------------------------------------

  const attemptSend = useCallback(
    async (conversationId: string, pending: PendingMessage) => {
      dispatch({
        type: "pendingUpdated",
        conversationId,
        clientMessageId: pending.clientMessageId,
        patch: { status: "sending", error: null },
      });
      try {
        const message = await api.chat.messages.send(conversationId, {
          clientMessageId: pending.clientMessageId,
          body: pending.body,
          attachmentIds: pending.attachments.map((a) => a.attachmentId),
          replyToMessageId: pending.replyTo?.messageId ?? null,
          mentionedEmployeeIds: pending.mentionedEmployeeIds,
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
    },
    [scheduleListRefresh],
  );

  const actions = useMemo<ChatActions>(() => {
    const findMember = (conversationId: string) =>
      stateRef.current.conversations[conversationId];

    const refreshAfter = async (
      result: Promise<unknown>,
    ): Promise<ActionResult> => {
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
        if (conversationId && !stateRef.current.threads[conversationId]?.loaded)
          void loadThread(conversationId);
      },
      setShowArchived: (value) => dispatch({ type: "showArchived", value }),
      dismissNotice: () => dispatch({ type: "notice", message: null }),
      refresh: resync,
      loadOlder,
      ensureMessageLoaded: async (conversationId, messageId, sequence) => {
        let thread = stateRef.current.threads[conversationId];
        let guard = 0;
        const has = () =>
          thread?.messages.some((m) => m.id === messageId) ?? false;
        // Keep paging back while there is more history and the oldest loaded message is still newer than the
        // target, capped so a message that truly is not reachable (deleted, wrong conversation) cannot loop forever.
        while (
          thread &&
          !has() &&
          thread.hasMore &&
          !thread.loadingOlder &&
          (thread.messages[0]?.sequence ?? 0) > sequence &&
          guard < 40
        ) {
          await loadOlder(conversationId);
          thread = stateRef.current.threads[conversationId];
          guard += 1;
        }
        return has();
      },
      reloadThread: (conversationId) => loadThread(conversationId, true),

      send: (
        conversationId,
        body,
        attachments,
        replyTo = null,
        mentionedEmployeeIds = [],
      ) => {
        const quoted =
          replyTo &&
          !replyTo.deletedAt &&
          replyTo.conversationId === conversationId
            ? replyRefFrom(replyTo)
            : null;
        // One attachment per message, so nothing overlaps in the thread: the text (and the reply quote) go with the
        // first file, every other file is its own message. A text-only send is a single message as before.
        const parts: {
          body: string | null;
          attachments: ChatAttachment[];
          replyTo: typeof quoted;
        }[] =
          attachments.length <= 1
            ? [
                {
                  body: body && body.trim() ? body : null,
                  attachments,
                  replyTo: quoted,
                },
              ]
            : attachments.map((attachment, index) => ({
                body: index === 0 && body && body.trim() ? body : null,
                attachments: [attachment],
                replyTo: index === 0 ? quoted : null,
              }));

        for (const [index, part] of parts.entries()) {
          const pending: PendingMessage = {
            clientMessageId: crypto.randomUUID(),
            body: part.body,
            attachments: part.attachments,
            replyTo: part.replyTo,
            mentionedEmployeeIds: index === 0 ? mentionedEmployeeIds : [],
            createdAt: new Date().toISOString(),
            status: "sending",
            error: null,
            retryable: true,
          };
          dispatch({ type: "pendingAdded", conversationId, pending });
          // Sent one after another per conversation, so the messages keep the order the files were attached in.
          const previous =
            sendQueue.current.get(conversationId) ?? Promise.resolve();
          const next = previous.then(() =>
            attemptSend(conversationId, pending),
          );
          sendQueue.current.set(conversationId, next);
        }
        dispatch({ type: "replyCancelled", conversationId });
      },
      startReply: (message) => dispatch({ type: "replyStarted", message }),
      cancelReply: (conversationId) =>
        dispatch({ type: "replyCancelled", conversationId }),
      retry: (conversationId, clientMessageId) => {
        const pending = stateRef.current.threads[conversationId]?.pending.find(
          (p) => p.clientMessageId === clientMessageId,
        );
        // Same clientMessageId on purpose: if the first attempt actually reached the server, it returns that message.
        if (pending) void attemptSend(conversationId, pending);
      },
      discard: (conversationId, clientMessageId) =>
        dispatch({ type: "pendingRemoved", conversationId, clientMessageId }),

      edit: async (conversationId, message, body) => {
        try {
          const updated = await api.chat.messages.edit(
            conversationId,
            message.id,
            {
              body,
              expectedVersion: message.rowVersion,
            },
          );
          dispatch({
            type: "messageUpsert",
            message: updated,
            fromEvent: false,
            myEmployeeId: myIdRef.current,
          });
          return ok;
        } catch (error) {
          if (isStaleMessageError(error)) void loadThread(conversationId, true);
          return fail(error, "The message could not be edited.");
        }
      },
      remove: async (conversationId, message) => {
        try {
          await api.chat.messages.delete(
            conversationId,
            message.id,
            message.rowVersion,
          );
          dispatch({
            type: "messageUpsert",
            message: {
              ...message,
              body: null,
              attachments: [],
              deletedAt: new Date().toISOString(),
            },
            fromEvent: false,
            myEmployeeId: myIdRef.current,
          });
          return ok;
        } catch (error) {
          if (isStaleMessageError(error)) void loadThread(conversationId, true);
          return fail(error, "The message could not be deleted.");
        }
      },

      hideForMe: async (conversationId, message) => {
        try {
          await api.chat.messages.hideForMe(conversationId, message.id);
          dispatch({
            type: "messageHidden",
            conversationId,
            messageId: message.id,
          });
          // The list preview may have been this message.
          void loadConversations();
          return ok;
        } catch (error) {
          return fail(error, "The message could not be deleted for you.");
        }
      },
      setPinned: async (conversationId, message, pinned) => {
        try {
          const updated = pinned
            ? await api.chat.messages.pin(conversationId, message.id)
            : await api.chat.messages.unpin(conversationId, message.id);
          dispatch({
            type: "messageUpsert",
            message: updated,
            fromEvent: false,
            myEmployeeId: myIdRef.current,
          });
          return ok;
        } catch (error) {
          return fail(
            error,
            pinned
              ? "The message could not be pinned."
              : "The message could not be unpinned.",
          );
        }
      },

      react: async (conversationId, message, reaction) => {
        const mine = myIdRef.current;
        const current = message.reactions.find(
          (r) => mine && r.employeeIds.includes(mine),
        )?.reaction;
        try {
          const reactions =
            current === reaction
              ? await api.chat.messages.unreact(conversationId, message.id)
              : await api.chat.messages.react(
                  conversationId,
                  message.id,
                  reaction,
                );
          dispatch({
            type: "reactionsUpdated",
            conversationId,
            messageId: message.id,
            reactions,
          });
          return ok;
        } catch (error) {
          return fail(error, "The reaction could not be saved.");
        }
      },
      markRead: (conversationId, sequence) => {
        const conversation = findMember(conversationId);
        if (!conversation) return;
        const known = Math.max(
          readSent.current.get(conversationId) ?? 0,
          conversation.lastReadSequence ?? 0,
        );
        // Always re-ack at least the known cursor so a "mark as unread" flag can clear even when the list's
        // latestSequence is stale/behind (previously `sequence < known` returned early and the flag stuck forever).
        const target = Math.max(sequence, known);
        if (target === known && !conversation.isMarkedUnread) return;

        readSent.current.set(conversationId, target);
        if (conversation.isMarkedUnread) {
          ignoreMarkedUnreadUntil.current.set(conversationId, Date.now() + 3000);
        }
        dispatch({
          type: "readLocal",
          conversationId,
          sequence: target,
          employeeId: myIdRef.current ?? "",
          isMe: true,
        });
        api.chat.messages.markRead(conversationId, target).catch(() => {
          // e.g. the cursor was ahead of what the server has: forget it and re-read the truth.
          readSent.current.delete(conversationId);
          ignoreMarkedUnreadUntil.current.delete(conversationId);
          scheduleListRefresh(300);
        });
      },
      setTyping: (conversationId, isTyping) =>
        connectionRef.current?.setTyping(conversationId, isTyping),

      createDirect: async (employeeId) => {
        try {
          const conversation: ChatConversation =
            await api.chat.conversations.createDirect(employeeId);
          dispatch({ type: "conversationUpserted", conversation });
          dispatch({ type: "select", conversationId: conversation.id });
          void loadThread(conversation.id);
          return ok;
        } catch (error) {
          return fail(error, "The conversation could not be started.");
        }
      },
      updateGroupDetails: (conversationId, title, description) =>
        refreshAfter(
          api.chat.conversations.updateDetails(conversationId, {
            title,
            description,
          }),
        ),
      setGroupPicture: (conversationId, file) =>
        refreshAfter(api.chat.conversations.setPicture(conversationId, file)),
      removeGroupPicture: (conversationId) =>
        refreshAfter(api.chat.conversations.removePicture(conversationId)),
      setNickname: (conversationId, employeeId, nickname) =>
        refreshAfter(
          api.chat.conversations.setNickname(
            conversationId,
            employeeId,
            nickname,
          ),
        ),
      setMuted: async (conversationId, muted) => {
        const before =
          stateRef.current.conversations[conversationId]?.isMuted ?? false;
        dispatch({ type: "mutedChanged", conversationId, muted });
        try {
          await api.chat.conversations.setMuted(conversationId, muted);
          return ok;
        } catch (error) {
          dispatch({ type: "mutedChanged", conversationId, muted: before });
          return fail(
            error,
            muted
              ? "The conversation could not be muted."
              : "The conversation could not be unmuted.",
          );
        }
      },
      createGroup: async (title, memberEmployeeIds, description) => {
        try {
          const conversation = await api.chat.conversations.createGroup({
            title,
            memberEmployeeIds,
            description,
          });
          dispatch({ type: "conversationUpserted", conversation });
          dispatch({ type: "select", conversationId: conversation.id });
          void loadThread(conversation.id);
          return ok;
        } catch (error) {
          return fail(error, "The group could not be created.");
        }
      },
      addMember: (conversationId, employeeId) =>
        refreshAfter(api.chat.members.add(conversationId, employeeId)),
      removeMember: (conversationId, employeeId) =>
        refreshAfter(api.chat.members.remove(conversationId, employeeId)),
      setRole: (conversationId, employeeId, role) =>
        refreshAfter(
          api.chat.members.setRole(conversationId, employeeId, role),
        ),
      transferOwnership: (conversationId, employeeId) =>
        refreshAfter(
          api.chat.members.transferOwnership(conversationId, employeeId),
        ),
      leave: async (conversationId) => {
        try {
          await api.chat.conversations.leave(conversationId);
          dispatch({
            type: "conversationRemoved",
            conversationId,
            notice: "You left the group.",
          });
          void loadConversations();
          return ok;
        } catch (error) {
          return fail(error, "You could not leave the group.");
        }
      },
      setArchived: (conversationId, archived) =>
        refreshAfter(
          archived
            ? api.chat.conversations.archive(conversationId)
            : api.chat.conversations.unarchive(conversationId),
        ),

      markUnread: async (conversationId) => {
        const conversation = findMember(conversationId);
        if (!conversation) return ok;
        // Optimistic, and undone if the server refuses.
        const wasMarked = conversation.isMarkedUnread;
        ignoreMarkedUnreadUntil.current.delete(conversationId);
        dispatch({
          type: "unreadChanged",
          conversationId,
          isMarkedUnread: true,
        });
        // An open chat would mark itself read again at once, so close it: that is what "unread" means.
        if (stateRef.current.selectedId === conversationId)
          dispatch({ type: "select", conversationId: null });
        try {
          await api.chat.conversations.markUnread(conversationId);
          return ok;
        } catch (error) {
          dispatch({
            type: "unreadChanged",
            conversationId,
            isMarkedUnread: wasMarked,
          });
          return fail(error, "The conversation could not be marked as unread.");
        }
      },
      deleteForMe: async (conversationId) => {
        try {
          await api.chat.conversations.deleteForMe(conversationId);
          dispatch({
            type: "conversationRemoved",
            conversationId,
            notice: "Conversation deleted. A new message will bring it back.",
          });
          void loadConversations();
          return ok;
        } catch (error) {
          if (error instanceof InternalApiError && error.status === 404)
            void loadConversations();
          return fail(error, "The conversation could not be deleted.");
        }
      },

      uploadAttachment: async (conversationId, file) => {
        try {
          return {
            ok: true,
            attachment: await api.chat.attachments.upload({
              conversationId,
              file,
            }),
          };
        } catch (error) {
          return {
            ok: false,
            message: chatErrorMessage(error, "The file could not be uploaded."),
          };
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
  }, [
    attemptSend,
    loadConversations,
    loadOlder,
    loadThread,
    resync,
    scheduleListRefresh,
  ]);

  // Tell senders their messages reached this device ("Delivered"): once per conversation and newest sequence.
  const deliveryAcked = useRef<Record<string, number>>({});
  useEffect(() => {
    if (!myEmployeeId || state.status !== "connected") return;
    for (const c of Object.values(state.conversations)) {
      const me = c.participants.find((p) => p.employeeId === myEmployeeId);
      if (!me || c.latestSequence <= me.lastDeliveredSequence) continue;
      if (c.lastMessage?.senderEmployeeId === myEmployeeId) continue; // my own message needs no receipt from me
      if ((deliveryAcked.current[c.id] ?? 0) >= c.latestSequence) continue;
      deliveryAcked.current[c.id] = c.latestSequence;
      api.chat.conversations
        .markDelivered(c.id, c.latestSequence)
        .then(() =>
          dispatch({
            type: "deliveryUpdated",
            conversationId: c.id,
            employeeId: myEmployeeId,
            sequence: c.latestSequence,
          }),
        )
        .catch(() => {
          // Best-effort: try again the next time this conversation changes.
          delete deliveryAcked.current[c.id];
        });
    }
  }, [state.conversations, state.status, myEmployeeId]);

  // Publish unread conversations for the shell (sidebar dot, notification bell). Muted ones stay quiet.
  // Opening a chat marks it read in the store without removing the row — the bell keeps read items with muted colors.
  const publishUnread = useChatUnreadStore((s) => s.set);
  const clearUnread = useChatUnreadStore((s) => s.clear);
  useEffect(() => {
    publishUnread(
      Object.values(state.conversations)
        .filter((c) => !c.isArchived && !c.isMuted && c.isUnread)
        .map((c) => ({
          conversationId: c.id,
          title: conversationTitle(c, myEmployeeId),
          preview: previewText(c.lastMessage, myEmployeeId, c.type === "Group"),
          // A chat marked unread counts as one, like an unread message.
          unread: Math.max(c.unreadCount, c.isMarkedUnread ? 1 : 0),
          at: c.lastMessage?.createdAt ?? "",
        }))
        .sort((a, b) => b.at.localeCompare(a.at)),
    );
  }, [state.conversations, myEmployeeId, publishUnread]);
  useEffect(() => () => clearUnread(), [clearUnread]);

  // Publish every non-archived conversation for the shell's global Ctrl/Cmd+K search ("jump to chat").
  const publishSearch = useChatSearchStore((s) => s.set);
  useEffect(() => {
    publishSearch(
      Object.values(state.conversations)
        .filter((c) => !c.isArchived)
        .map((c) => ({ conversationId: c.id, title: conversationTitle(c, myEmployeeId) })),
    );
  }, [state.conversations, myEmployeeId, publishSearch]);
  useEffect(() => () => publishSearch([]), [publishSearch]);

  const value = useMemo(
    () => ({ state, myEmployeeId, actions }),
    [state, myEmployeeId, actions],
  );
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
