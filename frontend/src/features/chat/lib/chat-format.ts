import type {
  ChatConversation,
  ChatLastMessage,
  ChatMessage,
  ChatReplyTo,
} from "@/shared/lib/api";
import { parseSticker } from "./chat-expressions";

/**
 * How a person is shown inside a conversation: their nickname there (a group's shared one, or the private one I gave
 * them in a direct chat), otherwise their real name. The nickname never replaces the account name anywhere else.
 */
export function participantName(
  conversation: ChatConversation | undefined,
  employeeId: string,
  fallback = "Someone",
): string {
  const person = conversation?.participants.find(
    (p) => p.employeeId === employeeId,
  );
  return person?.nickname ?? person?.displayName ?? fallback;
}

/** The other person in a direct conversation (by nickname when I set one), otherwise the group title. */
export function conversationTitle(
  conversation: ChatConversation,
  myEmployeeId: string | null,
): string {
  if (conversation.type === "Group")
    return conversation.title?.trim() || "Untitled group";
  const other = conversation.participants.find(
    (p) => p.employeeId !== myEmployeeId,
  );
  return other?.nickname ?? other?.displayName ?? "Direct message";
}

export function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "?";
  return (
    parts[0][0] + (parts.length > 1 ? parts[parts.length - 1][0] : "")
  ).toUpperCase();
}

/** The upload header carries non-ASCII names percent-encoded (HTTP headers cannot hold them); show the real name. */
export function displayFileName(name: string): string {
  if (!/%[0-9A-Fa-f]{2}/.test(name)) return name;
  try {
    return decodeURIComponent(name);
  } catch {
    return name;
  }
}

export function isImageType(contentType: string): boolean {
  return /^image\/(png|jpe?g|gif|webp)$/i.test(contentType);
}

export function fileKind(
  contentType: string,
  name: string,
): "image" | "pdf" | "sheet" | "doc" | "slides" | "archive" | "text" | "file" {
  const type = contentType.toLowerCase();
  const ext = name.slice(name.lastIndexOf(".") + 1).toLowerCase();
  if (type.startsWith("image/")) return "image";
  if (type === "application/pdf" || ext === "pdf") return "pdf";
  if (type.includes("spreadsheet") || ext === "xlsx" || ext === "csv")
    return "sheet";
  if (type.includes("presentation") || ext === "pptx") return "slides";
  if (
    type.includes("word") ||
    type === "application/msword" ||
    ext === "doc" ||
    ext === "docx"
  )
    return "doc";
  if (type === "application/zip" || ext === "zip") return "archive";
  if (type.startsWith("text/") || ext === "txt") return "text";
  return "file";
}

export function previewText(
  message: ChatLastMessage | null,
  myEmployeeId: string | null,
  isGroup: boolean,
  conversation?: ChatConversation,
): string {
  if (!message) return "No messages yet";
  const sender = conversation
    ? participantName(
        conversation,
        message.senderEmployeeId,
        message.senderDisplayName,
      )
    : message.senderDisplayName;
  const who =
    message.senderEmployeeId === myEmployeeId ? "You" : sender.split(" ")[0];
  const prefix =
    isGroup || message.senderEmployeeId === myEmployeeId ? `${who}: ` : "";
  if (message.deletedAt) return `${prefix}message deleted`;
  const sticker = parseSticker(message.body);
  if (sticker) return `${prefix}sent a sticker ${sticker.glyph}`;
  if (message.body?.trim())
    return `${prefix}${message.body.replace(/\s+/g, " ").trim()}`;
  if (message.attachmentCount > 0) {
    return `${prefix}${message.attachmentCount === 1 ? "sent an attachment" : `sent ${message.attachmentCount} attachments`}`;
  }
  return `${prefix}...`;
}

/** The quote shown while a reply is being sent, built from the message being replied to (same shape the server sends). */
export function replyRefFrom(message: ChatMessage): ChatReplyTo {
  const preview = message.body?.replace(/\s+/g, " ").trim() ?? "";
  return {
    messageId: message.id,
    senderEmployeeId: message.senderEmployeeId,
    senderDisplayName: message.senderDisplayName,
    bodyPreview: preview ? preview.slice(0, 200) : null,
    hasAttachments: message.attachments.length > 0,
    isDeleted: false,
    isRedacted: false,
  };
}

/** One line for a quote: the text, or what the original was instead. */
export function replyPreviewText(reply: ChatReplyTo): string {
  if (reply.isRedacted) return "Message unavailable";
  if (reply.isDeleted) return "This message was deleted";
  const sticker = parseSticker(reply.bodyPreview);
  if (sticker) return `Sticker ${sticker.glyph}`;
  if (reply.bodyPreview?.trim())
    return reply.bodyPreview.replace(/\s+/g, " ").trim();
  return reply.hasAttachments ? "Attachment" : "Message";
}

export function lastMessageFrom(message: ChatMessage): ChatLastMessage {
  return {
    id: message.id,
    sequence: message.sequence,
    senderEmployeeId: message.senderEmployeeId,
    senderDisplayName: message.senderDisplayName,
    body: message.body,
    createdAt: message.createdAt,
    editedAt: message.editedAt,
    deletedAt: message.deletedAt,
    attachmentCount: message.attachments.length,
  };
}

const timeFmt = new Intl.DateTimeFormat(undefined, {
  hour: "numeric",
  minute: "2-digit",
});
const dayFmt = new Intl.DateTimeFormat(undefined, {
  weekday: "long",
  month: "short",
  day: "numeric",
});

export const sameDay = (a: Date, b: Date) =>
  a.getFullYear() === b.getFullYear() &&
  a.getMonth() === b.getMonth() &&
  a.getDate() === b.getDate();

export function formatClock(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? "" : timeFmt.format(date);
}

export function formatDayLabel(iso: string, now = new Date()): string {
  const date = new Date(iso);
  if (sameDay(date, now)) return "Today";
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(date, yesterday)) return "Yesterday";
  return dayFmt.format(date);
}
