"use client";

import { useState, type FormEvent } from "react";
import { api, describeApiError, type ProjectSummary } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";

const fieldClass =
  "mt-1 min-h-10 w-full rounded-lg border border-asquare-input bg-asquare-panel px-3 text-sm text-primary outline-none focus:border-asquare-primary focus-visible:ring-2 focus-visible:ring-asquare-primary/40";

export function CreateProjectModal({
  onClose,
  onCreated,
}: {
  onClose: () => void;
  onCreated: (project: ProjectSummary) => void;
}) {
  const directory = useEmployeeDirectory();
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [ownerEmployeeId, setOwnerEmployeeId] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [startDate, setStartDate] = useState("");
  const [endDate, setEndDate] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      const project = await api.projects.create({
        name: name.trim(),
        description: description.trim() || null,
        ownerEmployeeId,
        departmentId: departmentId || null,
        startDate: startDate || null,
        endDate: endDate || null,
      });
      onCreated(project);
    } catch (caught) {
      setError(describeApiError(caught, "The project could not be created."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal title="New project" onClose={saving ? () => undefined : onClose}>
      <form onSubmit={(event) => void submit(event)} className="space-y-4 pt-4">
        {error && <Notice tone="error">{error}</Notice>}
        <label className="block text-xs font-semibold text-primary">
          Project name <span aria-hidden="true">*</span>
          <input
            autoFocus
            required
            maxLength={255}
            value={name}
            onChange={(event) => setName(event.target.value)}
            className={fieldClass}
          />
        </label>
        <label className="block text-xs font-semibold text-primary">
          Owner <span aria-hidden="true">*</span>
          <select
            required
            value={ownerEmployeeId}
            onChange={(event) => setOwnerEmployeeId(event.target.value)}
            disabled={directory.loading || directory.failed}
            className={`${fieldClass} disabled:cursor-not-allowed disabled:opacity-50`}
          >
            <option value="">Select an owner</option>
            {directory.people.map((person) => (
              <option key={person.employeeId} value={person.employeeId}>
                {person.displayName}
              </option>
            ))}
          </select>
        </label>
        <label className="block text-xs font-semibold text-primary">
          Description
          <textarea
            rows={3}
            maxLength={4000}
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            className={`${fieldClass} py-2`}
          />
        </label>
        <label className="block text-xs font-semibold text-primary">
          Department
          <select value={departmentId} onChange={(event) => setDepartmentId(event.target.value)} className={fieldClass}>
            <option value="">Company-wide</option>
            {SEEDED_DEPARTMENTS.map((department) => (
              <option key={department.id} value={department.id}>{department.label}</option>
            ))}
          </select>
        </label>
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block text-xs font-semibold text-primary">
            Start date
            <input type="date" value={startDate} onChange={(event) => setStartDate(event.target.value)} className={fieldClass} />
          </label>
          <label className="block text-xs font-semibold text-primary">
            End date
            <input type="date" min={startDate || undefined} value={endDate} onChange={(event) => setEndDate(event.target.value)} className={fieldClass} />
          </label>
        </div>
        <div className="flex justify-end gap-2 border-t border-asquare-border pt-4">
          <button type="button" disabled={saving} onClick={onClose} className="min-h-10 rounded-lg border border-asquare-input px-4 text-sm font-semibold text-primary disabled:opacity-50">Cancel</button>
          <button type="submit" disabled={saving || directory.loading || directory.failed} className="min-h-10 rounded-lg bg-asquare-primary px-4 text-sm font-semibold text-on-primary disabled:opacity-50">
            {saving ? "Creating..." : "Create project"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
