"use client";

import { useMemo, useState } from "react";
import {
  FiArchive,
  FiEdit2,
  FiExternalLink,
  FiLink,
  FiPlus,
  FiRotateCcw,
} from "react-icons/fi";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type { RepositoryExternalLink } from "@/shared/lib/api";
import { Badge } from "@/shared/components/ui";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { canManageExternalLink } from "@/shared/lib/authorization";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import { REPOSITORY_CONTENT } from "../../content";
import { ExternalLinkFormDialog } from "./ExternalLinkFormDialog";

const buttonClass =
  "inline-flex min-h-8 cursor-pointer items-center gap-1.5 rounded-lg border border-asquare-input px-2.5 text-xs font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary disabled:cursor-not-allowed disabled:opacity-50";

function hostnameOf(url: string): string {
  try {
    return new URL(url).hostname.replace(/^www\./, "");
  } catch {
    return url;
  }
}

export function ExternalLinksPanel({
  links,
  loading,
  error,
  nameOf,
  onReload,
  onChanged,
}: {
  links: RepositoryExternalLink[] | null;
  loading: boolean;
  error: string | null;
  nameOf: (employeeId: string | null | undefined) => string;
  onReload: () => void;
  onChanged: (link: RepositoryExternalLink) => void;
}) {
  const permissions = useEffectivePermissions();
  const [showArchived, setShowArchived] = useState(false);
  const [editing, setEditing] = useState<RepositoryExternalLink | null | "new">(
    null,
  );
  const [busyId, setBusyId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const visible = useMemo(() => {
    if (!links) return [];
    return links.filter((link) => (showArchived ? link.isArchived : !link.isArchived));
  }, [links, showArchived]);
  const archivedCount = links?.filter((link) => link.isArchived).length ?? 0;

  const toggleArchive = async (link: RepositoryExternalLink) => {
    setBusyId(link.id);
    setActionError(null);
    try {
      const updated = link.isArchived
        ? await api.files.links.restore(link.id, { rowVersion: link.rowVersion })
        : await api.files.links.archive(link.id, { rowVersion: link.rowVersion });
      onChanged(updated);
    } catch (caught) {
      setActionError(describeApiError(caught, "The link could not be updated."));
      if (isStaleVersionError(caught)) onReload();
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section className="rounded-2xl border border-asquare-border bg-asquare-panel p-5 shadow-card">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-start gap-2.5">
          <span className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-asquare-primary/10 text-asquare-primary">
            <FiLink aria-hidden />
          </span>
          <div>
            <h2 className="text-sm font-semibold text-primary">
              {REPOSITORY_CONTENT.links.title}
            </h2>
            <p className="mt-0.5 max-w-xl text-xs text-subtle">
              {REPOSITORY_CONTENT.links.sub}
            </p>
          </div>
        </div>
        <button
          type="button"
          onClick={() => setEditing("new")}
          className="inline-flex min-h-9 cursor-pointer items-center gap-1.5 rounded-lg bg-asquare-primary px-3 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600"
        >
          <FiPlus aria-hidden /> {REPOSITORY_CONTENT.links.add}
        </button>
      </div>

      {error && (
        <div className="mt-4">
          <Notice tone="error">{error}</Notice>
        </div>
      )}
      {actionError && (
        <div className="mt-4">
          <Notice tone="error">{actionError}</Notice>
        </div>
      )}

      {loading && !links ? (
        <div className="mt-4 space-y-2" aria-busy="true" aria-label="Loading links">
          {Array.from({ length: 2 }, (_, index) => (
            <div
              key={index}
              className="h-14 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
            />
          ))}
        </div>
      ) : visible.length === 0 ? (
        <p className="mt-4 text-xs text-subtle">
          {showArchived
            ? REPOSITORY_CONTENT.links.archivedEmpty
            : REPOSITORY_CONTENT.links.empty.body}
        </p>
      ) : (
        <ul className="mt-4 space-y-2">
          {visible.map((link) => {
            const mayManage = canManageExternalLink(permissions, link);
            const busy = busyId === link.id;
            return (
              <li
                key={link.id}
                className="flex flex-wrap items-start justify-between gap-3 rounded-xl border border-asquare-border px-3.5 py-3"
              >
                <div className="min-w-0 flex-1">
                  <span className="inline-flex flex-wrap items-center gap-2">
                    <a
                      href={link.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex min-w-0 items-center gap-1.5 font-semibold text-primary hover:text-asquare-primary hover:underline"
                    >
                      <span className="truncate">{link.displayName}</span>
                      <FiExternalLink aria-hidden className="shrink-0 text-subtle" />
                    </a>
                    <Badge tone="slate">
                      {REPOSITORY_CONTENT.linkKind.options[link.kind]}
                    </Badge>
                    <Badge tone="slate">
                      {link.visibilityChannel === "Department"
                        ? `${REPOSITORY_CONTENT.visibility.channelLabel.Department}: ${seededDepartmentLabel(link.visibilityDepartmentId)}`
                        : REPOSITORY_CONTENT.visibility.channelLabel[link.visibilityChannel]}
                    </Badge>
                    {link.isArchived && <Badge tone="slate">Archived</Badge>}
                  </span>
                  <p className="mt-0.5 truncate text-[11px] text-subtle">
                    {hostnameOf(link.url)}
                  </p>
                  {link.description && (
                    <p className="mt-1 text-subtle">{link.description}</p>
                  )}
                  <p className="mt-1 text-[11px] text-subtle">
                    Added by {nameOf(link.ownerEmployeeId)} ·{" "}
                    {formatInstant(link.createdAt)}
                  </p>
                </div>
                {mayManage && (
                  <div className="flex shrink-0 items-center gap-1.5">
                    {!link.isArchived && (
                      <button
                        type="button"
                        className={buttonClass}
                        disabled={busy}
                        onClick={() => setEditing(link)}
                        aria-label={`Edit ${link.displayName}`}
                      >
                        <FiEdit2 aria-hidden />
                      </button>
                    )}
                    <button
                      type="button"
                      className={buttonClass}
                      disabled={busy}
                      onClick={() => toggleArchive(link)}
                      aria-label={
                        link.isArchived
                          ? `Restore ${link.displayName}`
                          : `Archive ${link.displayName}`
                      }
                    >
                      {link.isArchived ? (
                        <FiRotateCcw aria-hidden />
                      ) : (
                        <FiArchive aria-hidden />
                      )}
                    </button>
                  </div>
                )}
              </li>
            );
          })}
        </ul>
      )}

      {links && links.length > 0 && (
        <button
          type="button"
          onClick={() => setShowArchived((value) => !value)}
          className="mt-3 cursor-pointer text-[11px] font-semibold text-subtle underline-offset-2 hover:text-primary hover:underline"
        >
          {showArchived ? "Show active links" : `Show archived (${archivedCount})`}
        </button>
      )}

      {editing && (
        <ExternalLinkFormDialog
          editing={editing === "new" ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={(saved) => {
            setEditing(null);
            onChanged(saved);
          }}
        />
      )}
    </section>
  );
}
