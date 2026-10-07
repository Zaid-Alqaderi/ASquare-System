"use client";

import { useEffect, useState } from "react";
import { defaultAvatarImage } from "@/shared/config/avatar-defaults.config";
import { useEmployeeAvatar } from "@/shared/hooks/useEmployeeAvatar";
import { useEmployeeGender } from "@/shared/hooks/useEmployeeGender";
import type { ProfileGender } from "@/shared/lib/api";

const SIZES = {
  sm: "h-8 w-8 text-[11px]",
  md: "h-10 w-10 text-xs",
} as const;

/** A person's real profile picture when they have one, otherwise a gender-based default illustration. */
export function Avatar({
  name,
  employeeId,
  gender,
  size = "sm",
}: {
  name: string;
  employeeId?: string;
  gender?: ProfileGender | null;
  size?: keyof typeof SIZES;
}) {
  const [hasImageError, setHasImageError] = useState(false);
  const photo = useEmployeeAvatar(employeeId);
  const fetchedGender = useEmployeeGender(gender == null ? employeeId : undefined);
  const resolvedGender = gender ?? fetchedGender;
  const showPhoto = Boolean(photo) && !hasImageError;

  useEffect(() => {
    setHasImageError(false);
  }, [photo]);

  return (
    <div
      title={name}
      className={`relative shrink-0 overflow-hidden rounded-full bg-asquare-tertiary ${SIZES[size]}`}
    >
      <img
        src={showPhoto ? photo! : defaultAvatarImage(resolvedGender)}
        alt=""
        className="absolute inset-0 size-full object-cover object-top"
        onError={() => setHasImageError(true)}
      />
    </div>
  );
}
