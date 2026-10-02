import { requireArray, requireBoolean, requireGuid, requireNullableString, requireNumber, requireString } from "../guards";
import { requireObject } from "./parse.helpers";
import type { PersonalNote, PersonalNoteListResult } from "../types/notes.types";
export function parsePersonalNote(value: unknown): PersonalNote {
  const r = requireObject(value,"Personal note");
  return { id: requireGuid(r.id,"id"), title: requireString(r.title,"title"), body: requireString(r.body,"body"), createdAt: requireString(r.createdAt,"createdAt"), updatedAt: requireString(r.updatedAt,"updatedAt"), archivedAt: requireNullableString(r.archivedAt,"archivedAt"), isArchived: requireBoolean(r.isArchived,"isArchived"), rowVersion: requireGuid(r.rowVersion,"rowVersion") };
}
export function parsePersonalNoteList(value: unknown): PersonalNoteListResult {
  const r = requireObject(value,"Personal note list");
  return { items: requireArray(r.items,"items").map(parsePersonalNote), page: requireNumber(r.page,"page"), pageSize: requireNumber(r.pageSize,"pageSize"), totalCount: requireNumber(r.totalCount,"totalCount") };
}
