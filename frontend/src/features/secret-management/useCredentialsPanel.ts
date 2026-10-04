"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  SecretCategory,
  SecretCredentialReveal,
  SecretCredentialSummary,
} from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "./content";

type Load =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready" };

export interface CreateCredentialFields {
  name: string;
  description: string | null;
  consumer: string | null;
  notes: string | null;
  expiresAt: string | null;
}

/** State and actions for one Secret Management tab (API Keys / Internal-Workers / Websites). */
export function useCredentialsPanel(category: SecretCategory) {
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const [credentials, setCredentials] = useState<SecretCredentialSummary[]>([]);
  const [search, setSearch] = useState("");
  const [busyId, setBusyId] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [reveal, setReveal] = useState<SecretCredentialReveal | null>(null);

  const alive = useRef(true);
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
    };
  }, []);

  const load_ = useCallback(
    async (signal?: AbortSignal) => {
      setLoad({ status: "loading" });
      try {
        const list = await api.secrets.list(
          category,
          search || undefined,
          signal,
        );
        if (!alive.current) return;
        setCredentials(list);
        setLoad({ status: "ready" });
      } catch (error) {
        if (error instanceof DOMException && error.name === "AbortError")
          return;
        if (!alive.current) return;
        setLoad({
          status: "error",
          message: describeApiError(
            error,
            SECRET_MANAGEMENT_CONTENT.loadFailed,
          ),
        });
      }
    },
    [category, search],
  );

  useEffect(() => {
    const controller = new AbortController();
    void load_(controller.signal);
    return () => controller.abort();
  }, [load_]);

  const create = useCallback(
    async (fields: CreateCredentialFields) => {
      setCreating(true);
      setActionError(null);
      try {
        const result = await api.secrets.create({ category, ...fields });
        if (!alive.current) return;
        setReveal(result);
        await load_();
      } finally {
        if (alive.current) setCreating(false);
      }
    },
    [category, load_],
  );

  const rotate = useCallback(
    async (id: string) => {
      setBusyId(id);
      setActionError(null);
      try {
        const result = await api.secrets.rotate(id);
        if (!alive.current) return;
        setReveal(result);
        await load_();
      } catch (error) {
        if (alive.current)
          setActionError(
            describeApiError(error, "The credential could not be rotated."),
          );
      } finally {
        if (alive.current) setBusyId(null);
      }
    },
    [load_],
  );

  const revoke = useCallback(
    async (id: string) => {
      setBusyId(id);
      setActionError(null);
      try {
        await api.secrets.revoke(id);
        if (alive.current) await load_();
      } catch (error) {
        if (alive.current)
          setActionError(
            describeApiError(error, "The credential could not be revoked."),
          );
      } finally {
        if (alive.current) setBusyId(null);
      }
    },
    [load_],
  );

  return {
    load,
    credentials,
    search,
    setSearch,
    busyId,
    creating,
    actionError,
    create,
    rotate,
    revoke,
    reveal,
    dismissReveal: () => setReveal(null),
    reload: () => void load_(),
  };
}
