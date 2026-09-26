// Mirrors A.Square.InternalSystem.Chat (ChatContracts.cs), verified against the live Host: enums are STRINGS on the wire.
// Docs: docs/internal-system/phase-3/CHAT_AUDIT.md

export const CHAT_CONVERSATION_TYPES = ["Direct", "Group"] as const;
export type ChatConversationType = (typeof CHAT_CONVERSATION_TYPES)[number];

export const CHAT_MEMBERSHIP_ROLES = ["Owner", "Administrator", "Member"] as const;
export type ChatMembershipRole = (typeof CHAT_MEMBERSHIP_ROLES)[number];

export interface ChatParticipantRef {
  employeeId: string;
}

export interface ChatConversationParticipant {
  employeeId: string;
  displayName: string;
  membershipRole: ChatMembershipRole;
  /** That member's own read cursor: everything up to this sequence has been seen by them. */
  lastReadSequence: number;
}

/** Name, type and size of an attachment. Every attachment on a message is Clean (only Clean uploads can be attached). */
export interface ChatAttachment {
  attachmentId: string;
  originalName: string;
  contentType: string;
  sizeBytes: number;
}

export interface ChatMessage {
  id: string;
  conversationId: string;
  /** Per-conversation, increasing. */
  sequence: number;
  senderEmployeeId: string;
  senderDisplayName: string;
  /** null for attachment-only messages and for deleted messages. */
  body: string | null;
  createdAt: string;
  editedAt: string | null;
  deletedAt: string | null;
  /** Concurrency token: send it back as `expectedVersion` on edit and delete. */
  rowVersion: string;
  attachments: ChatAttachment[];
}

export interface ChatLastMessage {
  id: string;
  sequence: number;
  senderEmployeeId: string;
  senderDisplayName: string;
  body: string | null;
  createdAt: string;
  editedAt: string | null;
  deletedAt: string | null;
  attachmentCount: number;
}

export interface ChatConversation {
  id: string;
  type: ChatConversationType;
  /** null for direct conversations: name them after the other participant. */
  title: string | null;
  /** The caller's own role. */
  membershipRole: ChatMembershipRole;
  lastReadSequence: number;
  latestSequence: number;
  unreadCount: number;
  lastMessage: ChatLastMessage | null;
  participants: ChatConversationParticipant[];
  isArchived: boolean;
}

export type ChatEventType =
  | "message.created"
  | "message.updated"
  | "message.deleted"
  | "read.updated"
  | "conversation.membershipChanged";

/** The single hub push (`chatEvent`). Live delivery is best-effort; REST is the source of truth. */
export interface ChatRealtimeEvent {
  conversationId: string;
  eventType: ChatEventType | string;
  sequence: number;
  message: ChatMessage | null;
  actorEmployeeId: string;
  occurredAt: string;
}

/** The ephemeral hub push (`chatTyping`): never stored or replayed. */
export interface ChatTypingEvent {
  conversationId: string;
  employeeId: string;
  displayName: string;
  isTyping: boolean;
  occurredAt: string;
}

export interface StaffMember {
  employeeId: string;
  displayName: string;
}

export interface StaffPage {
  items: StaffMember[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface StaffSearchQuery {
  search?: string | null;
  page?: number;
  pageSize?: number;
}

export interface ChatMessagePageQuery {
  /** Older than this sequence (newest first). Mutually exclusive with `afterSequence`. */
  beforeSequence?: number | null;
  /** Newer than this sequence (ascending). */
  afterSequence?: number | null;
  /** 1-100, default 50. */
  limit?: number;
}

export interface ChatSendInput {
  /** UUID v4. Reuse the SAME id when retrying: the server then returns the original message instead of a duplicate. */
  clientMessageId: string;
  body: string | null;
  attachmentIds: string[];
}

export interface ChatCreateGroupInput {
  title: string;
  memberEmployeeIds: string[];
}

export interface ChatAttachmentUploadInput {
  file: File;
  conversationId: string;
}

export interface ChatAttachmentDownload {
  blob: Blob;
  contentType: string;
}
