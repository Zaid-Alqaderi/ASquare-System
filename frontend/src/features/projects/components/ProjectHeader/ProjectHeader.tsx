"use client";

import { useRef, useState } from "react";
import { Badge, AvatarStack, ProfileAvatarLink, UserAvatar } from "@/shared/components/ui";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProjectOverview } from "@/shared/lib/api";
import { useToast } from "@/shared/providers";
import {
  HEADER_AVATAR_STACK_MAX,
  PROJECT_STATUS_LABEL,
  PROJECT_STATUS_TONE,
} from "../../config";

/** Sticky page header: name (inline-editable for a Manager), status badge, owner avatar, member avatar stack. */
export function ProjectHeader({
  overview,
  onChanged,
}: {
  overview: ProjectOverview;
  onChanged: () => Promise<void> | void;
}) {
  const { project, members, canManage } = overview;
  const canRename = canManage;
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(project.name);
  const [saving, setSaving] = useState(false);
  const [lifecycleAction, setLifecycleAction] = useState<
    "cancel" | "archive" | "restore" | null
  >(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const { show: showToast } = useToast();

  const startEditing = () => {
    if (!canRename) return;
    setDraft(project.name);
    setEditing(true);
    requestAnimationFrame(() => inputRef.current?.select());
  };

  const commit = async () => {
    const trimmed = draft.trim();
    if (!trimmed || trimmed === project.name) {
      setEditing(false);
      return;
    }
    setSaving(true);
    try {
      await api.projects.rename(project.id, trimmed, project.rowVersion);
      await onChanged();
      setEditing(false);
    } catch (caught) {
      showToast(describeApiError(caught, "Could not rename the project."), "error");
    } finally {
      setSaving(false);
    }
  };

  const changeLifecycle = async (action: "cancel" | "archive" | "restore") => {
    const description =
      action === "cancel"
        ? "Cancel this project? Its history will be preserved."
        : action === "archive"
          ? "Archive this project? You can restore it later."
          : "Restore this archived project?";
    if (!window.confirm(description)) return;

    setLifecycleAction(action);
    try {
      await api.projects[action](project.id, { rowVersion: project.rowVersion });
      await onChanged();
      showToast(
        action === "cancel"
          ? "Project cancelled."
          : action === "archive"
            ? "Project archived."
            : "Project restored.",
        "success",
      );
    } catch (caught) {
      showToast(describeApiError(caught, `Could not ${action} the project.`), "error");
    } finally {
      setLifecycleAction(null);
    }
  };

  return (
    <header className="sticky top-16 z-10 -mx-4 border-b border-asquare-border bg-asquare-surface-elevated/95 px-4 py-4 shadow-card backdrop-blur-xl md:-mx-8 md:px-8 2xl:-mx-10 2xl:px-10">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="flex min-w-0 items-center gap-3">
          {editing ? (
            <input
              ref={inputRef}
              value={draft}
              disabled={saving}
              onChange={(event) => setDraft(event.target.value)}
              onBlur={commit}
              onKeyDown={(event) => {
                if (event.key === "Enter") {
                  event.preventDefault();
                  void commit();
                }
                if (event.key === "Escape") {
                  setDraft(project.name);
                  setEditing(false);
                }
              }}
              autoFocus
              className="min-w-0 flex-1 rounded-lg border border-asquare-input bg-asquare-bg px-2 py-1 text-xl font-semibold text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
            />
          ) : (
            <h1
              className={`truncate text-xl font-semibold text-primary ${
                canRename
                  ? "cursor-text rounded-lg px-1 -mx-1 hover:bg-asquare-primary/10"
                  : ""
              }`}
              onClick={startEditing}
              title={canRename ? "Click to rename" : undefined}
            >
              {project.name}
            </h1>
          )}
          <Badge tone={PROJECT_STATUS_TONE[project.status]} dot>
            {PROJECT_STATUS_LABEL[project.status]}
          </Badge>
        </div>

        <div className="flex min-w-0 flex-wrap items-center justify-end gap-2 sm:gap-4">
          <div className="flex items-center gap-2">
            <ProfileAvatarLink employeeId={project.owner.employeeId}>
              <UserAvatar
                name={project.owner.name}
                employeeId={project.owner.employeeId}
                size="sm"
                showStatus={false}
              />
            </ProfileAvatarLink>
            <span className="hidden text-xs text-muted sm:inline">
              {project.owner.name}
            </span>
          </div>
          <AvatarStack people={members} max={HEADER_AVATAR_STACK_MAX} />
          {canManage && (
            <div className="flex flex-wrap items-center gap-2">
              {project.status !== "Cancelled" && (
                <button
                  type="button"
                  disabled={lifecycleAction !== null}
                  onClick={() => void changeLifecycle("cancel")}
                  className="min-h-9 rounded-lg border border-red-300 px-3 text-xs font-semibold text-red-700 hover:bg-red-50 disabled:opacity-50"
                >
                  {lifecycleAction === "cancel" ? "Cancelling..." : "Cancel project"}
                </button>
              )}
              <button
                type="button"
                disabled={lifecycleAction !== null}
                onClick={() =>
                  void changeLifecycle(project.archivedAt ? "restore" : "archive")
                }
                className="min-h-9 rounded-lg border border-asquare-input px-3 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
              >
                {lifecycleAction
                  ? lifecycleAction === "archive"
                    ? "Archiving..."
                    : lifecycleAction === "restore"
                      ? "Restoring..."
                      : project.archivedAt
                        ? "Restore"
                        : "Archive"
                  : project.archivedAt
                    ? "Restore"
                    : "Archive"}
              </button>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}
