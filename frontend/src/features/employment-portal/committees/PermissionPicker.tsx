"use client";

import type { PermissionDefinition } from "@/shared/lib/api";

/**
 * Module-grouped permission checkboxes. `inherited` codes (from the committee, for a member's extra grants) show as
 * checked and locked, since a member grant can only add to what the committee already gives.
 */
export function PermissionPicker({
  catalog,
  selected,
  inherited,
  disabled,
  onChange,
}: {
  catalog: PermissionDefinition[];
  selected: readonly string[];
  inherited?: readonly string[];
  disabled?: boolean;
  onChange: (next: string[]) => void;
}) {
  const modules = groupByModule(catalog);
  const inheritedSet = new Set(inherited ?? []);
  const selectedSet = new Set(selected);

  function toggle(code: string, checked: boolean) {
    const next = new Set(selectedSet);
    if (checked) {
      next.add(code);
    } else {
      next.delete(code);
    }
    onChange([...next].sort());
  }

  return (
    <div className="grid gap-4 md:grid-cols-2">
      {modules.map(([module, permissions]) => (
        <fieldset
          key={module}
          className="rounded-lg border border-asquare-border p-3"
        >
          <legend className="px-1 text-[11px] font-semibold uppercase tracking-wider text-muted">
            {module}
          </legend>
          <div className="grid gap-2">
            {permissions.map((permission) => {
              const isInherited = inheritedSet.has(permission.code);
              return (
                <label
                  key={permission.code}
                  className="flex items-start gap-2 text-sm"
                  title={permission.description}
                >
                  <input
                    type="checkbox"
                    className="mt-0.5"
                    checked={isInherited || selectedSet.has(permission.code)}
                    disabled={disabled || isInherited}
                    onChange={(e) => toggle(permission.code, e.target.checked)}
                  />
                  <span>
                    <span className="font-medium text-primary">
                      {permission.displayName}
                    </span>
                    {isInherited ? (
                      <span className="ml-2 text-[11px] text-subtle">
                        from committee
                      </span>
                    ) : null}
                    <span className="block text-[11px] text-subtle">
                      {permission.code}
                    </span>
                  </span>
                </label>
              );
            })}
          </div>
        </fieldset>
      ))}
    </div>
  );
}

export function PermissionChips({
  codes,
  catalog,
  empty = "None",
}: {
  codes: readonly string[];
  catalog: PermissionDefinition[];
  empty?: string;
}) {
  if (codes.length === 0) {
    return <span className="text-xs text-subtle">{empty}</span>;
  }

  return (
    <span className="flex flex-wrap gap-1">
      {codes.map((code) => (
        <span
          key={code}
          className="rounded bg-asquare-muted px-1.5 py-0.5 text-[11px] text-primary"
          title={code}
        >
          {catalog.find((permission) => permission.code === code)
            ?.displayName ?? code}
        </span>
      ))}
    </span>
  );
}

function groupByModule(catalog: PermissionDefinition[]) {
  const groups = new Map<string, PermissionDefinition[]>();
  for (const permission of catalog) {
    const list = groups.get(permission.module) ?? [];
    list.push(permission);
    groups.set(permission.module, list);
  }
  return [...groups.entries()];
}
