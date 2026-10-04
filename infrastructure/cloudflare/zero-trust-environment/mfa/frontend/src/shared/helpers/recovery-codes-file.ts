export const RECOVERY_CODES_CSV_HEADER = "recovery_code";
export const RECOVERY_CODES_DOWNLOAD_FILENAME = "a-square-recovery-codes.csv";

export function escapeCsvField(value: string): string {
  if (/[",\r\n]/.test(value)) {
    return `"${value.replaceAll('"', '""')}"`;
  }

  return value;
}

export function buildRecoveryCodesCsv(codes: readonly string[]): string {
  const lines = [RECOVERY_CODES_CSV_HEADER, ...codes.map(escapeCsvField)];
  return `${lines.join("\r\n")}\r\n`;
}

export function downloadRecoveryCodesCsv(
  codes: readonly string[],
  filename = RECOVERY_CODES_DOWNLOAD_FILENAME,
): void {
  const csv = buildRecoveryCodesCsv(codes);
  const blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");

  link.href = url;
  link.download = filename;
  link.rel = "noopener";
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}
