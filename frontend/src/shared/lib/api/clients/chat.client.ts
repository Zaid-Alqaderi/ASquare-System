import { API_PATHS } from "../api.config";
import { requestInternalBlob, requestInternalJson } from "../client/api.client";
import {
  parseChatAttachment,
  parseChatConversation,
  parseChatConversationList,
  parseChatMessage,
  parseChatMessageList,
  parseStaffPage,
} from "../parsers/chat.parse";
import type {
  ChatAttachmentDownload,
  ChatAttachmentUploadInput,
  ChatCreateGroupInput,
  ChatMembershipRole,
  ChatMessagePageQuery,
  ChatSendInput,
  StaffSearchQuery,
} from "../types/chat.types";

const jsonBody = (body: unknown) => JSON.stringify(body);

/** Media types the chat upload accepts (ChatAttachmentContentPolicy). Anything else is refused by the server (400). */
const CHAT_CONTENT_TYPES: Readonly<Record<string, string>> = {
  ".pdf": "application/pdf",
  ".zip": "application/zip",
  ".doc": "application/msword",
  ".docx": "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
  ".xlsx": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  ".pptx": "application/vnd.openxmlformats-officedocument.presentationml.presentation",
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
  const byExtension = dot < 0 ? undefined : CHAT_CONTENT_TYPES[file.name.slice(dot).toLowerCase()];
  return byExtension ?? "application/octet-stream";
}

/** A user-facing reason the file cannot be sent, or null when it looks acceptable. */
export function validateChatAttachment(file: File): string | null {
  if (file.size === 0) return "That file is empty.";
  if (file.size > CHAT_ATTACHMENT_MAX_BYTES) return "That file is too large. The limit is 25 MB.";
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
  if (query.beforeSequence != null) params.set("beforeSequence", String(query.beforeSequence));
  if (query.afterSequence != null) params.set("afterSequence", String(query.afterSequence));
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
  conversations: {
    list: async (includeArchived = false, signal?: AbortSignal) =>
      parseChatConversationList(
        await requestInternalJson(conversationsPath(includeArchived), { signal }),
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
            initialMembers: input.memberEmployeeIds.map((employeeId) => ({ employeeId })),
          }),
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
  },

  messages: {
    /** Newest first by default and with `beforeSequence`; ascending with `afterSequence`. */
    list: async (conversationId: string, query: ChatMessagePageQuery = {}, signal?: AbortSignal) =>
      parseChatMessageList(
        await requestInternalJson(messagesPath(conversationId, query), { signal }),
      ),
    send: async (conversationId: string, input: ChatSendInput, signal?: AbortSignal) =>
      parseChatMessage(
        await requestInternalJson(API_PATHS.chat.messages(conversationId), {
          method: "POST",
          body: jsonBody({
            clientMessageId: input.clientMessageId,
            body: input.body,
            attachmentIds: input.attachmentIds,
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
        await requestInternalJson(API_PATHS.chat.message(conversationId, messageId), {
          method: "PUT",
          body: jsonBody({ body: input.body, expectedVersion: input.expectedVersion }),
          signal,
        }),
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
    /** Monotonic read cursor: send the highest sequence you have shown. */
    markRead: (conversationId: string, sequence: number, signal?: AbortSignal) =>
      put(API_PATHS.chat.read(conversationId), { sequence }, signal),
  },

  members: {
    /** Groups only; Owner or Administrator. */
    add: (conversationId: string, employeeId: string, signal?: AbortSignal) =>
      post(API_PATHS.chat.members(conversationId), { member: { employeeId } }, signal),
    remove: async (conversationId: string, employeeId: string, signal?: AbortSignal) => {
      await requestInternalJson(API_PATHS.chat.member(conversationId, employeeId), {
        method: "DELETE",
        signal,
      });
    },
    /** Owner only; the Owner's own role cannot be changed. */
    setRole: (
      conversationId: string,
      employeeId: string,
      role: Exclude<ChatMembershipRole, "Owner">,
      signal?: AbortSignal,
    ) => put(API_PATHS.chat.memberRole(conversationId, employeeId), { role }, signal),
    /** Owner only; the previous owner becomes Administrator. */
    transferOwnership: (conversationId: string, newOwnerEmployeeId: string, signal?: AbortSignal) =>
      post(API_PATHS.chat.ownership(conversationId), { newOwner: { employeeId: newOwnerEmployeeId } }, signal),
  },

  attachments: {
    /**
     * The request body is the raw file: `Content-Type` is the media type and the name travels in `X-ASQ-File-Name`.
     * The response only comes back after the inline malware scan, and only a Clean file returns 201.
     */
    upload: async (input: ChatAttachmentUploadInput, signal?: AbortSignal) =>
      parseChatAttachment(
        await requestInternalJson(API_PATHS.chat.attachments(input.conversationId), {
          method: "POST",
          body: input.file,
          headers: {
            "Content-Type": chatContentTypeFor(input.file),
            "X-ASQ-File-Name": encodeAttachmentName(input.file.name),
          },
          signal,
        }),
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
      if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
      const qs = params.toString();
      return parseStaffPage(
        await requestInternalJson(qs ? `${API_PATHS.staff.directory}?${qs}` : API_PATHS.staff.directory, { signal }),
      );
    },
  },
} as const;

/** HTTP header values must be Latin-1; the server decodes the header as-is, so non-ASCII names are percent-encoded. */
function encodeAttachmentName(name: string): string {
  // eslint-disable-next-line no-control-regex
  return /^[\x20-\x7e]*$/.test(name) ? name : encodeURIComponent(name);
}
