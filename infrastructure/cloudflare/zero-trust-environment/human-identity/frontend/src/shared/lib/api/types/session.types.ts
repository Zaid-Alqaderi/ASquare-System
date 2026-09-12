export interface AuthSessionAuthenticatedResponse {
  result: "AUTHENTICATED";
  continueUrl: string;
}

export interface AuthSessionUnauthenticatedResponse {
  result: "UNAUTHENTICATED";
}

export type AuthSessionResponse =
  | AuthSessionAuthenticatedResponse
  | AuthSessionUnauthenticatedResponse;
