"use client";

import { useRef, useState } from "react";
import { Badge, AvatarStack, UserAvatar } from "@/shared/components/ui";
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
  onRenamed,
}: {
  overview: ProjectOverview;
  onRenamed: (name: string, rowVersion: string) => void;
}) {
  const { project, members, canManage } = overview;
  const canRename = canManage;
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(project.name);
  const [saving, setSaving] = useState(false);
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
      onRenamed(trimmed, project.rowVersion);
      setEditing(false);
    } catch (caught) {
      showToast(describeApiError(caught, "Could not rename the project."), "error");
    } finally {
      setSaving(false);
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

        <div className="flex shrink-0 items-center gap-4">
          <div className="flex items-center gap-2">
            <UserAvatar
              name={project.owner.name}
              initials={project.owner.initials ?? undefined}
              size="sm"
              showStatus={false}
            />
            <span className="hidden text-xs text-muted sm:inline">
              {project.owner.name}
            </span>
          </div>
          <AvatarStack people={members} max={HEADER_AVATAR_STACK_MAX} />
        </div>
      </div>
    </header>
  );
}
