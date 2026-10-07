"use client";

import { useCallback, useEffect, useState } from "react";
import { Badge, ForbiddenPage, Panel } from "@/shared/components/ui";
import { api, describeApiError, isForbiddenError } from "@/shared/lib/api";
import type {
  VendorDetail,
  VendorListResult,
  VendorSummary,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { useVendorCapabilities } from "@/shared/hooks/useVendorCapabilities";
import { statusTone, vendorActions } from "../utils/vendor-actions.utils";
import { VendorDetailDrawer } from "./VendorDetailDrawer";
import { VendorFormDialog } from "./VendorFormDialog";

const PAGE_SIZE = 25;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/**
 * Vendor Directory (D-012). One directory per department (one per HoD); the CEO and Administration may switch
 * between every department theirs, a Head of Department or employee only ever sees their own (D-042). What is
 * shown and offered follows the caller's capabilities for whichever department is currently selected.
 */
export default function Vendors() {
  const capabilities = useVendorCapabilities();
  const departments = capabilities?.departments ?? [];

  const [activeDepartmentId, setActiveDepartmentId] = useState<string | null>(
    null,
  );
  useEffect(() => {
    if (departments.length === 0) return;
    if (!departments.some((department) => department.departmentId === activeDepartmentId)) {
      setActiveDepartmentId(departments[0].departmentId);
    }
  }, [departments, activeDepartmentId]);

  const activeDepartment =
    departments.find(
      (department) => department.departmentId === activeDepartmentId,
    ) ?? null;
  const actions = vendorActions(activeDepartment);
  const canView = activeDepartment?.canView ?? false;

  const [includeArchived, setIncludeArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<VendorListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [forbidden, setForbidden] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);
  const [opening, setOpening] = useState<string | null>(null);
  const [selected, setSelected] = useState<VendorDetail | null>(null);
  const [creating, setCreating] = useState(false);

  useEffect(() => {
    setPage(1);
    setResult(null);
  }, [activeDepartmentId]);

  useEffect(() => {
    if (!canView || !activeDepartmentId) return;
    const controller = new AbortController();
    setLoading(true);
    api.vendors
      .list(
        {
          departmentId: activeDepartmentId,
          page,
          pageSize: PAGE_SIZE,
          includeArchived,
        },
        controller.signal,
      )
      .then((data) => {
        setResult(data);
        setError(null);
        setForbidden(false);
      })
      .catch((caught) => {
        if (isAbort(caught)) return;
        if (isForbiddenError(caught)) setForbidden(true);
        else setError(describeApiError(caught, "Vendors could not be loaded."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [canView, activeDepartmentId, page, includeArchived, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const open = async (item: VendorSummary) => {
    setOpening(item.id);
    setError(null);
    try {
      const detail = await api.vendors.byId(item.id);
      if (detail) setSelected(detail);
      else {
        setError("This vendor no longer exists or you cannot open it.");
        reload();
      }
    } catch (caught) {
      setError(describeApiError(caught, "The vendor could not be opened."));
    } finally {
      setOpening(null);
    }
  };

  const onChanged = useCallback(
    (detail: VendorDetail) => {
      setSelected(detail);
      reload();
    },
    [reload],
  );

  if (capabilities === null) {
    return (
      <Panel title="Vendors">
        <p className="p-6 text-xs text-subtle">Loading...</p>
      </Panel>
    );
  }

  if (departments.length === 0 || !canView || forbidden) {
    return (
      <ForbiddenPage
        title="Forbidden"
        message="You do not have access to any vendor directory. Ask the CEO for a committee permission if you need it."
      />
    );
  }

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;
  const columns = actions.open ? 6 : 5;
  const sub =
    departments.length > 1
      ? `${activeDepartment!.label} suppliers and partners.`
      : "Suppliers and partners used by the company.";

  return (
    <div className="space-y-6">
      <Panel
        title="Vendors"
        sub={sub}
        action={
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={reload}
              className="text-xs font-semibold text-asquare-accent hover:underline"
            >
              Refresh
            </button>
            {actions.create && (
              <button
                type="button"
                onClick={() => setCreating(true)}
                className="rounded-lg bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary hover:bg-asquare-primary-600"
              >
                Add vendor
              </button>
            )}
          </div>
        }
      >
        <div className="p-6">
          {departments.length > 1 && (
            <div className="mb-4 flex flex-wrap gap-2">
              {departments.map((department) => (
                <button
                  key={department.departmentId}
                  type="button"
                  onClick={() => setActiveDepartmentId(department.departmentId)}
                  aria-pressed={department.departmentId === activeDepartmentId}
                  className={
                    department.departmentId === activeDepartmentId
                      ? "rounded-full bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary"
                      : "rounded-full border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10"
                  }
                >
                  {department.label}
                </button>
              ))}
            </div>
          )}

          <div className="mb-4 flex flex-wrap items-center gap-3">
            <label className="flex items-center gap-2 text-xs font-medium text-primary">
              <input
                type="checkbox"
                checked={includeArchived}
                onChange={(event) => {
                  setIncludeArchived(event.target.checked);
                  setPage(1);
                }}
              />
              Include archived
            </label>
            {result && (
              <span className="text-xs text-subtle">
                {result.totalCount} vendor{result.totalCount === 1 ? "" : "s"}
              </span>
            )}
          </div>

          {error && (
            <div className="mb-3">
              <Notice
                tone="error"
                action={
                  <button
                    type="button"
                    onClick={reload}
                    className="font-semibold underline"
                  >
                    Retry
                  </button>
                }
              >
                {error}
              </Notice>
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full min-w-[720px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Vendor</th>
                  <th>Category</th>
                  <th>Status</th>
                  <th>Contacts / Services / Links</th>
                  <th>Updated</th>
                  {actions.open && <th></th>}
                </tr>
              </thead>
              <tbody>
                {loading && !result && (
                  <tr>
                    <td
                      colSpan={columns}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      Loading vendors...
                    </td>
                  </tr>
                )}
                {result && result.items.length === 0 && !loading && (
                  <tr>
                    <td
                      colSpan={columns}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      No vendors yet.
                    </td>
                  </tr>
                )}
                {result?.items.map((item) => (
                  <tr key={item.id} className="border-b border-asquare-border">
                    <td className="px-5 py-4 font-semibold text-primary">
                      {item.displayName}
                    </td>
                    <td className="text-xs text-muted">{item.category}</td>
                    <td>
                      <span className="flex flex-wrap gap-1.5">
                        <Badge tone={statusTone[item.status]} dot>
                          {item.status}
                        </Badge>
                        {item.isArchived && (
                          <Badge tone="amber">Archived</Badge>
                        )}
                      </span>
                    </td>
                    <td className="text-xs text-muted">
                      {item.contactCount} / {item.serviceOfferingCount} /{" "}
                      {item.linkCount}
                    </td>
                    <td className="text-xs text-muted">
                      {formatInstant(item.updatedAt)}
                    </td>
                    {actions.open && (
                      <td className="pr-5 text-right">
                        <button
                          type="button"
                          disabled={opening !== null}
                          onClick={() => void open(item)}
                          className="rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
                        >
                          {opening === item.id ? "Opening..." : "Open"}
                        </button>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {result && result.totalCount > result.pageSize && (
            <div className="mt-4 flex items-center justify-between text-xs text-muted">
              <button
                type="button"
                disabled={page <= 1 || loading}
                onClick={() => setPage((current) => current - 1)}
                className="rounded border border-asquare-input px-3 py-1.5 font-semibold disabled:opacity-50"
              >
                Previous
              </button>
              <span>
                Page {result.page} of {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages || loading}
                onClick={() => setPage((current) => current + 1)}
                className="rounded border border-asquare-input px-3 py-1.5 font-semibold disabled:opacity-50"
              >
                Next
              </button>
            </div>
          )}
        </div>
      </Panel>

      {selected && (
        <VendorDetailDrawer
          key={selected.id}
          initial={selected}
          capabilities={activeDepartment!}
          onClose={() => setSelected(null)}
          onChanged={onChanged}
        />
      )}

      {creating && (
        <VendorFormDialog
          vendor={null}
          departmentId={activeDepartmentId!}
          onClose={() => setCreating(false)}
          onSaved={(detail) => {
            setCreating(false);
            onChanged(detail);
          }}
        />
      )}
    </div>
  );
}
