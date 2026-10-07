"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import {
  api,
  CONFLICT_MESSAGE,
  describeApiError,
  isStaleVersionError,
} from "@/shared/lib/api";
import type {
  VendorDepartmentCapabilities,
  VendorDetail,
} from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { statusTone, vendorActions } from "../utils/vendor-actions.utils";
import { VendorFormDialog } from "./VendorFormDialog";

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

export function VendorDetailDrawer({
  initial,
  capabilities,
  onClose,
  onChanged,
}: {
  initial: VendorDetail;
  capabilities: VendorDepartmentCapabilities;
  onClose: () => void;
  onChanged: (detail: VendorDetail) => void;
}) {
  const [vendor, setVendor] = useState(initial);
  const [busy, setBusy] = useState<"archive" | "restore" | null>(null);
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const actions = vendorActions(capabilities, vendor);

  const accept = (updated: VendorDetail) => {
    setVendor(updated);
    onChanged(updated);
  };

  const refresh = async () => {
    try {
      const fresh = await api.vendors.byId(vendor.id);
      if (fresh) accept(fresh);
    } catch {
      /* keep the message already on screen */
    }
  };

  const lifecycle = async (action: "archive" | "restore") => {
    setBusy(action);
    setError(null);
    setNotice(null);
    try {
      accept(await api.vendors[action](vendor.id, vendor.rowVersion));
      setNotice(action === "archive" ? "Vendor archived." : "Vendor restored.");
    } catch (caught) {
      if (isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
        await refresh();
      } else {
        setError(
          describeApiError(caught, `The vendor could not be ${action}d.`),
        );
      }
    } finally {
      setBusy(null);
    }
  };

  if (editing) {
    return (
      <VendorFormDialog
        vendor={vendor}
        departmentId={vendor.departmentId}
        onClose={() => setEditing(false)}
        onSaved={(updated) => {
          accept(updated);
          setEditing(false);
          setNotice("Vendor saved.");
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
          {vendor.displayName}
          <Badge tone={statusTone[vendor.status]} dot>
            {vendor.status}
          </Badge>
          {vendor.isArchived && <Badge tone="amber">Archived</Badge>}
        </span>
      }
    >
      <div className="mt-4 space-y-5 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        {notice && <Notice tone="info">{notice}</Notice>}

        {(actions.edit || actions.archive || actions.restore) && (
          <div className="flex flex-wrap gap-2">
            {actions.edit && (
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => setEditing(true)}
                className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
              >
                Edit
              </button>
            )}
            {actions.archive && (
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void lifecycle("archive")}
                className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
              >
                {busy === "archive" ? "Archiving..." : "Archive"}
              </button>
            )}
            {actions.restore && (
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void lifecycle("restore")}
                className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
              >
                {busy === "restore" ? "Restoring..." : "Restore"}
              </button>
            )}
            {vendor.isArchived && capabilities.canManage && (
              <span className="self-center text-subtle">
                Restore the vendor to edit it.
              </span>
            )}
          </div>
        )}

        <dl className="grid gap-4 sm:grid-cols-2">
          <Field label="Category" value={vendor.category} />
          <Field label="Address" value={vendor.address} />
          <Field label="Created" value={formatInstant(vendor.createdAt)} />
          <Field label="Updated" value={formatInstant(vendor.updatedAt)} />
          {vendor.archivedAt && (
            <Field label="Archived" value={formatInstant(vendor.archivedAt)} />
          )}
        </dl>
        <dl className="grid gap-4">
          <Field label="Description" value={vendor.description} />
          <Field label="Internal notes" value={vendor.internalNotes} />
        </dl>

        <section>
          <h3 className="mb-2 font-semibold text-primary">Contacts</h3>
          {vendor.contacts.length === 0 ? (
            <p className="text-subtle">No contacts.</p>
          ) : (
            <ul className="space-y-2">
              {vendor.contacts.map((contact) => (
                <li
                  key={contact.id}
                  className="rounded-lg border border-asquare-border p-2.5"
                >
                  <p className="flex items-center gap-2 font-medium text-primary">
                    {contact.fullName}
                    {contact.isPrimary && <Badge tone="teal">Primary</Badge>}
                  </p>
                  <p className="text-subtle">
                    {[contact.jobTitle, contact.email, contact.phoneNumber]
                      .filter(Boolean)
                      .join(" - ") || "-"}
                  </p>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section>
          <h3 className="mb-2 font-semibold text-primary">Services</h3>
          {vendor.serviceOfferings.length === 0 ? (
            <p className="text-subtle">No services listed.</p>
          ) : (
            <ul className="space-y-2">
              {vendor.serviceOfferings.map((offering) => (
                <li
                  key={offering.id}
                  className="rounded-lg border border-asquare-border p-2.5"
                >
                  <p className="font-medium text-primary">
                    {offering.serviceName}
                  </p>
                  {offering.description && (
                    <p className="text-subtle">{offering.description}</p>
                  )}
                </li>
              ))}
            </ul>
          )}
        </section>

        <section>
          <h3 className="mb-2 font-semibold text-primary">Links</h3>
          {vendor.links.length === 0 ? (
            <p className="text-subtle">No links.</p>
          ) : (
            <ul className="space-y-2">
              {vendor.links.map((link) => (
                <li
                  key={link.id}
                  className="flex flex-wrap items-center gap-2 rounded-lg border border-asquare-border p-2.5"
                >
                  <Badge tone="slate">{link.linkType}</Badge>
                  <a
                    href={link.url}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="break-all text-asquare-accent hover:underline"
                  >
                    {link.url}
                  </a>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </Modal>
  );
}
