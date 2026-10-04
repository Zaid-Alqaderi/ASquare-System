export type SearchKind = "Task" | "Project" | "Meeting" | "Chat";

export interface SearchItem {
  id: string;
  type: SearchKind;
  name: string;
  href: string;
}
