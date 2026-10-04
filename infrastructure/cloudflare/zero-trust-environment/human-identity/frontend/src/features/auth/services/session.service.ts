import type { AuthSessionResponse } from "@/shared/lib/api/types/session.types";
import { api } from "@/shared/lib/api";

export async function readAuthSession(): Promise<AuthSessionResponse> {
  try {
    return await api.auth.session();
  } catch {
    return { result: "UNAUTHENTICATED" };
  }
}
