interface TimeSlotPickerProps {
  slot: string;
}

export function TimeSlotPicker({ slot }: TimeSlotPickerProps) {
  return <span>{slot}</span>;
}
