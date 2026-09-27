"use client";

import { useState } from "react";
import { FiEyeOff, FiTrash2 } from "react-icons/fi";
import { CHAT_EDIT_WINDOW_MS } from "@/shared/lib/api/clients/chat.client";
import { ChatDialog, Spinner, secondaryButtonClass } from "./chat-ui";

export type DeleteScope = "me" | "everyone";

const EDIT_MINUTES = CHAT_EDIT_WINDOW_MS / 60_000;

/**
 * Asks how to delete a message. "For me" is always available; "for everyone" follows the server's rule (only the
 * author, within 15 minutes), and says why when it is not offered instead of silently disappearing.
 */
export function DeleteMessageDialog({
  mine,
  canDeleteForEveryone,
  onDelete,
  onClose,
}: {
  mine: boolean;
  canDeleteForEveryone: boolean;
  onDelete: (scope: DeleteScope) => Promise<void>;
  onClose: () => void;
}) {
  const [busy, setBusy] = useState<DeleteScope | null>(null);

  const choose = async (scope: DeleteScope) => {
    setBusy(scope);
    await onDelete(scope);
    setBusy(null);
  };

  const everyoneHint = canDeleteForEveryone
    ? "Removes it for all participants. This can't be undone."
    : mine
      ? `You can only delete your own messages for everyone within ${EDIT_MINUTES} minutes of sending.`
      : "Only the person who sent a message can delete it for everyone.";

  return (
    <ChatDialog title="Delete message" onClose={onClose} widthClass="max-w-sm">
      <div className="space-y-2 p-4" data-testid="delete-message-dialog">
        <button
          type="button"
          disabled={busy !== null}
          onClick={() => void choose("me")}
          className="flex w-full items-start gap-3 rounded-xl border border-asquare-border p-3 text-left transition hover:bg-asquare-muted disabled:opacity-60"
        >
          <FiEyeOff aria-hidden className="mt-0.5 shrink-0 text-muted" />
          <span className="flex-1">
            <span className="block text-sm font-semibold">Delete for me</span>
            <span className="block text-xs text-muted">
              Removes it from your view only. Everyone else still sees it.
            </span>
          </span>
          {busy === "me" && <Spinner />}
        </button>
        <button
          type="button"
          disabled={!canDeleteForEveryone || busy !== null}
          onClick={() => void choose("everyone")}
          className="flex w-full items-start gap-3 rounded-xl border border-asquare-destructive/40 p-3 text-left transition hover:bg-asquare-destructive/10 disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:bg-transparent"
        >
          <FiTrash2
            aria-hidden
            className="mt-0.5 shrink-0 text-asquare-destructive"
          />
          <span className="flex-1">
            <span className="block text-sm font-semibold text-asquare-destructive">
              Delete for everyone
            </span>
            <span className="block text-xs text-muted">{everyoneHint}</span>
          </span>
          {busy === "everyone" && <Spinner />}
        </button>
        <div className="flex justify-end pt-1">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy !== null}
          >
            Cancel
          </button>
        </div>
      </div>
    </ChatDialog>
  );
}
