import { mapApiError } from "@/features/auth/helpers/map-api-error.helpers";
import type {
  ActivateAccountRequest,
  ActivateAccountResponse,
} from "@/features/auth/types/activate-account";
import { api } from "@/shared/lib/api";

export async function activateAccount(
  request: ActivateAccountRequest,
): Promise<ActivateAccountResponse> {
  try {
    return await api.auth.activateAccount({
      token: request.token,
      password: request.password,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
