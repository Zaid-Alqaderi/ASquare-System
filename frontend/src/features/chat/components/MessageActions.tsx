"use client";

import { useState } from "react";
import { FiCornerUpLeft, FiMoreVertical } from "react-icons/fi";
import type { ChatMessage } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { ActionMenu, type ActionMenuItem } from "./shared/ActionMenu";
import { ReactionPicker } from "./shared/Expressions";
import { IconButton } from "./shared/chat-ui";

/**
 * The one interaction pattern every message shares: React, Reply and a "more" menu. It floats beside the bubble,
 * vertically centred on it (to the left of my messages, to the right of everyone else's), and does not take part in
 * the bubble's layout, so a wide image or a long line can never squeeze or clip it. It shows on hover or keyboard
 * focus, and stays while a menu is open. The actions that do not apply to a message are simply left out of `menu`.
 */
export function MessageActions({
  message,
  mine,
  menu,
  touchOpen = false,
}: {
  message: ChatMessage;
  mine: boolean;
  menu: ActionMenuItem[];
  /** Touch screens: the bar shows only after the message is tapped, as a small pill above the bubble. */
  touchOpen?: boolean;
}) {
  const { actions } = useChat();
  const [pickerOpen, setPickerOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const pinned = pickerOpen || menuOpen;

  return (
    <div
      role="toolbar"
      aria-label="Message actions"
      data-testid="message-actions"
      className={`absolute top-1/2 z-10 flex -translate-y-1/2 items-center gap-0.5 transition-opacity duration-150 focus-within:opacity-100 group-hover:opacity-100 [@media(hover:none)]:top-auto [@media(hover:none)]:bottom-full [@media(hover:none)]:mb-1 [@media(hover:none)]:translate-y-0 [@media(hover:none)]:rounded-full [@media(hover:none)]:border [@media(hover:none)]:border-asquare-border [@media(hover:none)]:bg-asquare-panel [@media(hover:none)]:px-1 [@media(hover:none)]:shadow-card ${
        mine
          ? "right-full mr-1 [@media(hover:none)]:right-0 [@media(hover:none)]:mr-0"
          : "left-full ml-1 [@media(hover:none)]:left-0 [@media(hover:none)]:ml-0"
      } ${pinned ? "opacity-100" : "opacity-0"} ${touchOpen ? "[@media(hover:none)]:opacity-100" : "[@media(hover:none)]:hidden"}`}
    >
      <ReactionPicker message={message} onOpenChange={setPickerOpen} />
      <IconButton
        label="Reply"
        data-testid="reply-button"
        onClick={() => actions.startReply(message)}
      >
        <FiCornerUpLeft aria-hidden />
      </IconButton>
      <ActionMenu
        label="More actions"
        icon={FiMoreVertical}
        items={menu}
        testId="message-menu"
        onOpenChange={setMenuOpen}
      />
    </div>
  );
}
