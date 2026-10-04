import { API_PATHS } from "../api.config";
import { requestInternalBlob, requestInternalJson } from "../client/api.client";
import { InternalApiError } from "../errors/api.errors";
import {
  parseChatAttachment,
  parseChatConversation,
  parseChatConversationList,
  parseChatMessage,
  parseChatMessageList,
  parseChatNotificationPreference,
  parseMutualGroups,
  parseReactionSummaries,
  parseStaffPage,
} from "../parsers/chat.parse";
import type {
  ChatAttachmentDownload,
  ChatAttachmentUploadInput,
  ChatCreateGroupInput,
  ChatMembershipRole,
  ChatMessagePageQuery,
  ChatReactionType,
  ChatSendInput,
  StaffSearchQuery,
} from "../types/chat.types";

const jsonBody = (body: unknown) => JSON.stringify(body);

/** Media types the chat upload accepts (ChatAttachmentContentPolicy). Anything else is refused by the server (400). */
const CHAT_CONTENT_TYPES: Readonly<Record<string, string>> = {
  ".pdf": "application/pdf",
  ".zip": "application/zip",
  ".doc": "application/msword",
  ".docx":
    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
  ".xlsx": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  ".pptx":
    "application/vnd.openxmlformats-officedocument.presentationml.presentation",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".gif": "image/gif",
  ".webp": "image/webp",
  ".txt": "text/plain",
  ".csv": "text/csv",
};

export const CHAT_ATTACHMENT_MAX_BYTES = 25 * 1024 * 1024;
export const CHAT_MESSAGE_MAX_LENGTH = 4000;
/** The author may edit or delete a message for this long after sending (ChatMessageRules.EditDeleteWindow). */
export const CHAT_EDIT_WINDOW_MS = 15 * 60 * 1000;
export const CHAT_ATTACHMENT_ACCEPT = Object.keys(CHAT_CONTENT_TYPES).join(",");

/**
 * The declared type must be one the server allows AND match the file's leading bytes. A browser's `File.type` comes from
 * the OS registry and is often empty or off (`.csv` -> `application/vnd.ms-excel`), so trust the extension first.
 */
export function chatContentTypeFor(file: File): string {
  const dot = file.name.lastIndexOf(".");
  const byExtension =
    dot < 0
      ? undefined
      : CHAT_CONTENT_TYPES[file.name.slice(dot).toLowerCase()];
  return byExtension ?? "application/octet-stream";
}

/** A user-facing reason the file cannot be sent, or null when it looks acceptable. */
export function validateChatAttachment(file: File): string | null {
  if (file.size === 0) return "That file is empty.";
  if (file.size > CHAT_ATTACHMENT_MAX_BYTES)
    return "That file is too large. The limit is 25 MB.";
  if (file.name.length > 255) return "That file name is too long.";
  return null;
}

function conversationsPath(includeArchived: boolean) {
  return includeArchived
    ? `${API_PATHS.chat.conversations}?includeArchived=true`
    : API_PATHS.chat.conversations;
}

function messagesPath(conversationId: string, query: ChatMessagePageQuery) {
  const params = new URLSearchParams();
  if (query.beforeSequence != null)
    params.set("beforeSequence", String(query.beforeSequence));
  if (query.afterSequence != null)
    params.set("afterSequence", String(query.afterSequence));
  if (query.limit != null) params.set("limit", String(query.limit));
  const qs = params.toString();
  const base = API_PATHS.chat.messages(conversationId);
  return qs ? `${base}?${qs}` : base;
}

async function put(path: string, body?: unknown, signal?: AbortSignal) {
  await requestInternalJson(path, {
    method: "PUT",
    body: body === undefined ? undefined : jsonBody(body),
    signal,
  });
}

async function post(path: string, body?: unknown, signal?: AbortSignal) {
  await requestInternalJson(path, {
    method: "POST",
    body: body === undefined ? undefined : jsonBody(body),
    signal,
  });
}

export const chatApi = {
  notificationPreference: {
    get: async (signal?: AbortSignal) =>
      parseChatNotificationPreference(
        await requestInternalJson(API_PATHS.chat.notificationPreference, { signal }),
      ),
    update: async (
      desktopNotificationsEnabled: boolean,
      rowVersion: string | null,
      signal?: AbortSignal,
    ) =>
      parseChatNotificationPreference(
        await requestInternalJson(API_PATHS.chat.notificationPreference, {
          method: "PUT",
          body: jsonBody({ desktopNotificationsEnabled, rowVersion }),
          signal,
        }),
      ),
  },

  conversations: {
    list: async (includeArchived = false, signal?: AbortSignal) =>
      parseChatConversationList(
        await requestInternalJson(conversationsPath(includeArchived), {
          signal,
        }),
      ),
    /** Find-or-create: an existing direct conversation with this person is returned (and unarchived for you). */
    createDirect: async (employeeId: string, signal?: AbortSignal) =>
      parseChatConversation(
        await requestInternalJson(API_PATHS.chat.directConversations, {
          method: "POST",
          body: jsonBody({ otherParticipant: { employeeId } }),
          signal,
        }),
      ),
    createGroup: async (input: ChatCreateGroupInput, signal?: AbortSignal) =>
      parseChatConversation(
        await requestInternalJson(API_PATHS.chat.groupConversations, {
          method: "POST",
          body: jsonBody({
            title: input.title.trim(),
            initialMembers: input.memberEmployeeIds.map((employeeId) => ({
              employeeId,
            })),
            ...(input.description?.trim()
              ? { description: input.description.trim() }
              : {}),
          }),
          signal,
        }),
      ),
    /** Renames a group and sets or clears (blank) its description. Owner or Administrator. */
    updateDetails: (
      conversationId: string,
      input: { title: string; description: string },
      signal?: AbortSignal,
    ) =>
      put(
        API_PATHS.chat.groupDetails(conversationId),
        {
          title: input.title.trim(),
          description: input.description.trim() || null,
        },
        signal,
      ),
    /** Sets or replaces the group picture (PNG, JPEG or WebP, up to 2 MB). Owner or Administrator. */
    setPicture: async (
      conversationId: string,
      file: File,
      signal?: AbortSignal,
    ) => {
      await requestInternalJson(API_PATHS.chat.groupPicture(conversationId), {
        method: "PUT",
        body: file,
        headers: { "Content-Type": file.type || "application/octet-stream" },
        signal,
      });
    },
    removePicture: async (conversationId: string, signal?: AbortSignal) => {
      await requestInternalJson(API_PATHS.chat.groupPicture(conversationId), {
        method: "DELETE",
        signal,
      });
    },
    /** The group picture bytes, or null when there is none (404). */
    picture: async (
      conversationId: string,
      signal?: AbortSignal,
    ): Promise<Blob | null> => {
      try {
        return (
          await requestInternalBlob(
            API_PATHS.chat.groupPicture(conversationId),
            { signal },
          )
        ).blob;
      } catch (error) {
        if (error instanceof InternalApiError && error.status === 404)
          return null;
        throw error;
      }
    },
    /** Direct: my private nickname for the other person. Group: the member's shared nickname. Blank clears it. */
    setNickname: (
      conversationId: string,
      employeeId: string,
      nickname: string,
      signal?: AbortSignal,
    ) =>
      put(
        API_PATHS.chat.memberNickname(conversationId, employeeId),
        { nickname: nickname.trim() || null },
        signal,
      ),
    /** My own mute flag (idempotent). */
    setMuted: async (
      conversationId: string,
      muted: boolean,
      signal?: AbortSignal,
    ) => {
      await requestInternalJson(API_PATHS.chat.mute(conversationId), {
        method: muted ? "PUT" : "DELETE",
        signal,
      });
    },
    /** Tells the sender's side "delivered" up to this sequence (monotonic). */
    markDelivered: (
      conversationId: string,
      sequence: number,
      signal?: AbortSignal,
    ) => put(API_PATHS.chat.delivered(conversationId), { sequence }, signal),
    mutualGroups: async (conversationId: string, signal?: AbortSignal) =>
      parseMutualGroups(
        await requestInternalJson(API_PATHS.chat.mutualGroups(conversationId), {
          signal,
        }),
      ),
    /** Personal view flag: hides the conversation for you only. */
    archive: (conversationId: string, signal?: AbortSignal) =>
      put(API_PATHS.chat.archive(conversationId), undefined, signal),
    unarchive: (conversationId: string, signal?: AbortSignal) =>
      put(API_PATHS.chat.unarchive(conversationId), undefined, signal),
    leave: (conversationId: string, signal?: AbortSignal) =>
      post(API_PATHS.chat.leave(conversationId), undefined, signal),
    /** Display-only flag for me (the read cursor is not touched); idempotent. Clears when I next read the chat. */
    markUnread: (conversationId: string, signal?: AbortSignal) =>
      put(API_PATHS.chat.markUnread(conversationId), undefined, signal),
    /**
     * "Delete chat from me": hides it and clears its history for me only. I stay a member, and a new message brings the
     * conversation back (with the cleared history still cleared). Idempotent; `leave` is still how you exit a group.
     */
    deleteForMe: async (conversationId: string, signal?: AbortSignal) => {
      await requestInternalJson(API_PATHS.chat.deleteForMe(conversationId), {
        method: "DELETE",
        signal,
      });
    },
  },

  messages: {
    /** Newest first by default and with `beforeSequence`; ascending with `afterSequence`. */
    list: async (
      conversationId: string,
      query: ChatMessagePageQuery = {},
      signal?: AbortSignal,
    ) =>
      parseChatMessageList(
        await requestInternalJson(messagesPath(conversationId, query), {
          signal,
        }),
      ),
    send: async (
      conversationId: string,
      input: ChatSendInput,
      signal?: AbortSignal,
    ) =>
      parseChatMessage(
        await requestInternalJson(API_PATHS.chat.messages(conversationId), {
          method: "POST",
          body: jsonBody({
            clientMessageId: input.clientMessageId,
            body: input.body,
            attachmentIds: input.attachmentIds,
            ...(input.replyToMessageId
              ? { replyToMessageId: input.replyToMessageId }
              : {}),
            ...(input.mentionedEmployeeIds?.length
              ? { mentionedEmployeeIds: input.mentionedEmployeeIds }
              : {}),
          }),
          signal,
        }),
      ),
    /** Author only, within 15 minutes; `expectedVersion` is the message's rowVersion (409 when stale). */
    edit: async (
      conversationId: string,
      messageId: string,
      input: { body: string; expectedVersion: string },
      signal?: AbortSignal,
    ) =>
      parseChatMessage(
        await requestInternalJson(
          API_PATHS.chat.message(conversationId, messageId),
          {
            method: "PUT",
            body: jsonBody({
              body: input.body,
              expectedVersion: input.expectedVersion,
            }),
            signal,
          },
        ),
      ),
    delete: async (
      conversationId: string,
      messageId: string,
      expectedVersion: string,
      signal?: AbortSignal,
    ) => {
      await requestInternalJson(
        `${API_PATHS.chat.message(conversationId, messageId)}?expectedVersion=${encodeURIComponent(expectedVersion)}`,
        { method: "DELETE", signal },
      );
    },
    /** Every message currently pinned in the conversation (newest pin first). */
    listPinned: async (conversationId: string, signal?: AbortSignal) =>
      parseChatMessageList(
        await requestInternalJson(
          API_PATHS.chat.pinnedMessages(conversationId),
          { signal },
        ),
      ),
    /** Pins the message for everyone in the conversation (idempotent); returns the updated message. */
    pin: async (
      conversationId: string,
      messageId: string,
      signal?: AbortSignal,
    ) =>
      parseChatMessage(
        await requestInternalJson(
          API_PATHS.chat.messagePin(conversationId, messageId),
          { method: "PUT", signal },
        ),
      ),
    unpin: async (
      conversationId: string,
      messageId: string,
      signal?: AbortSignal,
    ) =>
      parseChatMessage(
        await requestInternalJson(
          API_PATHS.chat.messagePin(conversationId, messageId),
          { method: "DELETE", signal },
        ),
      ),
    /** "Delete for me": hides the message from my view only (idempotent). */
    hideForMe: async (
      conversationId: string,
      messageId: string,
      signal?: AbortSignal,
    ) => {
      await requestInternalJson(
        API_PATHS.chat.messageHideForMe(conversationId, messageId),
        { method: "DELETE", signal },
      );
    },
    /** Sets (or replaces) my one reaction to a message; returns the message's current reaction summary. */
    react: async (
      conversationId: string,
      messageId: string,
      reaction: ChatReactionType,
      signal?: AbortSignal,
    ) =>
      parseReactionSummaries(
        await requestInternalJson(
          `${API_PATHS.chat.message(conversationId, messageId)}/reaction`,
          {
            method: "PUT",
            body: jsonBody({ reaction }),
            signal,
          },
        ),
      ),
    /** Clears my reaction (idempotent); returns the current summary. */
    unreact: async (
      conversationId: string,
      messageId: string,
      signal?: AbortSignal,
    ) =>
      parseReactionSummaries(
        await requestInternalJson(
          `${API_PATHS.chat.message(conversationId, messageId)}/reaction`,
          {
            method: "DELETE",
            signal,
          },
        ),
      ),
    /** Monotonic read cursor: send the highest sequence you have shown. */
    markRead: (
      conversationId: string,
      sequence: number,
      signal?: AbortSignal,
    ) => put(API_PATHS.chat.read(conversationId), { sequence }, signal),
  },

  members: {
    /** Groups only; Owner or Administrator. */
    add: (conversationId: string, employeeId: string, signal?: AbortSignal) =>
      post(
        API_PATHS.chat.members(conversationId),
        { member: { employeeId } },
        signal,
      ),
    remove: async (
      conversationId: string,
      employeeId: string,
      signal?: AbortSignal,
    ) => {
      await requestInternalJson(
        API_PATHS.chat.member(conversationId, employeeId),
        {
          method: "DELETE",
          signal,
        },
      );
    },
    /** Owner only; the Owner's own role cannot be changed. */
    setRole: (
      conversationId: string,
      employeeId: string,
      role: Exclude<ChatMembershipRole, "Owner">,
      signal?: AbortSignal,
    ) =>
      put(
        API_PATHS.chat.memberRole(conversationId, employeeId),
        { role },
        signal,
      ),
    /** Owner only; the previous owner becomes Administrator. */
    transferOwnership: (
      conversationId: string,
      newOwnerEmployeeId: string,
      signal?: AbortSignal,
    ) =>
      post(
        API_PATHS.chat.ownership(conversationId),
        { newOwner: { employeeId: newOwnerEmployeeId } },
        signal,
      ),
  },

  attachments: {
    /**
     * The request body is the raw file: `Content-Type` is the media type and the name travels in `X-ASQ-File-Name`.
     * The response only comes back after the inline malware scan, and only a Clean file returns 201.
     */
    upload: async (input: ChatAttachmentUploadInput, signal?: AbortSignal) =>
      parseChatAttachment(
        await requestInternalJson(
          API_PATHS.chat.attachments(input.conversationId),
          {
            method: "POST",
            body: input.file,
            headers: {
              "Content-Type": chatContentTypeFor(input.file),
              "X-ASQ-File-Name": encodeAttachmentName(input.file.name),
            },
            signal,
          },
        ),
      ),
    download: async (
      conversationId: string,
      attachmentId: string,
      signal?: AbortSignal,
    ): Promise<ChatAttachmentDownload> => {
      const { blob, headers } = await requestInternalBlob(
        API_PATHS.chat.attachment(conversationId, attachmentId),
        { signal },
      );
      return { blob, contentType: headers.get("content-type") ?? blob.type };
    },
  },

  staff: {
    /** Active employees, by display-name substring. Includes the caller: filter yourself out of pickers. */
    search: async (query: StaffSearchQuery = {}, signal?: AbortSignal) => {
      const params = new URLSearchParams();
      if (query.search?.trim()) params.set("search", query.search.trim());
      if (query.page != null) params.set("page", String(query.page));
      if (query.pageSize != null)
        params.set("pageSize", String(query.pageSize));
      const qs = params.toString();
      return parseStaffPage(
        await requestInternalJson(
          qs ? `${API_PATHS.staff.directory}?${qs}` : API_PATHS.staff.directory,
          { signal },
        ),
      );
    },
  },
} as const;

/** HTTP header values must be Latin-1; the server decodes the header as-is, so non-ASCII names are percent-encoded. */
function encodeAttachmentName(name: string): string {
  // eslint-disable-next-line no-control-regex
  return /^[\x20-\x7e]*$/.test(name) ? name : encodeURIComponent(name);
}
