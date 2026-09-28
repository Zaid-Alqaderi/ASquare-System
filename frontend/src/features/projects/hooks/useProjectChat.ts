"use client";

import { useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export function useProjectChat(projectId: string) {
  const [conversationId, setConversationId] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.projects
      .chat(projectId, controller.signal)
      .then((result) => setConversationId(result.conversationId))
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(
            describeApiError(caught, "The project chat could not be loaded."),
          );
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId]);

  return { conversationId, loading, error };
}
