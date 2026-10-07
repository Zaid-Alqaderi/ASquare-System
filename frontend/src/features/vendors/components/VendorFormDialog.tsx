"use client";

import { useState, type ReactNode } from "react";
import {
  api,
  CONFLICT_MESSAGE,
  describeApiError,
  isStaleVersionError,
  VENDOR_STATUSES,
} from "@/shared/lib/api";
import type { VendorDetail, VendorStatus } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  emptyContact,
  emptyLink,
  emptyOffering,
  toCreateInput,
  toUpdateInput,
  toVendorForm,
  validateVendorForm,
  type VendorForm,
} from "../utils/vendor-actions.utils";

const inputClass =
  "mt-1 w-full rounded-lg border border-asquare-border-strong bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary";

const smallButton =
  "rounded border border-asquare-input px-2.5 py-1 text-xs font-semibold text-primary hover:bg-asquare-primary/10";

function TextField({
  label,
  value,
  onChange,
  maxLength,
  multiline = false,
  required = false,
  type = "text",
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  maxLength: number;
  multiline?: boolean;
  required?: boolean;
  type?: string;
}) {
  return (
    <label className="block font-medium text-primary">
      {label}
      {required && <span className="text-asquare-destructive"> *</span>}
      {multiline ? (
        <textarea
          required={required}
          rows={3}
          maxLength={maxLength}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          className={inputClass}
        />
      ) : (
        <input
          required={required}
          type={type}
          maxLength={maxLength}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          className={inputClass}
        />
      )}
    </label>
  );
}

function Section({
  title,
  onAdd,
  children,
}: {
  title: string;
  onAdd: () => void;
  children: ReactNode;
}) {
  return (
    <section className="rounded-xl border border-asquare-border bg-asquare-muted p-4">
      <div className="mb-2 flex items-center justify-between">
        <h3 className="font-semibold text-primary">{title}</h3>
        <button type="button" onClick={onAdd} className={smallButton}>
          Add
        </button>
      </div>
      <div className="space-y-3">{children}</div>
    </section>
  );
}

/**
 * Create (vendor = null) or fully replace a vendor. Removing a row here soft-removes it on save.
 * `departmentId` is only used on create — a vendor's department is fixed once created.
 */
export function VendorFormDialog({
  vendor,
  departmentId,
  onClose,
  onSaved,
}: {
  vendor: VendorDetail | null;
  departmentId: string;
  onClose: () => void;
  onSaved: (detail: VendorDetail) => void;
}) {
  const [current, setCurrent] = useState(vendor);
  const [form, setForm] = useState<VendorForm>(() => toVendorForm(vendor));
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const set = <K extends keyof VendorForm>(key: K, value: VendorForm[K]) =>
    setForm((prev) => ({ ...prev, [key]: value }));

  const updateAt = <K extends "contacts" | "serviceOfferings" | "links">(
    key: K,
    index: number,
    patch: Partial<VendorForm[K][number]>,
  ) =>
    setForm((prev) => ({
      ...prev,
      [key]: prev[key].map((row, i) =>
        i === index ? { ...row, ...patch } : row,
      ),
    }));

  const removeAt = (
    key: "contacts" | "serviceOfferings" | "links",
    index: number,
  ) =>
    setForm((prev) => ({
      ...prev,
      [key]: prev[key].filter((_, i) => i !== index),
    }));

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const problem = validateVendorForm(form);
    if (problem) {
      setError(problem);
      return;
    }
    setSaving(true);
    setError(null);
    try {
      const saved = current
        ? await api.vendors.update(
            current.id,
            toUpdateInput(form, current.rowVersion),
          )
        : await api.vendors.create(toCreateInput(form, departmentId));
      onSaved(saved);
    } catch (caught) {
      if (current && isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
        try {
          const fresh = await api.vendors.byId(current.id);
          if (fresh) {
            setCurrent(fresh);
            setForm(toVendorForm(fresh));
          }
        } catch {
          /* keep the message already on screen */
        }
      } else {
        setError(describeApiError(caught, "The vendor could not be saved."));
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      wide
      onClose={onClose}
      title={current ? `Edit ${current.displayName}` : "Add vendor"}
    >
      <form onSubmit={submit} className="mt-4 space-y-4 text-xs">
        {error && <Notice tone="error">{error}</Notice>}

        <div className="grid gap-3 sm:grid-cols-2">
          <TextField
            label="Name"
            required
            maxLength={255}
            value={form.displayName}
            onChange={(value) => set("displayName", value)}
          />
          <TextField
            label="Category"
            required
            maxLength={128}
            value={form.category}
            onChange={(value) => set("category", value)}
          />
          <label className="block font-medium text-primary">
            Status
            <select
              required
              value={form.status}
              onChange={(event) =>
                set("status", event.target.value as VendorStatus)
              }
              className={inputClass}
            >
              {VENDOR_STATUSES.map((status) => (
                <option key={status} value={status}>
                  {status}
                </option>
              ))}
            </select>
          </label>
          <TextField
            label="Address"
            maxLength={1000}
            value={form.address}
            onChange={(value) => set("address", value)}
          />
        </div>
        <TextField
          label="Description"
          multiline
          maxLength={4000}
          value={form.description}
          onChange={(value) => set("description", value)}
        />
        <TextField
          label="Internal notes"
          multiline
          maxLength={4000}
          value={form.internalNotes}
          onChange={(value) => set("internalNotes", value)}
        />

        <Section
          title="Contacts"
          onAdd={() => set("contacts", [...form.contacts, emptyContact()])}
        >
          {form.contacts.length === 0 && (
            <p className="text-subtle">No contacts.</p>
          )}
          {form.contacts.map((contact, index) => (
            <div
              key={contact.id ?? `new-${index}`}
              className="grid gap-2 rounded-lg border border-asquare-border bg-asquare-panel p-3 sm:grid-cols-2"
            >
              <TextField
                label="Full name"
                required
                maxLength={255}
                value={contact.fullName}
                onChange={(value) =>
                  updateAt("contacts", index, { fullName: value })
                }
              />
              <TextField
                label="Job title"
                maxLength={255}
                value={contact.jobTitle}
                onChange={(value) =>
                  updateAt("contacts", index, { jobTitle: value })
                }
              />
              <TextField
                label="Email"
                type="email"
                maxLength={320}
                value={contact.email}
                onChange={(value) =>
                  updateAt("contacts", index, { email: value })
                }
              />
              <TextField
                label="Phone"
                maxLength={64}
                value={contact.phoneNumber}
                onChange={(value) =>
                  updateAt("contacts", index, { phoneNumber: value })
                }
              />
              <div className="flex items-center justify-between sm:col-span-2">
                <label className="flex items-center gap-2 font-medium text-primary">
                  <input
                    type="checkbox"
                    checked={contact.isPrimary}
                    onChange={(event) => {
                      const checked = event.target.checked;
                      setForm((prev) => ({
                        ...prev,
                        contacts: prev.contacts.map((row, i) => ({
                          ...row,
                          isPrimary:
                            i === index
                              ? checked
                              : checked
                                ? false
                                : row.isPrimary,
                        })),
                      }));
                    }}
                  />
                  Primary contact
                </label>
                <button
                  type="button"
                  onClick={() => removeAt("contacts", index)}
                  className={smallButton}
                >
                  Remove
                </button>
              </div>
            </div>
          ))}
        </Section>

        <Section
          title="Services"
          onAdd={() =>
            set("serviceOfferings", [...form.serviceOfferings, emptyOffering()])
          }
        >
          {form.serviceOfferings.length === 0 && (
            <p className="text-subtle">No services.</p>
          )}
          {form.serviceOfferings.map((offering, index) => (
            <div
              key={offering.id ?? `new-${index}`}
              className="grid gap-2 rounded-lg border border-asquare-border bg-asquare-panel p-3"
            >
              <TextField
                label="Service"
                required
                maxLength={255}
                value={offering.serviceName}
                onChange={(value) =>
                  updateAt("serviceOfferings", index, { serviceName: value })
                }
              />
              <TextField
                label="Description"
                multiline
                maxLength={4000}
                value={offering.description}
                onChange={(value) =>
                  updateAt("serviceOfferings", index, { description: value })
                }
              />
              <div className="text-right">
                <button
                  type="button"
                  onClick={() => removeAt("serviceOfferings", index)}
                  className={smallButton}
                >
                  Remove
                </button>
              </div>
            </div>
          ))}
        </Section>

        <Section
          title="Links"
          onAdd={() => set("links", [...form.links, emptyLink()])}
        >
          {form.links.length === 0 && <p className="text-subtle">No links.</p>}
          {form.links.map((link, index) => (
            <div
              key={link.id ?? `new-${index}`}
              className="grid gap-2 rounded-lg border border-asquare-border bg-asquare-panel p-3 sm:grid-cols-[160px_1fr_auto] sm:items-end"
            >
              <TextField
                label="Type"
                required
                maxLength={64}
                value={link.linkType}
                onChange={(value) =>
                  updateAt("links", index, { linkType: value })
                }
              />
              <TextField
                label="URL (https)"
                required
                type="url"
                maxLength={2048}
                value={link.url}
                onChange={(value) => updateAt("links", index, { url: value })}
              />
              <button
                type="button"
                onClick={() => removeAt("links", index)}
                className={smallButton}
              >
                Remove
              </button>
            </div>
          ))}
        </Section>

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
            disabled={saving}
            className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
          >
            {saving ? "Saving..." : current ? "Save changes" : "Create vendor"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
