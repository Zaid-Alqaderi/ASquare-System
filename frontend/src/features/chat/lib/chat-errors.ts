import { InternalApiError, describeApiError } from "@/shared/lib/api";

/** Server error codes (`title` of the problem response) -> text a person can act on. */
const MESSAGES: Record<string, string> = {
  "ASQ-CHAT-INVALID-MESSAGE":
    "A message needs some text (up to 4,000 characters) or an attachment.",
  "ASQ-CHAT-INVALID-CLIENT-ID":
    "The message could not be sent. Please try again.",
  "ASQ-CHAT-INVALID-ATTACHMENT": "That file type is not allowed in chat.",
  "ASQ-CHAT-ATTACHMENT-CONTENT-MISMATCH":
    "The file's contents do not match its type, so it was not uploaded.",
  "ASQ-CHAT-ATTACHMENT-REJECTED":
    "The malware scan flagged this file, so it was not uploaded.",
  "ASQ-CHAT-ATTACHMENT-TOO-LARGE":
    "That file is too large. The limit is 25 MB.",
  "ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE":
    "The file scanner is unavailable, so nothing was uploaded. Try again in a few minutes.",
  "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE":
    "Attachments are unavailable right now. Try again in a few minutes.",
  "ASQ-CHAT-ATTACHMENT-NOT-READY": "That attachment is not available.",
  "ASQ-CHAT-PAYLOAD-TOO-LARGE": "That is too large to send.",
  "ASQ-CHAT-DEADLINE-EXCEEDED": "That took too long. Please try again.",
  "ASQ-CHAT-RATE-LIMITED":
    "You are sending too fast. Wait a moment and try again.",
  "ASQ-CHAT-STALE-MESSAGE":
    "This message changed in the meantime. It has been refreshed; try again.",
  "ASQ-CHAT-INVALID-REACTION":
    "That reaction isn't supported by the server yet. Try one of the usual ones.",
  "ASQ-CHAT-MESSAGE-DELETED":
    "That message was deleted, so it can no longer be pinned.",
  "ASQ-CHAT-INVALID-PIN": "That message could not be pinned.",
  "ASQ-CHAT-MESSAGE-AUTHOR-ONLY": "Only the author can change this message.",
  "ASQ-CHAT-EDIT-WINDOW-EXPIRED":
    "Messages can only be edited for 15 minutes after they are sent.",
  "ASQ-CHAT-DELETE-WINDOW-EXPIRED":
    "Messages can only be deleted for 15 minutes after they are sent.",
  "ASQ-CHAT-READ-CURSOR-AHEAD": "That message is not available yet.",
  "ASQ-CHAT-GROUP-MINIMUM-MEMBERS": "A group needs at least two members.",
  "ASQ-CHAT-INVALID-GROUP": "Give the group a name (up to 160 characters).",
  "ASQ-CHAT-REPLY-TARGID":
    "The message you replied to is no longer available. Send it without the reply, or pick another message.",
  "ASQ-CHAT-INVALID-UNREAD": "That conversation could not be marked as unread.",
  "ASQ-CHAT-INVALID-DELETE-CHAT": "That conversation could not be deleted.",
  "ASQ-CHAT-INVALID-DIRECT": "You cannot start a conversation with yourself.",
  "ASQ-CHAT-MEMBER-ALREADY-ACTIVE": "That person is already in the group.",
  "ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN":
    "Only the group's owner or an administrator can add or remove members.",
  "ASQ-CHAT-ROLE-MANAGEMENT-FORBIDDEN":
    "Only the group's owner can change roles.",
  "ASQ-CHAT-OWNER-ROLE-IMMUTABLE":
    "The owner's role cannot be changed. Transfer ownership instead.",
  "ASQ-CHAT-OWNER-TRANSFER-REQUIRED":
    "The owner has to transfer ownership before leaving or being removed.",
  "ASQ-CHAT-DIRECT-IMMUTABLE":
    "Direct conversations cannot be changed or left.",
  "ASQ-CHAT-NOT-FOUND": "That conversation or person is no longer available.",
  "ASQ-CHAT-PERSISTENCE-UNAVAILABLE": "Chat is not enabled on this server.",
  "ASQ-STAFF-DIRECTORY-UNAVAILABLE": "Chat is not enabled on this server.",
  "ASQ-STAFF-DIRECTORY-INVALID-QUERY": "That search is not valid.",
  "ASQ-CHAT-RETRY": "The server was busy. Please try again.",
};

export function chatErrorMessage(
  error: unknown,
  fallback = "Something went wrong.",
): string {
  if (error instanceof InternalApiError) {
    if (error.status === 429) {
      const wait = error.retryAfterSeconds;
      return wait && wait > 1
        ? `You are sending too fast. Try again in ${wait} seconds.`
        : MESSAGES["ASQ-CHAT-RATE-LIMITED"];
    }
    if (error.status === 408) return MESSAGES["ASQ-CHAT-DEADLINE-EXCEEDED"];
    if (error.status === 413) return MESSAGES["ASQ-CHAT-PAYLOAD-TOO-LARGE"];
    if (error.title && MESSAGES[error.title]) return MESSAGES[error.title];
    if (error.status === 404) return MESSAGES["ASQ-CHAT-NOT-FOUND"];
    if (error.status === 0)
      return "Could not reach the server. Check your connection.";
  }
  return describeApiError(error, fallback);
}

export const isStaleMessageError = (error: unknown) =>
  error instanceof InternalApiError && error.title === "ASQ-CHAT-STALE-MESSAGE";

export const isRateLimited = (error: unknown) =>
  error instanceof InternalApiError && error.status === 429;

/** True when retrying the SAME send later can succeed (network, rate limit, timeout, busy server). */
export function isRetryableSendError(error: unknown): boolean {
  if (!(error instanceof InternalApiError)) return false;
  return (
    error.status === 0 ||
    error.status === 408 ||
    error.status === 429 ||
    error.status === 503 ||
    error.title === "ASQ-CHAT-RETRY"
  );
}
