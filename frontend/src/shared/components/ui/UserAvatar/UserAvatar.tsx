"use client";

import { useEffect, useState } from "react";
import {
  DEFAULT_USER_AVATAR_SIZE,
  USER_AVATAR_SIZE_CLASSES,
} from "@/shared/config/user-avatar.config";
import { getImageUrl, getInitials } from "@/shared/helpers/image.helpers";
import type { UserAvatarProps } from "@/shared/types/user-avatar.types";

export function UserAvatar({
  name,
  initials,
  image,
  size = DEFAULT_USER_AVATAR_SIZE,
  showStatus = true,
  className,
}: UserAvatarProps) {
  const [hasImageError, setHasImageError] = useState(false);
  const imageUrl = getImageUrl(image);
  const displayInitials = initials?.trim() || getInitials(name);
  const sizeClasses = USER_AVATAR_SIZE_CLASSES[size];
  const showImage = Boolean(imageUrl) && !hasImageError;

  useEffect(() => {
    setHasImageError(false);
  }, [imageUrl]);

  return (
    <span
      className={`relative inline-flex shrink-0${className ? ` ${className}` : ""}`}
      role="img"
      aria-label={name}
    >
      <span
        title={name}
        className={`relative flex items-center justify-center overflow-hidden rounded-full bg-asquare-tertiary font-bold text-on-tertiary ring-asquare-accent/50 ${sizeClasses.root} ${sizeClasses.text} ${sizeClasses.ring}`}
      >
        <span aria-hidden>{displayInitials}</span>
        {showImage && imageUrl ? (
          <img
            src={imageUrl}
            alt=""
            className="absolute inset-0 size-full object-cover object-top"
            onError={() => setHasImageError(true)}
          />
        ) : null}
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
