import { API_PATHS, isMfaMockEnabled } from "./api.config";
import {
  mockBeginEnrollment,
  mockCompleteChallenge,
  mockConfirmEnrollment,
} from "./mock/mfa.mock";
import { mutate } from "./mutation";
import { parseBeginEnrollmentResponse } from "./parsers/begin-enrollment.parse";
import { parseCompleteChallengeResponse } from "./parsers/complete-challenge.parse";
import { parseConfirmEnrollmentResponse } from "./parsers/confirm-enrollment.parse";
import type {
  BeginEnrollmentRequest,
  BeginEnrollmentResponse,
} from "./types/begin-enrollment.types";
import type {
  CompleteChallengeRequest,
  CompleteChallengeResponse,
} from "./types/complete-challenge.types";
import type {
  ConfirmEnrollmentRequest,
  ConfirmEnrollmentResponse,
} from "./types/confirm-enrollment.types";
import type { RequestOptions } from "./types/request.types";

export const api = {
  mfa: {
    beginEnrollment: (
      body: BeginEnrollmentRequest,
      options: RequestOptions = {},
    ) =>
      isMfaMockEnabled()
        ? mockBeginEnrollment(body)
        : mutate<BeginEnrollmentRequest, BeginEnrollmentResponse>({
            path: API_PATHS.beginEnrollment,
            body,
            parse: parseBeginEnrollmentResponse,
            ...options,
          }),
    confirmEnrollment: (
      body: ConfirmEnrollmentRequest,
      options: RequestOptions = {},
    ) =>
      isMfaMockEnabled()
        ? mockConfirmEnrollment(body)
        : mutate<ConfirmEnrollmentRequest, ConfirmEnrollmentResponse>({
            path: API_PATHS.confirmEnrollment,
            body,
            parse: parseConfirmEnrollmentResponse,
            ...options,
          }),
    completeChallenge: (
      body: CompleteChallengeRequest,
      options: RequestOptions = {},
    ) =>
      isMfaMockEnabled()
        ? mockCompleteChallenge(body)
        : mutate<CompleteChallengeRequest, CompleteChallengeResponse>({
            path: API_PATHS.completeChallenge,
            body,
            parse: parseCompleteChallengeResponse,
            ...options,
          }),
  },
} as const;
