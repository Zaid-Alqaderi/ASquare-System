export type SearchKind = "Task" | "Project" | "Employee" | "Meeting" | "Vendor";

export interface SearchItem {
  id: string;
  type: SearchKind;
  name: string;
  href: string;
}
