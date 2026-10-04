"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  api,
  describeApiError,
  InternalApiError,
  isConflictError,
} from "@/shared/lib/api";
import type {
  WebsiteApiClientRotation,
  WebsiteApiClientStatus,
  WebsiteSettings,
} from "@/shared/lib/api";
import { WEBSITES_CONTENT } from "@/features/services/content";
import {
  isDirty,
  toDraft,
  toInput,
  validateDraft,
  type WebsiteDraft,
} from "@/features/services/utils/website-form";

type Load =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready" };

/** State and actions of the Main Website panel: the settings form and the public site's API client. */
export function useWebsitePanel() {
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const [saved, setSaved] = useState<WebsiteSettings | null>(null);
  const [draft, setDraft] = useState<WebsiteDraft | null>(null);
  const [saving, setSaving] = useState(false);
  const [notice, setNotice] = useState<{
    tone: "success" | "error";
    text: string;
  } | null>(null);

  const [client, setClient] = useState<WebsiteApiClientStatus | null>(null);
  const [clientError, setClientError] = useState<string | null>(null);
  const [clientBusy, setClientBusy] = useState<"rotate" | "revoke" | null>(
    null,
  );
  /** The just-issued secret. Held only until the person dismisses it; it is never persisted. */
  const [secret, setSecret] = useState<WebsiteApiClientRotation | null>(null);

  const [cmsBusy, setCmsBusy] = useState(false);
  const [cmsError, setCmsError] = useState<string | null>(null);

  const alive = useRef(true);
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
    };
  }, []);

  const loadAll = useCallback(async (signal?: AbortSignal) => {
    setLoad({ status: "loading" });
    try {
      const [settings, status] = await Promise.all([
        api.website.settings.get(signal),
        api.website.apiClient.get(signal).catch((error) => {
          // The connection card fails on its own: the rest of the panel stays usable.
          if (error instanceof DOMException && error.name === "AbortError")
            throw error;
          setClientError(
            describeApiError(error, "The API client could not be loaded."),
          );
          return null;
        }),
      ]);
      if (!alive.current) return;
      setSaved(settings);
      setDraft(toDraft(settings));
      if (status) {
        setClient(status);
        setClientError(null);
      }
      setLoad({ status: "ready" });
    } catch (error) {
      if (error instanceof DOMException && error.name === "AbortError") return;
      if (!alive.current) return;
      setLoad({
        status: "error",
        message: describeApiError(error, WEBSITES_CONTENT.loadFailed),
      });
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void loadAll(controller.signal);
    return () => controller.abort();
  }, [loadAll]);

  const update = useCallback((patch: Partial<WebsiteDraft>) => {
    setNotice(null);
    setDraft((current) => (current ? { ...current, ...patch } : current));
  }, []);

  const problems = useMemo(() => (draft ? validateDraft(draft) : []), [draft]);
  const dirty = useMemo(
    () => Boolean(saved && draft && isDirty(draft, saved)),
    [saved, draft],
  );

  const save = useCallback(async () => {
    if (!saved || !draft || problems.length > 0) return;
    setSaving(true);
    setNotice(null);
    try {
      const next = await api.website.settings.update(
        toInput(draft, saved.rowVersion),
      );
      if (!alive.current) return;
      setSaved(next);
      setDraft(toDraft(next));
      setNotice({ tone: "success", text: WEBSITES_CONTENT.saved });
    } catch (error) {
      if (!alive.current) return;
      if (isConflictError(error)) {
        // Someone else saved first: show their version so nothing is silently overwritten.
        try {
          const latest = await api.website.settings.get();
          if (alive.current) {
            setSaved(latest);
            setDraft(toDraft(latest));
          }
        } catch {
          /* the message below still tells the person to reload */
        }
        setNotice({ tone: "error", text: WEBSITES_CONTENT.conflict });
      } else {
        setNotice({
          tone: "error",
          text: describeApiError(error, "The settings could not be saved."),
        });
      }
    } finally {
      if (alive.current) setSaving(false);
    }
  }, [draft, problems.length, saved]);

  const discard = useCallback(() => {
    if (saved) setDraft(toDraft(saved));
    setNotice(null);
  }, [saved]);

  const rotate = useCallback(async () => {
    setClientBusy("rotate");
    setClientError(null);
    try {
      const rotation = await api.website.apiClient.rotate();
      if (!alive.current) return;
      setClient(rotation.client);
      setSecret(rotation);
    } catch (error) {
      if (alive.current)
        setClientError(
          describeApiError(error, "A new credential could not be issued."),
        );
    } finally {
      if (alive.current) setClientBusy(null);
    }
  }, []);

  const revokePrevious = useCallback(async () => {
    setClientBusy("revoke");
    setClientError(null);
    try {
      const status = await api.website.apiClient.revokePrevious();
      if (alive.current) setClient(status);
    } catch (error) {
      if (alive.current)
        setClientError(
          describeApiError(
            error,
            "The previous credentials could not be revoked.",
          ),
        );
    } finally {
      if (alive.current) setClientBusy(null);
    }
  }, []);

  /**
   * "Open CMS": asks the server for a one-time link and opens it in a new tab. The tab is opened straight from the click
   * (so pop-up blockers allow it) and pointed at the link once it arrives; the link itself is never shown, copied or kept.
   */
  const openCms = useCallback(async () => {
    setCmsError(null);
    const tab = window.open("about:blank", "_blank");
    if (!tab) {
      setCmsError(WEBSITES_CONTENT.cmsPopupBlocked);
      return;
    }
    tab.opener = null;
    setCmsBusy(true);
    try {
      const link = await api.website.cmsAccess.issue();
      tab.location.replace(link.url);
    } catch (error) {
      tab.close();
      if (!alive.current) return;
      setCmsError(
        error instanceof InternalApiError &&
          error.title === "ASQ-CMS-NOT-CONFIGURED"
          ? WEBSITES_CONTENT.cmsNotConfigured
          : describeApiError(error, WEBSITES_CONTENT.cmsFailed),
      );
    } finally {
      if (alive.current) setCmsBusy(false);
    }
  }, []);

  return {
    load,
    reload: () => void loadAll(),
    saved,
    draft,
    update,
    dirty,
    problems,
    saving,
    save,
    discard,
    notice,
    client,
    clientError,
    clientBusy,
    rotate,
    revokePrevious,
    secret,
    openCms,
    cmsBusy,
    cmsError,
    dismissSecret: () => setSecret(null),
  };
}
