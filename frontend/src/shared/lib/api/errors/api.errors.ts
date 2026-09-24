export class InternalApiError extends Error {
  readonly status: number;
  readonly title: string | null;

  constructor(message: string, status: number, title: string | null = null) {
    super(message);
    this.name = "InternalApiError";
    this.status = status;
    this.title = title;
  }
}

export class InternalApiConfigurationError extends Error {
  constructor() {
    super("Internal API configuration is invalid.");
    this.name = "InternalApiConfigurationError";
  }
}

export class InternalApiIntegrityError extends InternalApiError {
  constructor(message = "The API response did not match the required contract.") {
    super(message, 500);
    this.name = "InternalApiIntegrityError";
  }
}
