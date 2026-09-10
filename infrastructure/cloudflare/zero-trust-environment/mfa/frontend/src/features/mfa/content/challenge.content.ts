export const CHALLENGE_MESSAGES = {
  title: "Verify your identity",
  totpDescription:
    "Enter the 6-digit code from your authenticator app to finish signing in.",
  recoveryDescription:
    "Enter one unused recovery code. Each code can be used only once.",
  totpLabel: "Authenticator code",
  recoveryLabel: "Recovery code",
  totpHint: "Enter the 6-digit code from your authenticator app.",
  recoveryHint: "Use a 10-character recovery code from when you enrolled.",
  totpRequired: "Enter the 6-digit code from your authenticator.",
  totpInvalid: "Enter a 6-digit authenticator code.",
  recoveryRequired: "Enter a recovery code.",
  recoveryInvalid: "Enter a 10-character recovery code.",
  submitTotp: "Verify",
  submitRecovery: "Use recovery code",
  verifying: "Verifying…",
  useRecovery: "Use a recovery code instead",
  useTotp: "Use authenticator code",
  successTitle: "Identity verified",
  successMessage:
    "Authentication is complete. Session establishment will connect here when the MFA worker is ready.",
  genericError: "That code could not be verified. Try again.",
} as const;
