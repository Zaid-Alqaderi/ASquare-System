"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import {
  api,
  CONFLICT_MESSAGE,
  describeApiError,
  isStaleVersionError,
} from "@/shared/lib/api";
import type { CareerOpportunityDetail } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { CareerOpportunityFormDialog } from "./CareerOpportunityFormDialog";

const engagementLabel: Record<string, string> = {
  internship: "Internship",
  "full-time": "Full-time",
  "part-time": "Part-time",
  contract: "Contract",
};

const statusTone: Record<string, "slate" | "teal" | "amber" | "red"> = {
  Draft: "slate",
  Open: "teal",
  Closed: "amber",
  Archived: "red",
};

function Field({ label, value }: { label: string; value: string | null }) {
  return (
    <div>
      <dt className="text-subtle">{label}</dt>
      <dd className="mt-0.5 whitespace-pre-wrap break-words font-medium text-primary">
        {value || "-"}
      </dd>
    </div>
  );
}

export function CareerOpportunityDetailModal({
  initial,
  onClose,
  onChanged,
  onDeleted,
}: {
  initial: CareerOpportunityDetail;
  onClose: () => void;
  onChanged: (detail: CareerOpportunityDetail) => void;
  onDeleted: (opportunityId: string) => void;
}) {
  const [opportunity, setOpportunity] = useState(initial);
  const [editing, setEditing] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const accept = (updated: CareerOpportunityDetail) => {
    setOpportunity(updated);
    onChanged(updated);
  };

  const refresh = async () => {
    try {
      const fresh = await api.careers.byId(opportunity.id);
      if (fresh) accept(fresh);
    } catch {
      /* keep the message already on screen */
    }
  };

  const remove = async () => {
    if (
      !window.confirm(
        `Delete "${opportunity.title}"? It will be removed from the public careers page immediately.`,
      )
    ) {
      return;
    }

    setDeleting(true);
    setError(null);
    try {
      await api.careers.archive(opportunity.id, opportunity.rowVersion);
      onDeleted(opportunity.id);
      onClose();
    } catch (caught) {
      if (isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
        await refresh();
      } else {
        setError(
          describeApiError(caught, "The opportunity could not be deleted."),
        );
      }
    } finally {
      setDeleting(false);
    }
  };

  if (editing) {
    return (
      <CareerOpportunityFormDialog
        mode="edit"
        opportunity={opportunity}
        onClose={() => setEditing(false)}
        onSaved={(updated) => {
          accept(updated);
          setEditing(false);
        }}
      />
    );
  }

  return (
    <Modal
      wide
      onClose={onClose}
      title={
        <span className="flex flex-wrap items-center gap-2">
          {opportunity.title}
          <Badge tone={statusTone[opportunity.status]} dot>
            {opportunity.status}
          </Badge>
        </span>
      }
    >
      <div className="mt-4 space-y-5 text-xs">
        {error && <Notice tone="error">{error}</Notice>}

        {opportunity.canManage && (
          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              disabled={deleting}
              onClick={() => setEditing(true)}
              className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
            >
              Edit
            </button>
            <button
              type="button"
              disabled={deleting}
              onClick={() => void remove()}
              className="rounded-lg border border-asquare-destructive px-4 py-2 font-semibold text-asquare-destructive hover:bg-asquare-destructive/10 disabled:opacity-50"
            >
              {deleting ? "Deleting..." : "Delete"}
            </button>
          </div>
        )}

        <dl className="grid gap-4 sm:grid-cols-2">
          <Field label="Department" value={opportunity.departmentName} />
          <Field
            label="Engagement"
            value={engagementLabel[opportunity.engagementType]}
          />
          <Field
            label="Deadline"
            value={
              opportunity.deadline ? formatInstant(opportunity.deadline) : null
            }
          />
          <Field label="Display order" value={String(opportunity.displayOrder)} />
          <Field
            label="Published"
            value={
              opportunity.publishedAt
                ? formatInstant(opportunity.publishedAt)
                : null
            }
          />
          <Field label="Public URL" value={`/careers/${opportunity.slug}/apply`} />
        </dl>

        <dl className="grid gap-4">
          <Field label="Summary" value={opportunity.summary} />
          <Field label="Description" value={opportunity.description} />
        </dl>

        <section>
          <h3 className="mb-2 font-semibold text-primary">Skills</h3>
          {opportunity.skills.length === 0 ? (
            <p className="text-subtle">No skills listed.</p>
          ) : (
            <div className="flex flex-wrap gap-1.5">
              {opportunity.skills.map((skill) => (
                <Badge key={skill} tone="slate">
                  {skill}
                </Badge>
              ))}
            </div>
          )}
        </section>
      </div>
    </Modal>
  );
}
