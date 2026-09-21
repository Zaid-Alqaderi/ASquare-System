import { DAYS_IN_MONTH } from "./CalendarDay.config";

export function isValidDay(day: number): boolean {
  return day > 0 && day <= DAYS_IN_MONTH;
}
