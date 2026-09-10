export class ApiConfigurationError extends Error {
  constructor() {
    super("API configuration is invalid.");
    this.name = "ApiConfigurationError";
  }
}

export class ApiUnavailableError extends Error {
  constructor(
    message = "The authentication service is temporarily unavailable.",
  ) {
    super(message);
    this.name = "ApiUnavailableError";
  }
}

export class ApiIntegrityError extends ApiUnavailableError {
  constructor(
    message = "The authentication API response did not match the required contract.",
  ) {
    super(message);
    this.name = "ApiIntegrityError";
  }
}
