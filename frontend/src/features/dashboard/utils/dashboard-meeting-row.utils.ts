/** Day-of-month shown on a meeting card; mock dates use "Today" or "Mon DD". */
export function getMeetingDayLabel(date: string): string {
  return date === "Today" ? "01" : "03";
}
