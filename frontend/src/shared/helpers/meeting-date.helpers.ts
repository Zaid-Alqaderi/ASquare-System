export const isMeetingDate = (value: string) =>
  !Number.isNaN(Date.parse(value));
