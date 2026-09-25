import { useRef } from "react";
import {
  newEmploymentMutationIds,
  type EmploymentMutationIds,
} from "@/shared/lib/api";

/** Holds one set of idempotency ids for the current attempt; `rotate()` starts a new attempt. */
export function useMutationIds() {
  const ids = useRef<EmploymentMutationIds | null>(null);

  return {
    current(): EmploymentMutationIds {
      ids.current ??= newEmploymentMutationIds();
      return ids.current;
    },
    rotate() {
      ids.current = null;
    },
  };
}
