"use client";

import Link from "next/link";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useProjectChat } from "../../hooks";

/** Chat's own UI and routing are out of scope here (D-040 keeps Chat a separate module); this tab only shows
 * whether a group conversation is linked to the project (`chat_conversations.project_id`) and points at Messages. */
export function ChatTab({ projectId }: { projectId: string }) {
  const { conversationId, loading, error } = useProjectChat(projectId);

  if (loading) {
    return (
      <div
        aria-hidden
        className="h-24 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
      />
    );
  }

  if (error) return <Notice tone="error">{error}</Notice>;

  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel p-6 text-center shadow-card">
      {conversationId ? (
        <>
          <p className="text-xs text-primary">
            This project has a linked group chat.
          </p>
          <Link
            href="/communication/chat"
            className="mt-3 inline-flex items-center justify-center rounded-lg bg-asquare-primary px-4 py-2 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600"
          >
            Open Messages
          </Link>
        </>
      ) : (
        <p className="text-xs text-muted">
          No group chat linked to this project yet.
        </p>
      )}
    </div>
  );
}
