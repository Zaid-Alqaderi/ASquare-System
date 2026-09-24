export type AuthTransportError = {
  result: "NETWORK_ERROR" | "SERVER_ERROR";
  message: string;
};
