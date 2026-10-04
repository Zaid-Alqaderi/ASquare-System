"use client";

import { useState } from "react";
import type { ChatConversation } from "@/shared/lib/api";
import { useChat } from "../../hooks/ChatProvider";
import { conversationTitle } from "../../lib/chat-format";
import {
  ChatDialog,
  Spinner,
  primaryButtonClass,
  secondaryButtonClass,
} from "./chat-ui";

/** Confirms "delete chat from me": history is cleared for this person only, and they stay a member. */
export function DeleteChatDialog({
  conversation,
  onClose,
}: {
  conversation: ChatConversation;
  onClose: () => void;
}) {
  const { myEmployeeId, actions } = useChat();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const isGroup = conversation.type === "Group";
  const title = conversationTitle(conversation, myEmployeeId);

  const confirm = async () => {
    setBusy(true);
    setError(null);
    const result = await actions.deleteForMe(conversation.id);
    if (result.ok) {
      onClose();
      return;
    }
    setBusy(false);
    setError(result.message);
  };

  return (
    <ChatDialog
      title="Delete this chat?"
      onClose={busy ? () => undefined : onClose}
    >
      <div className="space-y-4 p-5 text-sm" data-testid="chat-delete-dialog">
        <p>
          The messages in <strong>{title}</strong> are cleared from your view
          only.{" "}
          {isGroup
            ? "You stay in the group, and a new message will bring the chat back without the old history. To stop receiving its messages, leave the group instead."
            : "The other person keeps their copy, and the chat comes back, without the old history, if either of you writes again."}
        </p>
        {error && (
          <p role="alert" className="text-xs text-asquare-destructive">
            {error}
          </p>
        )}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            disabled={busy}
            onClick={onClose}
          >
            Cancel
          </button>
          <button
            type="button"
            className={`${primaryButtonClass} !bg-asquare-destructive`}
            disabled={busy}
            onClick={() => void confirm()}
          >
            {busy ? <Spinner /> : "Delete chat"}
          </button>
        </div>
      </div>
    </ChatDialog>
  );
}
