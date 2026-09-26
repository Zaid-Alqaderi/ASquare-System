export interface NotificationItem {
  id: string;
  title: string;
  description?: string;
  /** ISO timestamp. */
  createdAt: string;
  read: boolean;
  href?: string;
}

export type NotificationState = {
  notifications: NotificationItem[];
  markAsRead: (id: string) => void;
  markAllAsRead: () => void;
  remove: (id: string) => void;
  clearAll: () => void;
};
