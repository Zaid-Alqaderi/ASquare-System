import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  CHAT_CONVERSATION_TYPES,
  CHAT_MEMBERSHIP_ROLES,
  normalizeChatReaction,
} from "../types/chat.types";
import type {
  ChatAttachment,
  ChatNotificationPreference,
  ChatConversation,
  ChatConversationParticipant,
  ChatLastMessage,
  ChatMessage,
  ChatReactionsChanged,
  ChatReactionSummary,
  ChatRealtimeEvent,
  ChatReplyTo,
  ChatMutualGroup,
  ChatPresenceEvent,
  ChatTypingEvent,
  ChatUnreadChanged,
  StaffPage,
} from "../types/chat.types";
import { parseNullable, requireObject, requireOneOf } from "./parse.helpers";

export function parseChatNotificationPreference(value: unknown): ChatNotificationPreference {
  const record = requireObject(value, "Chat notification preference");
  return {
    desktopNotificationsEnabled: requireBoolean(record.desktopNotificationsEnabled, "desktopNotificationsEnabled"),
    rowVersion: requireNullableGuid(record.rowVersion, "rowVersion"),
  };
}

/** `sender` arrives as `{ employeeId, isValid }`. */
function parseSenderId(value: unknown): string {
  return requireGuid(
    requireObject(value, "sender").employeeId,
    "sender.employeeId",
  );
}

export function parseChatAttachment(value: unknown): ChatAttachment {
  const record = requireObject(value, "Chat attachment");
  return {
    attachmentId: requireGuid(record.attachmentId, "attachment.attachmentId"),
    originalName: requireString(record.originalName, "attachment.originalName"),
    // The upload response calls it `validatedContentType`; the summary on a message calls it `contentType`.
    contentType: requireString(
      record.contentType ?? record.validatedContentType,
      "attachment.contentType",
    ),
    sizeBytes: requireNumber(record.sizeBytes, "attachment.sizeBytes"),
  };
}

export function parseReactionSummaries(value: unknown): ChatReactionSummary[] {
  if (!Array.isArray(value)) return [];
  // An old named reaction and the same emoji chosen today are one reaction: merge them (people are never counted twice).
  const merged = new Map<string, ChatReactionSummary>();
  for (const item of value) {
    const record = requireObject(item, "Reaction");
    const reaction = normalizeChatReaction(
      requireString(record.reaction, "reaction.reaction"),
    );
    const employeeIds = requireArray(
      record.employeeIds ?? [],
      "reaction.employeeIds",
    ).map((id) => requireGuid(id, "reaction.employeeIds[]"));
    const existing = merged.get(reaction);
    if (!existing) {
      merged.set(reaction, {
        reaction,
        count: requireNumber(record.count, "reaction.count"),
        employeeIds,
      });
      continue;
    }
    const ids = new Set([...existing.employeeIds, ...employeeIds]);
    existing.employeeIds = [...ids];
    existing.count = ids.size;
  }
  return [...merged.values()];
}

export function parseReactionsChanged(value: unknown): ChatReactionsChanged {
  const record = requireObject(value, "Chat reaction event");
  return {
    conversationId: requireGuid(record.conversationId, "conversationId"),
    messageId: requireGuid(record.messageId, "messageId"),
    reactions: parseReactionSummaries(record.reactions),
  };
}

/** `sender` of a quote is null in a redacted stub, so it cannot go through `parseSenderId`. */
function parseReplyTo(value: unknown): ChatReplyTo {
  const record = requireObject(value, "Reply");
  const sender = record.sender == null ? null : parseSenderId(record.sender);
  return {
    messageId: requireGuid(record.messageId, "replyTo.messageId"),
    senderEmployeeId: sender,
    senderDisplayName: requireNullableString(
      record.senderDisplayName ?? null,
      "replyTo.senderDisplayName",
    ),
    bodyPreview: requireNullableString(
      record.bodyPreview ?? null,
      "replyTo.bodyPreview",
    ),
    hasAttachments: record.hasAttachments === true,
    isDeleted: record.isDeleted === true,
    isRedacted: record.isRedacted === true,
  };
}

export function parseChatMessage(value: unknown): ChatMessage {
  const record = requireObject(value, "Chat message");
  return {
    id: requireGuid(record.id, "id"),
    conversationId: requireGuid(record.conversationId, "conversationId"),
    sequence: requireNumber(record.sequence, "sequence"),
    senderEmployeeId: parseSenderId(record.sender),
    senderDisplayName: requireString(
      record.senderDisplayName,
      "senderDisplayName",
    ),
    body: requireNullableString(record.body, "body"),
    createdAt: requireString(record.createdAt, "createdAt"),
    editedAt: requireNullableString(record.editedAt, "editedAt"),
    deletedAt: requireNullableString(record.deletedAt, "deletedAt"),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    reactions: parseReactionSummaries(record.reactions),
    // Absent on servers without reply support, and on messages that are not replies.
    replyTo: record.replyTo == null ? null : parseReplyTo(record.replyTo),
    // Absent on servers without pin support.
    pinnedAt: requireNullableString(record.pinnedAt ?? null, "pinnedAt"),
    pinnedByEmployeeId:
      record.pinnedByEmployeeId == null
        ? null
        : requireGuid(record.pinnedByEmployeeId, "pinnedByEmployeeId"),
    mentionedEmployeeIds: Array.isArray(record.mentionedEmployeeIds)
      ? record.mentionedEmployeeIds.map((id) => requireGuid(id, "mentionedEmployeeIds[]"))
      : [],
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
    senderDisplayName: requireString(
      record.senderDisplayName,
      "lastMessage.senderDisplayName",
    ),
    body: requireNullableString(record.body, "lastMessage.body"),
    createdAt: requireString(record.createdAt, "lastMessage.createdAt"),
    editedAt: requireNullableString(record.editedAt, "lastMessage.editedAt"),
    deletedAt: requireNullableString(record.deletedAt, "lastMessage.deletedAt"),
    attachmentCount: requireArray(
      record.attachmentIds ?? [],
      "lastMessage.attachmentIds",
    ).length,
  };
}

function parseParticipant(value: unknown): ChatConversationParticipant {
  const record = requireObject(value, "Chat participant");
  return {
    employeeId: requireGuid(record.employeeId, "participant.employeeId"),
    displayName: requireString(record.displayName, "participant.displayName"),
    membershipRole: requireOneOf(
      record.membershipRole,
      CHAT_MEMBERSHIP_ROLES,
      "participant.membershipRole",
    ),
    lastReadSequence:
      typeof record.lastReadSequence === "number" ? record.lastReadSequence : 0,
    lastDeliveredSequence:
      typeof record.lastDeliveredSequence === "number"
        ? record.lastDeliveredSequence
        : 0,
    nickname:
      typeof record.nickname === "string" && record.nickname.trim()
        ? record.nickname
        : null,
    isDeactivated: record.isDeactivated === true,
  };
}

export function parseChatConversation(value: unknown): ChatConversation {
  const record = requireObject(value, "Chat conversation");
  const unreadCount = requireNumber(record.unreadCount, "unreadCount");
  return {
    id: requireGuid(record.id, "id"),
    type: requireOneOf(record.type, CHAT_CONVERSATION_TYPES, "type"),
    title: requireNullableString(record.title, "title"),
    membershipRole: requireOneOf(
      record.membershipRole,
      CHAT_MEMBERSHIP_ROLES,
      "membershipRole",
    ),
    lastReadSequence: requireNumber(
      record.lastReadSequence,
      "lastReadSequence",
    ),
    latestSequence: requireNumber(record.latestSequence, "latestSequence"),
    unreadCount,
    lastMessage: parseNullable(record.lastMessage, parseLastMessage),
    participants: requireArray(record.participants, "participants").map(
      parseParticipant,
    ),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
    // Both are additive: a server without mark-as-unread omits them, which reads as "not flagged".
    isMarkedUnread: record.isMarkedUnread === true,
    isUnread:
      typeof record.isUnread === "boolean" ? record.isUnread : unreadCount > 0,
    // Additive, like the flags above: a server without conversation settings omits them.
    description:
      typeof record.description === "string" && record.description.trim()
        ? record.description
        : null,
    pictureUpdatedAt:
      typeof record.pictureUpdatedAt === "string"
        ? record.pictureUpdatedAt
        : null,
    isMuted: record.isMuted === true,
  };
}

export function parseMutualGroups(payload: unknown): ChatMutualGroup[] {
  return requireArray(payload, "mutualGroups").map((value) => {
    const record = requireObject(value, "Mutual group");
    return {
      id: requireGuid(record.id, "mutualGroup.id"),
      title: requireNullableString(record.title ?? null, "mutualGroup.title"),
      pictureUpdatedAt:
        typeof record.pictureUpdatedAt === "string"
          ? record.pictureUpdatedAt
          : null,
      memberCount: requireNumber(record.memberCount, "mutualGroup.memberCount"),
    };
  });
}

export function parseChatConversationList(
  payload: unknown,
): ChatConversation[] {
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

export function parseUnreadChanged(value: unknown): ChatUnreadChanged {
  const record = requireObject(value, "Chat unread event");
  return {
    conversationId: requireGuid(record.conversationId, "conversationId"),
    employeeId: requireGuid(record.employeeId, "employeeId"),
    isMarkedUnread: requireBoolean(record.isMarkedUnread, "isMarkedUnread"),
  };
}

export function parsePresenceEvent(value: unknown): ChatPresenceEvent {
  const record = requireObject(value, "Chat presence event");
  return {
    employeeId: requireGuid(record.employeeId, "employeeId"),
    isOnline: requireBoolean(record.isOnline, "isOnline"),
    occurredAt: requireString(record.occurredAt, "occurredAt"),
  };
}

/** Result of the hub's `GetOnlinePeers`: the employee ids of my chat partners who are online right now. */
export function parseOnlinePeers(value: unknown): string[] {
  if (!Array.isArray(value)) throw new Error("Online peers must be an array.");
  return value.map((id) => requireGuid(id, "employeeId"));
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
