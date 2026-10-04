"use client";

import { useCallback, useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProjectMemberRole, ProjectMemberSummary } from "@/shared/lib/api";
import { useToast } from "@/shared/providers";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export function useProjectMembers(projectId: string) {
  const [items, setItems] = useState<ProjectMemberSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [removingId, setRemovingId] = useState<string | null>(null);
  const [adding, setAdding] = useState(false);
  const { show: showToast } = useToast();

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.projects
      .members(projectId, controller.signal)
      .then((result) => setItems(result.items))
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(describeApiError(caught, "Members could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId, reloadKey]);

  const remove = useCallback(
    async (employeeId: string) => {
      const previous = items;
      setItems((current) => current.filter((m) => m.employeeId !== employeeId));
      setRemovingId(employeeId);
      try {
        await api.projects.removeMember(projectId, employeeId);
      } catch (caught) {
        setItems(previous);
        showToast(
          describeApiError(caught, "Could not remove that member."),
          "error",
        );
      } finally {
        setRemovingId(null);
      }
    },
    [items, projectId, showToast],
  );

  const add = useCallback(
    async (employeeId: string, role: ProjectMemberRole) => {
      setAdding(true);
      try {
        await api.projects.addMember(projectId, { employeeId, role });
        setReloadKey((key) => key + 1);
        return true;
      } catch (caught) {
        showToast(describeApiError(caught, "Could not add that member."), "error");
        return false;
      } finally {
        setAdding(false);
      }
    },
    [projectId, showToast],
  );

  return {
    items,
    loading,
    error,
    removingId,
    remove,
    adding,
    add,
    reload: () => setReloadKey((key) => key + 1),
  };
}
