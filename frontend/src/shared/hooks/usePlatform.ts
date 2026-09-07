"use client";

import { useEffect, useState } from "react";
import { getPlatformKind } from "@/shared/helpers/platform.helpers";
import type { PlatformKind } from "@/shared/types";

export function usePlatform() {
  const [platform, setPlatform] = useState<PlatformKind | null>(null);

  useEffect(() => {
    setPlatform(getPlatformKind());
  }, []);

  return platform;
}
