"use client";

import { useCallback, useEffect, useState } from "react";
import { Avatar, Panel } from "@/shared/components/ui";
import { api, InternalApiError } from "@/shared/lib/api";
import type {
  ProfileDepartment,
  ProfileDetail,
  ProfileListItem,
  ProfileListResult,
} from "@/shared/lib/api";

const PAGE_SIZE = 25;
const SEARCH_DEBOUNCE_MS = 300;
const SEARCH_MAX = 100;
const BIOGRAPHY_MAX = 2000;
const PHONE_MAX = 32;

// Ids of the seeded departments, used only as filter values. Names shown come from the API.
const SEEDED_DEPARTMENT_IDS = [
  "10000000-0000-0000-0000-000000000001",
  "10000000-0000-0000-0000-000000000002",
  "10000000-0000-0000-0000-000000000003",
];

const errorText = (error: unknown, fallback: string) =>
  error instanceof InternalApiError && error.message ? error.message : fallback;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export function ProfilesPanel() {
  const [search, setSearch] = useState("");
  const [appliedSearch, setAppliedSearch] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<ProfileListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [departments, setDepartments] = useState<Map<string, ProfileDepartment>>(
    new Map(),
  );
  const [myEmployeeId, setMyEmployeeId] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    api.session
      .me(controller.signal)
      .then((me) => setMyEmployeeId(me.employeeId))
      .catch(() => setMyEmployeeId(null));
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setAppliedSearch(search.trim());
      setPage(1);
    }, SEARCH_DEBOUNCE_MS);
    return () => window.clearTimeout(handle);
  }, [search]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    api.profiles
      .list(
        {
          page,
          pageSize: PAGE_SIZE,
          departmentId: departmentId || null,
          search: appliedSearch || null,
        },
        controller.signal,
      )
      .then((next) => {
        setResult(next);
        setDepartments((current) => {
          const merged = new Map(current);
          for (const item of next.items) {
            if (item.department) merged.set(item.department.id, item.department);
          }
          return merged;
        });
        setLoading(false);
      })
      .catch((cause: unknown) => {
        if (isAbort(cause)) return;
        setError(errorText(cause, "Profiles could not be loaded."));
        setLoading(false);
      });
    return () => controller.abort();
  }, [page, departmentId, appliedSearch, reloadKey]);

  const departmentOptions = [
    ...new Set([...SEEDED_DEPARTMENT_IDS, ...departments.keys()]),
  ].map((id) => ({ id, label: departments.get(id)?.displayName ?? "Department" }));

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;

  return (
    <Panel
      title="Employee Profiles"
      sub="Directory of employee profiles. Work phone and professional biography are editable."
    >
      <div className="flex flex-wrap items-center gap-3 border-t border-slate-100 px-5 py-3 text-xs">
        <input
          value={search}
          maxLength={SEARCH_MAX}
          onChange={(event) => setSearch(event.target.value)}
          placeholder="Search by name"
          aria-label="Search profiles"
          className="w-64 rounded border p-2 outline-none focus:border-brand-500"
        />
        <select
          value={departmentId}
          onChange={(event) => {
            setDepartmentId(event.target.value);
            setPage(1);
          }}
          aria-label="Filter by department"
          className="rounded border p-2 outline-none focus:border-brand-500"
        >
          <option value="">All departments</option>
          {departmentOptions.map((option) => (
            <option key={option.id} value={option.id}>
              {option.label}
            </option>
          ))}
        </select>
        <span className="ml-auto text-slate-400">
          {result ? `${result.totalCount} profile${result.totalCount === 1 ? "" : "s"}` : ""}
        </span>
      </div>

      {notice && (
        <p
          role="status"
          className="border-t border-teal-100 bg-teal-50 px-5 py-2 text-xs text-teal-800"
        >
          {notice}
        </p>
      )}

      {error && (
        <div
          role="alert"
          className="flex items-center justify-between border-t border-red-100 bg-red-50 px-5 py-3 text-xs text-red-700"
        >
          <span>{error}</span>
          <button
            type="button"
            onClick={() => setReloadKey((key) => key + 1)}
            className="font-semibold underline"
          >
            Retry
          </button>
        </div>
      )}

      <div className="overflow-x-auto">
        <table className="w-full min-w-[760px]">
          <thead className="table-head">
            <tr>
              <th className="px-5 py-3">Employee</th>
              <th>Department</th>
              <th>Job title</th>
              <th>Work phone</th>
              <th>Professional biography</th>
            </tr>
          </thead>
          <tbody>
            {result?.items.map((profile) => (
              <ProfileRow
                key={profile.employeeId}
                profile={profile}
                isSelf={profile.employeeId === myEmployeeId}
                onOpen={() => {
                  setNotice(null);
                  setSelectedId(profile.employeeId);
                }}
              />
            ))}
          </tbody>
        </table>
        {loading && !result && (
          <p className="px-5 py-6 text-xs text-slate-400">Loading profiles...</p>
        )}
        {result && result.items.length === 0 && !loading && (
          <p className="px-5 py-6 text-xs text-slate-400">
            No profiles match these filters.
          </p>
        )}
      </div>

      <div className="flex items-center justify-between border-t border-slate-100 px-5 py-3 text-xs text-slate-500">
        <span>
          Page {result?.page ?? page} of {totalPages}
          {loading && result ? " (loading...)" : ""}
        </span>
        <div className="flex gap-2">
          <button
            type="button"
            disabled={page <= 1 || loading}
            onClick={() => setPage((current) => Math.max(1, current - 1))}
            className="rounded border px-3 py-1 disabled:opacity-40"
          >
            Previous
          </button>
          <button
            type="button"
            disabled={page >= totalPages || loading}
            onClick={() => setPage((current) => current + 1)}
            className="rounded border px-3 py-1 disabled:opacity-40"
          >
            Next
          </button>
        </div>
      </div>

      {selectedId && (
        <ProfileDialog
          employeeId={selectedId}
          isSelf={selectedId === myEmployeeId}
          onClose={() => setSelectedId(null)}
          onSaved={() => {
            setNotice("Profile saved.");
            setReloadKey((key) => key + 1);
          }}
          onGone={() => {
            setSelectedId(null);
            setNotice("That profile is no longer available.");
            setReloadKey((key) => key + 1);
          }}
        />
      )}
    </Panel>
  );
}

function ProfileRow({
  profile,
  isSelf,
  onOpen,
}: {
  profile: ProfileListItem;
  isSelf: boolean;
  onOpen: () => void;
}) {
  return (
    <tr
      className="cursor-pointer border-b border-slate-100 hover:bg-slate-50"
      onClick={onOpen}
    >
      <td className="px-5 py-4">
        <div className="flex items-center gap-3">
          <Avatar name={profile.displayName} />
          <div>
            <button
              type="button"
              onClick={(event) => {
                event.stopPropagation();
                onOpen();
              }}
              className="text-left font-semibold text-slate-900 hover:underline"
            >
              {profile.displayName}
              {isSelf && (
                <span className="ml-2 rounded bg-brand-50 px-1.5 py-0.5 text-[10px] font-medium text-brand-700">
                  You
                </span>
              )}
            </button>
            <p className="text-xs text-slate-400">{profile.workEmail}</p>
          </div>
        </div>
      </td>
      <td className="text-xs text-slate-600">
        {profile.department?.displayName ?? "Unassigned"}
      </td>
      <td className="text-xs text-slate-600">{profile.jobTitle ?? "-"}</td>
      <td className="font-mono text-xs text-slate-700">
        {profile.workPhone ?? "-"}
      </td>
      <td className="max-w-xs text-xs leading-relaxed text-slate-500">
        {profile.professionalBiography ? (
          <span className="line-clamp-2">{profile.professionalBiography}</span>
        ) : (
          "-"
        )}
      </td>
    </tr>
  );
}

type Draft = { professionalBiography: string; workPhone: string };

const toDraft = (profile: ProfileDetail): Draft => ({
  professionalBiography: profile.professionalBiography ?? "",
  workPhone: profile.workPhone ?? "",
});

// The API trims and stores a blank value as null, so a blank input means "clear".
const normalize = (value: string) => {
  const trimmed = value.trim();
  return trimmed.length === 0 ? null : trimmed;
};

function ProfileDialog({
  employeeId,
  isSelf,
  onClose,
  onSaved,
  onGone,
}: {
  employeeId: string;
  isSelf: boolean;
  onClose: () => void;
  onSaved: () => void;
  onGone: () => void;
}) {
  const [profile, setProfile] = useState<ProfileDetail | null>(null);
  const [draft, setDraft] = useState<Draft>({
    professionalBiography: "",
    workPhone: "",
  });
  const [loadError, setLoadError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [conflict, setConflict] = useState(false);

  const fetchProfile = useCallback(
    (signal?: AbortSignal) =>
      isSelf ? api.profiles.me(signal) : api.profiles.byId(employeeId, signal),
    [employeeId, isSelf],
  );

  useEffect(() => {
    const controller = new AbortController();
    setProfile(null);
    setLoadError(null);
    fetchProfile(controller.signal)
      .then((loaded) => {
        if (!loaded) {
          onGone();
          return;
        }
        setProfile(loaded);
        setDraft(toDraft(loaded));
      })
      .catch((cause: unknown) => {
        if (isAbort(cause)) return;
        if (cause instanceof InternalApiError && cause.status === 404) {
          onGone();
          return;
        }
        setLoadError(errorText(cause, "The profile could not be loaded."));
      });
    return () => controller.abort();
  }, [fetchProfile]);

  const changes = profile
    ? {
        professionalBiography:
          normalize(draft.professionalBiography) !== profile.professionalBiography,
        workPhone: normalize(draft.workPhone) !== profile.workPhone,
      }
    : { professionalBiography: false, workPhone: false };
  const dirty = changes.professionalBiography || changes.workPhone;

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!profile || !dirty || saving) return;
    setSaving(true);
    setSaveError(null);
    setConflict(false);
    try {
      const input = {
        rowVersion: profile.rowVersion,
        ...(changes.professionalBiography && {
          professionalBiography: normalize(draft.professionalBiography),
        }),
        ...(changes.workPhone && { workPhone: normalize(draft.workPhone) }),
      };
      if (isSelf) {
        await api.profiles.patchMe(input);
      } else {
        await api.profiles.patchById(employeeId, input);
      }
      onSaved();
      onClose();
    } catch (cause) {
      if (cause instanceof InternalApiError && cause.status === 409) {
        // Stale rowVersion: someone else saved first. Load the latest row version and server values, keep what the
        // user typed in the form so it can be reviewed and saved again on top of the new version.
        setConflict(true);
        try {
          const latest = await fetchProfile();
          if (!latest) {
            onGone();
            return;
          }
          setProfile(latest);
        } catch (refetchCause) {
          setSaveError(
            errorText(refetchCause, "The latest version could not be loaded."),
          );
        }
      } else if (cause instanceof InternalApiError && cause.status === 403) {
        setSaveError("Only the CEO can edit another employee's profile.");
      } else if (cause instanceof InternalApiError && cause.status === 404) {
        onGone();
        return;
      } else {
        setSaveError(errorText(cause, "The profile could not be saved."));
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
      <div className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-xl bg-white p-6 shadow-2xl">
        <div className="flex items-center justify-between border-b pb-3">
          <h3 className="text-base font-semibold text-slate-900">
            {profile?.displayName ?? "Profile"}
          </h3>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="text-slate-400 hover:text-slate-600"
          >
            x
          </button>
        </div>

        {loadError && (
          <p role="alert" className="mt-4 text-xs text-red-700">
            {loadError}
          </p>
        )}
        {!profile && !loadError && (
          <p className="mt-4 text-xs text-slate-400">Loading profile...</p>
        )}

        {profile && (
          <form onSubmit={save} className="mt-4 space-y-3 text-xs">
            <dl className="grid grid-cols-2 gap-3 text-slate-600">
              <div>
                <dt className="font-medium text-slate-700">Work email</dt>
                <dd>{profile.workEmail}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-700">Department</dt>
                <dd>{profile.department?.displayName ?? "Unassigned"}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-700">Job title</dt>
                <dd>{profile.jobTitle ?? "-"}</dd>
              </div>
            </dl>

            {conflict && (
              <p
                role="alert"
                className="rounded border border-amber-200 bg-amber-50 p-3 text-amber-800"
              >
                This profile was changed by someone else while you were editing.
                The latest version has been loaded and your edits are still in
                the form. Review them and save again to apply them on top.
              </p>
            )}

            <label className="block font-medium text-slate-700">
              Work phone
              <input
                value={draft.workPhone}
                maxLength={PHONE_MAX}
                onChange={(event) => {
                  setDraft({ ...draft, workPhone: event.target.value });
                }}
                className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
              />
            </label>
            <label className="block font-medium text-slate-700">
              Professional biography
              <textarea
                rows={5}
                value={draft.professionalBiography}
                maxLength={BIOGRAPHY_MAX}
                onChange={(event) => {
                  setDraft({
                    ...draft,
                    professionalBiography: event.target.value,
                  });
                }}
                className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
              />
              <span className="text-[10px] font-normal text-slate-400">
                {draft.professionalBiography.length}/{BIOGRAPHY_MAX}
              </span>
            </label>
            <p className="text-[11px] text-slate-400">
              Name, email, department and job title are managed in Employment,
              not here.
            </p>

            {saveError && (
              <p role="alert" className="text-red-700">
                {saveError}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                onClick={onClose}
                className="rounded border px-4 py-2 text-slate-600"
              >
                Close
              </button>
              <button
                type="submit"
                disabled={!dirty || saving}
                className="rounded bg-brand-700 px-4 py-2 font-semibold text-white disabled:opacity-40"
              >
                {saving ? "Saving..." : "Save changes"}
              </button>
            </div>
          </form>
        )}
      </div>
    </div>
  );
}
