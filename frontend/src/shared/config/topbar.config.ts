import type { IconType } from "react-icons";
import { MdCheckCircleOutline, MdEvent, MdFolderOpen } from "react-icons/md";
import { IoChatbubbles } from "react-icons/io5";

import type { PlatformKind, SearchKind } from "@/shared/types";

export const SEARCH_RECENT_LIMIT = 6;

export const SEARCH_SHORTCUT_HINT: Record<
  PlatformKind,
  { modifier: string; key: string; joiner: string; keys: string }
> = {
  apple: { modifier: "⌘", key: "K", joiner: "", keys: "Meta+K" },
  windows: { modifier: "Win", key: "K", joiner: "+", keys: "Meta+K Control+K" },
  other: { modifier: "Ctrl", key: "K", joiner: "+", keys: "Control+K" },
};

export const SEARCH_META: Record<SearchKind, { Icon: IconType; chip: string }> =
  {
    Task: {
      Icon: MdCheckCircleOutline,
      chip: "bg-asquare-success/15 text-asquare-success",
    },
    Project: {
      Icon: MdFolderOpen,
      chip: "bg-asquare-primary/15 text-asquare-primary",
    },
    Meeting: {
      Icon: MdEvent,
      chip: "bg-asquare-accent/15 text-asquare-accent",
    },
    Chat: {
      Icon: IoChatbubbles,
      chip: "bg-asquare-primary/15 text-asquare-primary",
    },
  };
