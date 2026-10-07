import type { ProfileGender } from "@/shared/lib/api";

/** The two illustrated placeholders shown when a person has no uploaded profile picture. */
export const DEFAULT_AVATAR_IMAGE: Record<ProfileGender, string> = {
  Female: "/images/avatars/female-default-avatar.png",
  Male: "/images/avatars/male-default-avatar.png",
};

/** Falls back to the male illustration when gender is unknown - there is no gender-neutral asset to show instead. */
export function defaultAvatarImage(gender: ProfileGender | null | undefined): string {
  return gender === "Female" ? DEFAULT_AVATAR_IMAGE.Female : DEFAULT_AVATAR_IMAGE.Male;
}
