export const ENROLL_MESSAGES = {
  setupTitle: "Set up your authenticator",
  setupDescription:
    "Scan this QR code with an authenticator app such as Google Authenticator or 1Password.",
  secretLabel: "Can’t scan? Enter this key instead",
  secretHint: "Keep this key private. Do not photograph or share it.",
  qrAlt: "QR code for A Square authenticator enrollment",
  continueToConfirm: "Continue",
  confirmTitle: "Confirm authenticator",
  confirmDescription:
    "Enter the 6-digit code from your authenticator app to finish enrollment.",
  totpLabel: "Authenticator code",
  confirmSubmit: "Confirm code",
  confirming: "Confirming…",
  recoveryTitle: "Save your recovery codes",
  recoveryDescription:
    "Download these codes and keep the file somewhere safe. Each code can sign you in once if you lose your authenticator.",
  recoveryCodesLabel: "Recovery codes",
  downloadLabel: "Download as CSV",
  downloadedLabel: "Downloaded",
  downloadRequired: "Download your recovery codes before continuing.",
  finish: "Continue",
  successTitle: "Authenticator registered",
  successMessage:
    "Enrollment is complete. Session establishment will connect here when the MFA worker is ready.",
  loading: "Preparing authenticator setup…",
  validating: "Validating enrollment link…",
  genericError: "Authenticator setup could not be completed. Try again.",
} as const;
