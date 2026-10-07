import { USER_AVATAR_SIZES } from "@/shared/config/user-avatar.config";
import type { ProfileGender } from "@/shared/lib/api";

export type UserAvatarSize = (typeof USER_AVATAR_SIZES)[number];

export interface UserAvatarProps {
  name: string;
  /** @deprecated No longer rendered - a real photo or a gender-based default illustration is shown instead. */
  initials?: string;
  /** An explicit photo URL, e.g. a live upload preview. Takes priority over `employeeId`'s fetched photo. */
  image?: string | null;
  /** When given (and `image` is not), the employee's uploaded profile picture is fetched and shown. */
  employeeId?: string;
  /** Picks the default illustration when there is no photo. Fetched automatically from `employeeId` when omitted. */
  gender?: ProfileGender | null;
  size?: UserAvatarSize;
  showStatus?: boolean;
  className?: string;
}
