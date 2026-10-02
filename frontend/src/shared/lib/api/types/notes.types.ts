export interface PersonalNote {
  id: string; title: string; body: string; createdAt: string; updatedAt: string;
  archivedAt: string | null; isArchived: boolean; rowVersion: string;
}
export interface PersonalNoteListResult { items: PersonalNote[]; page: number; pageSize: number; totalCount: number }
export interface PersonalNoteListQuery { includeArchived?: boolean; page?: number; pageSize?: number }
export interface PersonalNoteWriteInput { title: string; body: string }
export interface PersonalNoteUpdateInput extends PersonalNoteWriteInput { rowVersion: string }
