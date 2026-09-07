import { mapApiError } from "@/features/auth/helpers/map-api-error.helpers";
import type { LoginRequest, LoginResponse } from "@/features/auth/types/login";
import { api } from "@/shared/lib/api";

export async function login(request: LoginRequest): Promise<LoginResponse> {
  try {
    return await api.auth.login({
      email: request.email.trim(),
      password: request.password,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
