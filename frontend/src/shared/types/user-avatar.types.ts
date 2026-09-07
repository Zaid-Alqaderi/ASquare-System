import { USER_AVATAR_SIZES } from "@/shared/config/user-avatar.config";

export type UserAvatarSize = (typeof USER_AVATAR_SIZES)[number];

export interface UserAvatarProps {
  name: string;
  initials?: string;
  image?: string | null;
  size?: UserAvatarSize;
  showStatus?: boolean;
  className?: string;
}
