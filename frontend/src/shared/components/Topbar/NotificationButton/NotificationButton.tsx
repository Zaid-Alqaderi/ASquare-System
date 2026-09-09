import { MdNotificationsNone } from "react-icons/md";
import { IconButton } from "@/shared/components/ui/Buttons";

interface NotificationButtonProps {
  isThereNotifications: boolean;
}
export function NotificationButton({
  isThereNotifications = true,
}: NotificationButtonProps) {
  return (
    <IconButton
      aria-label="Notifications, 3 unread"
      title="Notifications, 3 unread"
      className="relative overflow-hidden disabled:cursor-wait"
    >
      <MdNotificationsNone className="size-5" aria-hidden />
      {isThereNotifications && (
        <span className="absolute right-1.5 top-1.5 size-2 rounded-full bg-asquare-destructive ring-2 ring-asquare-surface-elevated" />
      )}
    </IconButton>
  );
}
