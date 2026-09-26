import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import { CHAT_CONVERSATION_TYPES, CHAT_MEMBERSHIP_ROLES } from "../types/chat.types";
import type {
  ChatAttachment,
  ChatConversation,
  ChatConversationParticipant,
  ChatLastMessage,
  ChatMessage,
  ChatRealtimeEvent,
  ChatTypingEvent,
  StaffPage,
} from "../types/chat.types";
import { parseNullable, requireObject, requireOneOf } from "./parse.helpers";

/** `sender` arrives as `{ employeeId, isValid }`. */
function parseSenderId(value: unknown): string {
  return requireGuid(requireObject(value, "sender").employeeId, "sender.employeeId");
}

export function parseChatAttachment(value: unknown): ChatAttachment {
  const record = requireObject(value, "Chat attachment");
  return {
    attachmentId: requireGuid(record.attachmentId, "attachment.attachmentId"),
    originalName: requireString(record.originalName, "attachment.originalName"),
    // The upload response calls it `validatedContentType`; the summary on a message calls it `contentType`.
    contentType: requireString(record.contentType ?? record.validatedContentType, "attachment.contentType"),
    sizeBytes: requireNumber(record.sizeBytes, "attachment.sizeBytes"),
  };
}

export function parseChatMessage(value: unknown): ChatMessage {
  const record = requireObject(value, "Chat message");
  return {
    id: requireGuid(record.id, "id"),
    conversationId: requireGuid(record.conversationId, "conversationId"),
    sequence: requireNumber(record.sequence, "sequence"),
    senderEmployeeId: parseSenderId(record.sender),
    senderDisplayName: requireString(record.senderDisplayName, "senderDisplayName"),
    body: requireNullableString(record.body, "body"),
    createdAt: requireString(record.createdAt, "createdAt"),
    editedAt: requireNullableString(record.editedAt, "editedAt"),
    deletedAt: requireNullableString(record.deletedAt, "deletedAt"),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    // `attachments` is the rich list; a server without it (older build) still sends ids, shown as unnamed files.
    attachments: Array.isArray(record.attachments)
      ? record.attachments.map(parseChatAttachment)
      : requireArray(record.attachmentIds ?? [], "attachmentIds").map((id) => ({
          attachmentId: requireGuid(id, "attachmentIds[]"),
          originalName: "Attachment",
          contentType: "application/octet-stream",
          sizeBytes: 0,
        })),
  };
}

function parseLastMessage(value: unknown): ChatLastMessage {
  const record = requireObject(value, "Chat last message");
  return {
    id: requireGuid(record.id, "lastMessage.id"),
    sequence: requireNumber(record.sequence, "lastMessage.sequence"),
    senderEmployeeId: parseSenderId(record.sender),
    senderDisplayName: requireString(record.senderDisplayName, "lastMessage.senderDisplayName"),
    body: requireNullableString(record.body, "lastMessage.body"),
    createdAt: requireString(record.createdAt, "lastMessage.createdAt"),
    editedAt: requireNullableString(record.editedAt, "lastMessage.editedAt"),
    deletedAt: requireNullableString(record.deletedAt, "lastMessage.deletedAt"),
    attachmentCount: requireArray(record.attachmentIds ?? [], "lastMessage.attachmentIds").length,
  };
}

function parseParticipant(value: unknown): ChatConversationParticipant {
  const record = requireObject(value, "Chat participant");
  return {
    employeeId: requireGuid(record.employeeId, "participant.employeeId"),
    displayName: requireString(record.displayName, "participant.displayName"),
    membershipRole: requireOneOf(record.membershipRole, CHAT_MEMBERSHIP_ROLES, "participant.membershipRole"),
    lastReadSequence: typeof record.lastReadSequence === "number" ? record.lastReadSequence : 0,
  };
}

export function parseChatConversation(value: unknown): ChatConversation {
  const record = requireObject(value, "Chat conversation");
  return {
    id: requireGuid(record.id, "id"),
    type: requireOneOf(record.type, CHAT_CONVERSATION_TYPES, "type"),
    title: requireNullableString(record.title, "title"),
    membershipRole: requireOneOf(record.membershipRole, CHAT_MEMBERSHIP_ROLES, "membershipRole"),
    lastReadSequence: requireNumber(record.lastReadSequence, "lastReadSequence"),
    latestSequence: requireNumber(record.latestSequence, "latestSequence"),
    unreadCount: requireNumber(record.unreadCount, "unreadCount"),
    lastMessage: parseNullable(record.lastMessage, parseLastMessage),
    participants: requireArray(record.participants, "participants").map(parseParticipant),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
  };
}

export function parseChatConversationList(payload: unknown): ChatConversation[] {
  return requireArray(payload, "conversations").map(parseChatConversation);
}

export function parseChatMessageList(payload: unknown): ChatMessage[] {
  return requireArray(payload, "messages").map(parseChatMessage);
}

export function parseChatRealtimeEvent(value: unknown): ChatRealtimeEvent {
  const record = requireObject(value, "Chat event");
  return {
    conversationId: requireGuid(record.conversationId, "conversationId"),
    eventType: requireString(record.eventType, "eventType"),
    sequence: requireNumber(record.sequence, "sequence"),
    message: parseNullable(record.message, parseChatMessage),
    actorEmployeeId: requireGuid(record.actorEmployeeId, "actorEmployeeId"),
    occurredAt: requireString(record.occurredAt, "occurredAt"),
  };
}

export function parseChatTypingEvent(value: unknown): ChatTypingEvent {
  const record = requireObject(value, "Chat typing event");
  return {
    conversationId: requireGuid(record.conversationId, "conversationId"),
    employeeId: requireGuid(record.employeeId, "employeeId"),
    displayName: requireString(record.displayName, "displayName"),
    isTyping: requireBoolean(record.isTyping, "isTyping"),
    occurredAt: requireString(record.occurredAt, "occurredAt"),
  };
}

export function parseStaffPage(payload: unknown): StaffPage {
  const record = requireObject(payload, "Staff page");
  return {
    items: requireArray(record.items, "items").map((item) => {
      const row = requireObject(item, "Staff member");
      return {
        employeeId: requireGuid(row.employeeId, "employeeId"),
        displayName: requireString(row.displayName, "displayName"),
      };
    }),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
    totalPages: requireNumber(record.totalPages, "totalPages"),
  };
}
