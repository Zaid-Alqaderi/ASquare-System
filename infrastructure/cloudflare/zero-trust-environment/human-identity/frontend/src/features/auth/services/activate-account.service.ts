import { mapApiError } from "@/features/auth/helpers/map-api-error.helpers";
import type {
  CompleteActivationRequest,
  CompleteActivationResponse,
  ValidateActivationRequest,
  ValidateActivationResponse,
} from "@/features/auth/types/activate-account";
import { api } from "@/shared/lib/api";

export async function validateActivation(
  request: ValidateActivationRequest,
): Promise<ValidateActivationResponse> {
  try {
    return await api.auth.validateActivation({
      token: request.token,
    });
  } catch (error) {
    return mapApiError(error);
  }
}

export async function completeActivation(
  request: CompleteActivationRequest,
): Promise<CompleteActivationResponse> {
  try {
    return await api.auth.completeActivation({
      password: request.password,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
