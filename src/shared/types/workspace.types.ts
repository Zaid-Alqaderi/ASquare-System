export type Role = 'ADMIN' | 'MANAGEMENT' | 'DEPARTMENT_MANAGER' | 'EMPLOYEE' | 'FREELANCER';
export type DepartmentId = 'marketing' | 'it' | 'events';
export type TaskStatus = 'Added' | 'Viewed' | 'Approved' | 'In Progress' | 'Done' | 'Delayed';
export type ProjectStatus = 'Planning' | 'Active' | 'On Hold' | 'Completed' | 'Delayed';
export type MeetingStatus = 'Upcoming' | 'Completed' | 'Cancelled';

export interface Department {
  id: DepartmentId;
  name: string;
  description: string;
  color: string;
}

export interface Skill {
  id: string;
  skillName: string;
  displayOrder: number;
}

export interface User {
  id: string;
  name: string;
  initials: string;
  email: string;
  role: Role;
  department: DepartmentId;
  title: string;
  points: number;
  workNumber: string;
  bio: string;
  skills: Skill[];
  photoUrl?: string;
  leave?: string;
}

export interface Task {
  id: string;
  title: string;
  department: DepartmentId;
  assignee: string;
  assignedTo?: string[];
  project: string;
  priority: 'High' | 'Medium' | 'Low';
  deadline: string;
  status: TaskStatus;
  viewed: boolean;
}

export interface Project {
  id: string;
  name: string;
  department: DepartmentId;
  manager: string;
  deadline: string;
  progress: number;
  status: ProjectStatus;
  team: number;
}

export interface Meeting {
  id: string;
  title: string;
  department: DepartmentId;
  date: string;
  time: string;
  type: string;
  attendees: number;
  status: MeetingStatus;
  project?: string;
  calendarEntryId: string;
  additionalInfo: string;
  content: string;
  displayOrder: number;
  description: string;
  ownerEmployeeId: string;
  dueAt: string;
  linkedTaskId: string;
  attachments?: string[];
}

export interface Vendor {
  id: string;
  name: string;
  category: string;
  description: string;
  notes: string;
  status: 'Active' | 'Inactive';
  contact?: string;
  phone?: string;
  location?: string;
}

export interface UploadedFile {
  id: string;
  title: string;
  fileName: string;
  fileSize: string;
  uploadedAt: string;
  fileType: string;
}

export interface AdminAccount {
  id: string;
  email: string;
  status: 'pending' | 'verified';
  createdAt: string;
}

export interface ChatMessage {
  id: string;
  sender: string;
  text: string;
  attachedFile?: { name: string; size: string };
  timestamp: string;
}
