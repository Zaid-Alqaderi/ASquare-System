"use client";

import { useMemo, useState } from "react";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  api,
  CAREER_ENGAGEMENT_TYPES,
  CONFLICT_MESSAGE,
  describeApiError,
  isStaleVersionError,
} from "@/shared/lib/api";
import type {
  CareerEngagementType,
  CareerManagementCapabilities,
  CareerOpportunityDetail,
  PublishedCareerOpportunity,
} from "@/shared/lib/api";

const inputClass =
  "mt-1 w-full rounded-lg border border-asquare-border-strong bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary";

const engagementLabels: Record<CareerEngagementType, string> = {
  internship: "Internship",
  "full-time": "Full-time",
  "part-time": "Part-time",
  contract: "Contract",
};

function slugify(value: string) {
  return value
    .normalize("NFKD")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 100)
    .replace(/-+$/g, "");
}

type CareerOpportunityFormDialogProps =
  | {
      mode: "create";
      capabilities: CareerManagementCapabilities;
      onClose: () => void;
      onPublished: (opportunity: PublishedCareerOpportunity) => void;
    }
  | {
      mode: "edit";
      opportunity: CareerOpportunityDetail;
      onClose: () => void;
      onSaved: (opportunity: CareerOpportunityDetail) => void;
    };

function toLocalDateTimeInput(value: string | null) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "";
  const pad = (part: number) => String(part).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export function CareerOpportunityFormDialog(
  props: CareerOpportunityFormDialogProps,
) {
  const { onClose } = props;
  const existing = props.mode === "edit" ? props.opportunity : null;
  const departments =
    props.mode === "create" ? props.capabilities.departments : [];

  const [departmentId, setDepartmentId] = useState(
    existing?.departmentId ?? departments[0]?.id ?? "",
  );
  const [title, setTitle] = useState(existing?.title ?? "");
  const [slug, setSlug] = useState(existing?.slug ?? "");
  const [slugEdited, setSlugEdited] = useState(existing !== null);
  const [summary, setSummary] = useState(existing?.summary ?? "");
  const [description, setDescription] = useState(existing?.description ?? "");
  const [engagementType, setEngagementType] = useState<CareerEngagementType>(
    existing?.engagementType ?? "full-time",
  );
  const [deadline, setDeadline] = useState(
    toLocalDateTimeInput(existing?.deadline ?? null),
  );
  const [displayOrder, setDisplayOrder] = useState(
    String(existing?.displayOrder ?? 0),
  );
  const [skillsText, setSkillsText] = useState(
    existing?.skills.join("\n") ?? "",
  );
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const skills = useMemo(
    () =>
      skillsText
        .split(/\r?\n/)
        .map((skill) => skill.trim())
        .filter(Boolean),
    [skillsText],
  );

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const order = Number(displayOrder);
    if (!Number.isInteger(order) || order < 0) {
      setError("Display order must be a whole number of zero or greater.");
      return;
    }

    if (new Set(skills.map((skill) => skill.toLowerCase())).size !== skills.length) {
      setError("Skills cannot contain duplicates.");
      return;
    }

    setSaving(true);
    setError(null);
    try {
      if (props.mode === "edit") {
        const saved = await api.careers.update(props.opportunity.id, {
          rowVersion: props.opportunity.rowVersion,
          title,
          slug,
          summary,
          description,
          engagementType,
          deadline: deadline ? new Date(deadline).toISOString() : null,
          displayOrder: order,
          skills,
        });
        props.onSaved(saved);
        return;
      }

      const published = await api.careers.createPublished({
        departmentId,
        title,
        slug,
        summary,
        description,
        engagementType,
        deadline: deadline ? new Date(deadline).toISOString() : null,
        displayOrder: order,
        skills,
      });
      props.onPublished(published);
    } catch (caught) {
      if (isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
      } else {
        setError(
          describeApiError(
            caught,
            props.mode === "edit"
              ? "The career opportunity could not be saved."
              : "The career opportunity could not be published.",
          ),
        );
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      wide
      onClose={onClose}
      title={
        props.mode === "edit" ? "Edit career opportunity" : "Add career opportunity"
      }
    >
      <form onSubmit={submit} className="mt-4 space-y-4 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        <Notice tone="info">
          {props.mode === "edit"
            ? "Changes are visible on the public careers page immediately."
            : "Saving publishes the opportunity immediately on the public careers page. All fields can be reviewed here before publishing."}
        </Notice>

        <div className="grid gap-3 sm:grid-cols-2">
          <label className="font-medium text-primary">
            Department <span className="text-asquare-destructive">*</span>
            {props.mode === "edit" ? (
              <input
                disabled
                value={props.opportunity.departmentName}
                className={`${inputClass} disabled:opacity-60`}
              />
            ) : (
              <select
                required
                value={departmentId}
                onChange={(event) => setDepartmentId(event.target.value)}
                className={inputClass}
              >
                {departments.map((department) => (
                  <option key={department.id} value={department.id}>
                    {department.name}
                  </option>
                ))}
              </select>
            )}
          </label>

          <label className="font-medium text-primary">
            Engagement type <span className="text-asquare-destructive">*</span>
            <select
              required
              value={engagementType}
              onChange={(event) =>
                setEngagementType(event.target.value as CareerEngagementType)
              }
              className={inputClass}
            >
              {CAREER_ENGAGEMENT_TYPES.map((value) => (
                <option key={value} value={value}>
                  {engagementLabels[value]}
                </option>
              ))}
            </select>
          </label>
        </div>

        <label className="block font-medium text-primary">
          Title <span className="text-asquare-destructive">*</span>
          <input
            required
            maxLength={160}
            value={title}
            onChange={(event) => {
              const value = event.target.value;
              setTitle(value);
              if (!slugEdited) setSlug(slugify(value));
            }}
            className={inputClass}
          />
        </label>

        <label className="block font-medium text-primary">
          Public URL slug <span className="text-asquare-destructive">*</span>
          <input
            required
            maxLength={100}
            pattern="[a-z0-9]+(?:-[a-z0-9]+)*"
            value={slug}
            onChange={(event) => {
              setSlugEdited(true);
              setSlug(event.target.value.toLowerCase());
            }}
            placeholder="software-engineer"
            className={inputClass}
          />
          <span className="mt-1 block font-normal text-subtle">
            Used in /careers/{slug || "your-opportunity"}/apply.
          </span>
        </label>

        <label className="block font-medium text-primary">
          Summary <span className="text-asquare-destructive">*</span>
          <textarea
            required
            rows={3}
            maxLength={500}
            value={summary}
            onChange={(event) => setSummary(event.target.value)}
            className={inputClass}
          />
          <span className="mt-1 block text-right font-normal text-subtle">
            {summary.length}/500
          </span>
        </label>

        <label className="block font-medium text-primary">
          Full description <span className="text-asquare-destructive">*</span>
          <textarea
            required
            rows={7}
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            className={inputClass}
          />
        </label>

        <div className="grid gap-3 sm:grid-cols-2">
          <label className="font-medium text-primary">
            Application deadline
            <input
              type="datetime-local"
              value={deadline}
              onChange={(event) => setDeadline(event.target.value)}
              className={inputClass}
            />
            <span className="mt-1 block font-normal text-subtle">
              Optional; interpreted in your local time and stored as UTC.
            </span>
          </label>

          <label className="font-medium text-primary">
            Display order
            <input
              required
              type="number"
              min={0}
              step={1}
              value={displayOrder}
              onChange={(event) => setDisplayOrder(event.target.value)}
              className={inputClass}
            />
            <span className="mt-1 block font-normal text-subtle">
              Lower numbers appear first on the public page.
            </span>
          </label>
        </div>

        <label className="block font-medium text-primary">
          Skills
          <textarea
            rows={5}
            value={skillsText}
            onChange={(event) => setSkillsText(event.target.value)}
            placeholder={"Next.js\nTypeScript\nMentorship"}
            className={inputClass}
          />
          <span className="mt-1 block font-normal text-subtle">
            One skill per line, up to 50 skills.
          </span>
        </label>

        <div className="flex justify-end gap-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={
              saving || (props.mode === "create" && departments.length === 0)
            }
            className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
          >
            {props.mode === "edit"
              ? saving
                ? "Saving..."
                : "Save changes"
              : saving
                ? "Publishing..."
                : "Publish opportunity"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
