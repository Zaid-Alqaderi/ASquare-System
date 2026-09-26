import type { ChatConversation, ChatLastMessage, ChatMessage } from "@/shared/lib/api";

/** The other person in a direct conversation, otherwise the group title. */
export function conversationTitle(conversation: ChatConversation, myEmployeeId: string | null): string {
  if (conversation.type === "Group") return conversation.title?.trim() || "Untitled group";
  const other = conversation.participants.find((p) => p.employeeId !== myEmployeeId);
  return other?.displayName ?? "Direct message";
}

export function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "?";
  return (parts[0][0] + (parts.length > 1 ? parts[parts.length - 1][0] : "")).toUpperCase();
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

export function fileKind(contentType: string, name: string): "image" | "pdf" | "sheet" | "doc" | "slides" | "archive" | "text" | "file" {
  const type = contentType.toLowerCase();
  const ext = name.slice(name.lastIndexOf(".") + 1).toLowerCase();
  if (type.startsWith("image/")) return "image";
  if (type === "application/pdf" || ext === "pdf") return "pdf";
  if (type.includes("spreadsheet") || ext === "xlsx" || ext === "csv") return "sheet";
  if (type.includes("presentation") || ext === "pptx") return "slides";
  if (type.includes("word") || type === "application/msword" || ext === "doc" || ext === "docx") return "doc";
  if (type === "application/zip" || ext === "zip") return "archive";
  if (type.startsWith("text/") || ext === "txt") return "text";
  return "file";
}

export function previewText(message: ChatLastMessage | null, myEmployeeId: string | null, isGroup: boolean): string {
  if (!message) return "No messages yet";
  const who = message.senderEmployeeId === myEmployeeId ? "You" : message.senderDisplayName.split(" ")[0];
  const prefix = isGroup || message.senderEmployeeId === myEmployeeId ? `${who}: ` : "";
  if (message.deletedAt) return `${prefix}message deleted`;
  if (message.body?.trim()) return `${prefix}${message.body.replace(/\s+/g, " ").trim()}`;
  if (message.attachmentCount > 0) {
    return `${prefix}${message.attachmentCount === 1 ? "sent an attachment" : `sent ${message.attachmentCount} attachments`}`;
  }
  return `${prefix}...`;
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

const timeFmt = new Intl.DateTimeFormat(undefined, { hour: "numeric", minute: "2-digit" });
const dayFmt = new Intl.DateTimeFormat(undefined, { weekday: "long", month: "short", day: "numeric" });
const shortFmt = new Intl.DateTimeFormat(undefined, { month: "short", day: "numeric" });

export const sameDay = (a: Date, b: Date) =>
  a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();

export function formatClock(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? "" : timeFmt.format(date);
}

/** Time today, "Yesterday", or a short date: for the conversation list. */
export function formatListTime(iso: string | undefined, now = new Date()): string {
  if (!iso) return "";
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return "";
  if (sameDay(date, now)) return timeFmt.format(date);
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(date, yesterday)) return "Yesterday";
  return shortFmt.format(date);
}

export function formatDayLabel(iso: string, now = new Date()): string {
  const date = new Date(iso);
  if (sameDay(date, now)) return "Today";
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(date, yesterday)) return "Yesterday";
  return dayFmt.format(date);
}
