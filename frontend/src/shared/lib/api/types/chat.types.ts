// Mirrors A.Square.InternalSystem.Chat (ChatContracts.cs), verified against the live Host: enums are STRINGS on the wire.
// Docs: docs/internal-system/phase-3/CHAT_AUDIT.md

export const CHAT_CONVERSATION_TYPES = ["Direct", "Group"] as const;
export type ChatConversationType = (typeof CHAT_CONVERSATION_TYPES)[number];

export const CHAT_MEMBERSHIP_ROLES = [
  "Owner",
  "Administrator",
  "Member",
] as const;
export type ChatMembershipRole = (typeof CHAT_MEMBERSHIP_ROLES)[number];

export interface ChatNotificationPreference {
  desktopNotificationsEnabled: boolean;
  rowVersion: string | null;
}

export interface ChatParticipantRef {
  employeeId: string;
}

export interface ChatConversationParticipant {
  employeeId: string;
  displayName: string;
  membershipRole: ChatMembershipRole;
  /** That member's own read cursor: everything up to this sequence has been seen by them. */
  lastReadSequence: number;
  /** Everything up to this sequence has reached that member's device ("Delivered"). Reading also counts. */
  lastDeliveredSequence: number;
  /**
   * How I should see this person: in a group, their shared group nickname; in a direct chat, the private nickname I gave
   * them. null when there is none. It never replaces their real name in the account.
   */
  nickname: string | null;
  /** The person's account is deactivated (they stay in their chats; show a mark next to their name). */
  isDeactivated: boolean;
}

/** Name, type and size of an attachment. Every attachment on a message is Clean (only Clean uploads can be attached). */
export interface ChatAttachment {
  attachmentId: string;
  originalName: string;
  contentType: string;
  sizeBytes: number;
}

/** A reaction is a single emoji (older servers also used the names like, love, haha, wow, sad and angry). */
export type ChatReactionType = string;

/** The old named reactions and the emoji they stand for. */
export const LEGACY_CHAT_REACTIONS: Readonly<Record<string, string>> = {
  like: "👍",
  love: "❤️",
  haha: "😂",
  wow: "😮",
  sad: "😢",
  angry: "😡",
};

/** An old reaction name becomes its emoji; anything else is returned unchanged. */
export const normalizeChatReaction = (reaction: string): string =>
  LEGACY_CHAT_REACTIONS[reaction] ?? reaction;

/** How many people reacted with `reaction`, and who (so a client can highlight its own). */
export interface ChatReactionSummary {
  reaction: ChatReactionType;
  count: number;
  employeeIds: string[];
}

/** The `chatReaction` hub push: a message's complete current reaction summary. */
export interface ChatReactionsChanged {
  conversationId: string;
  messageId: string;
  reactions: ChatReactionSummary[];
}

/**
 * The message a reply quotes, resolved by the server when the reply is read (never stored). A deleted original has
 * `isDeleted` and no text. A reader who joined after the original was sent gets a redacted stub: `isRedacted`, and no
 * sender, text or attachment information.
 */
export interface ChatReplyTo {
  messageId: string;
  senderEmployeeId: string | null;
  senderDisplayName: string | null;
  /** First ~200 characters of the original; null for attachment-only, deleted and redacted originals. */
  bodyPreview: string | null;
  hasAttachments: boolean;
  isDeleted: boolean;
  isRedacted: boolean;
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
  reactions: ChatReactionSummary[];
  /** The quoted message when this is a reply, otherwise null. */
  replyTo: ChatReplyTo | null;
  /** Set while the message is pinned; a pin is shared by everyone in the conversation. */
  pinnedAt: string | null;
  pinnedByEmployeeId: string | null;
  /** Employee ids @mentioned in this message (each was an active member of the conversation when it was sent). */
  mentionedEmployeeIds: string[];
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
  /** My own "mark as unread" flag. It is display-only: `lastReadSequence` is never rewound. */
  isMarkedUnread: boolean;
  /** What a badge should show: `unreadCount > 0 || isMarkedUnread`. */
  isUnread: boolean;
  /** Groups only: the optional description. */
  description: string | null;
  /** Groups only: set while the group has a custom picture; changes whenever it does (use it to bust caches). */
  pictureUpdatedAt: string | null;
  /** My own mute flag for this conversation. */
  isMuted: boolean;
}

/** A group I share with the other person of a direct chat. */
export interface ChatMutualGroup {
  id: string;
  title: string | null;
  pictureUpdatedAt: string | null;
  memberCount: number;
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

/** The `chatUnread` hub push: sent only to my own devices when my "mark as unread" flag is set or cleared. */
export interface ChatUnreadChanged {
  conversationId: string;
  employeeId: string;
  isMarkedUnread: boolean;
}

/** The ephemeral hub push (`chatPresence`): someone who shares a chat with me came online or went offline. */
export interface ChatPresenceEvent {
  employeeId: string;
  isOnline: boolean;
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
  /** Quote an earlier message of the SAME conversation. The server rejects anything else (`ASQ-CHAT-REPLY-TARGID`). */
  replyToMessageId?: string | null;
  /** @mentions: each must be an active member of the conversation. The server drops a self-mention silently. */
  mentionedEmployeeIds?: string[] | null;
}

export interface ChatCreateGroupInput {
  title: string;
  memberEmployeeIds: string[];
  /** Optional. */
  description?: string | null;
}

export interface ChatAttachmentUploadInput {
  file: File;
  conversationId: string;
}

export interface ChatAttachmentDownload {
  blob: Blob;
  contentType: string;
}
