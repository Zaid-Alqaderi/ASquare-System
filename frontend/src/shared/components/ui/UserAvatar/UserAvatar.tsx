"use client";

import { useEffect, useState } from "react";
import { defaultAvatarImage } from "@/shared/config/avatar-defaults.config";
import {
  DEFAULT_USER_AVATAR_SIZE,
  USER_AVATAR_SIZE_CLASSES,
} from "@/shared/config/user-avatar.config";
import { getImageUrl } from "@/shared/helpers/image.helpers";
import { useEmployeeAvatar } from "@/shared/hooks/useEmployeeAvatar";
import { useEmployeeGender } from "@/shared/hooks/useEmployeeGender";
import type { UserAvatarProps } from "@/shared/types/user-avatar.types";

export function UserAvatar({
  name,
  employeeId,
  gender,
  image,
  size = DEFAULT_USER_AVATAR_SIZE,
  showStatus = true,
  className,
}: UserAvatarProps) {
  const [hasImageError, setHasImageError] = useState(false);
  const explicitImageUrl = getImageUrl(image);
  const fetchedPhoto = useEmployeeAvatar(explicitImageUrl ? undefined : employeeId);
  const photoUrl = explicitImageUrl ?? fetchedPhoto;
  const fetchedGender = useEmployeeGender(gender == null ? employeeId : undefined);
  const resolvedGender = gender ?? fetchedGender;
  const sizeClasses = USER_AVATAR_SIZE_CLASSES[size];
  const showPhoto = Boolean(photoUrl) && !hasImageError;

  useEffect(() => {
    setHasImageError(false);
  }, [photoUrl]);

  return (
    <span
      className={`relative inline-flex shrink-0${className ? ` ${className}` : ""}`}
      role="img"
      aria-label={name}
    >
      <span
        title={name}
        className={`relative flex items-center justify-center overflow-hidden rounded-full bg-asquare-tertiary ring-asquare-accent/50 ${sizeClasses.root} ${sizeClasses.ring}`}
      >
        <img
          src={showPhoto ? photoUrl! : defaultAvatarImage(resolvedGender)}
          alt=""
          className="absolute inset-0 size-full object-cover object-top"
          onError={() => setHasImageError(true)}
        />
      </span>
      {showStatus ? (
        <span
          className={`absolute -right-0.5 -bottom-0.5 rounded-full border-asquare-surface-elevated bg-asquare-success ${sizeClasses.status}`}
          aria-hidden
        />
      ) : null}
    </span>
  );
}
