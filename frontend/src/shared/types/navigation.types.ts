import type { SimpleLink } from "./links.types";

export interface NavClickEvent {
  button: number;
  metaKey: boolean;
  ctrlKey: boolean;
  shiftKey: boolean;
  altKey: boolean;
  preventDefault: () => void;
}

export type NavbarLink = SimpleLink;
