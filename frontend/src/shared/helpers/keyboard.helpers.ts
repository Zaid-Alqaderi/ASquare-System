export function isSearchShortcut(event: KeyboardEvent): boolean {
  if (event.isComposing || event.repeat || event.altKey || event.shiftKey) {
    return false;
  }

  const isK = event.code === "KeyK" || event.key?.toLowerCase() === "k";

  if (!isK) return false;

  return event.metaKey || event.ctrlKey;
}
