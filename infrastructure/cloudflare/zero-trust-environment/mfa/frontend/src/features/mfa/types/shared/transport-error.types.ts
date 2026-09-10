export type MfaTransportError = {
  result: "NETWORK_ERROR" | "SERVER_ERROR";
  message: string;
};
