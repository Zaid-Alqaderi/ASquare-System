import type { PermissionDefinition } from "../../../shared/lib/api/types/employment.types";

export type PermissionSourceKind = "committee" | "individual";

export interface PermissionSource {
  kind: PermissionSourceKind;
  committeeId: string;
  committeeName: string;
}

/** The subset of an employee's committee access needed to explain where permissions come from. */
export interface CommitteeGrantInput {
  committeeId: string;
  displayName: string;
  isActive: boolean;
  committeePermissionCodes: readonly string[];
  memberPermissionCodes: readonly string[];
}

export interface SourcedPermission {
  code: string;
  displayName: string;
  description: string;
  sources: PermissionSource[];
}

export interface SourcedPermissionGroup {
  module: string;
  permissions: SourcedPermission[];
}

const UNKNOWN_MODULE = "Other";

/**
 * Explains an employee's effective permissions: each code with every committee (inherited) or membership
 * (individual grant) that provides it, grouped by catalog module in catalog order. Inactive committees grant nothing.
 */
export function buildPermissionSources(
  committees: readonly CommitteeGrantInput[],
  catalog: readonly PermissionDefinition[],
): SourcedPermissionGroup[] {
  const sources = new Map<string, PermissionSource[]>();
  const add = (code: string, source: PermissionSource) => {
    const list = sources.get(code) ?? [];
    if (!list.some((s) => s.kind === source.kind && s.committeeId === source.committeeId)) {
      list.push(source);
    }
    sources.set(code, list);
  };

  for (const committee of committees) {
    if (!committee.isActive) continue;
    const base = { committeeId: committee.committeeId, committeeName: committee.displayName };
    for (const code of committee.committeePermissionCodes) add(code, { kind: "committee", ...base });
    for (const code of committee.memberPermissionCodes) add(code, { kind: "individual", ...base });
  }

  const byCode = new Map(catalog.map((definition) => [definition.code, definition]));
  const moduleOrder = [...new Set(catalog.map((definition) => definition.module))];
  const catalogOrder = new Map(catalog.map((definition, index) => [definition.code, index]));

  const groups = new Map<string, SourcedPermission[]>();
  for (const [code, list] of sources) {
    const definition = byCode.get(code);
    const module = definition?.module ?? UNKNOWN_MODULE;
    const entry: SourcedPermission = {
      code,
      displayName: definition?.displayName ?? code,
      description: definition?.description ?? "",
      sources: [...list].sort(compareSources),
    };
    groups.set(module, [...(groups.get(module) ?? []), entry]);
  }

  const rank = (module: string) => {
    const index = moduleOrder.indexOf(module);
    return index === -1 ? Number.MAX_SAFE_INTEGER : index;
  };
  return [...groups.entries()]
    .sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b))
    .map(([module, permissions]) => ({
      module,
      permissions: permissions.sort(
        (a, b) =>
          (catalogOrder.get(a.code) ?? Number.MAX_SAFE_INTEGER) -
            (catalogOrder.get(b.code) ?? Number.MAX_SAFE_INTEGER) || a.code.localeCompare(b.code),
      ),
    }));
}

function compareSources(a: PermissionSource, b: PermissionSource) {
  if (a.kind !== b.kind) return a.kind === "committee" ? -1 : 1;
  return a.committeeName.localeCompare(b.committeeName);
}

/** Total distinct effective permission codes in the grouped result. */
export function countSourcedPermissions(groups: readonly SourcedPermissionGroup[]) {
  return groups.reduce((total, group) => total + group.permissions.length, 0);
}

/** Codes an individual grant would add beyond what the committee already provides. */
export function extraGrantCodes(
  committeeCodes: readonly string[],
  selected: readonly string[],
): string[] {
  const inherited = new Set(committeeCodes);
  return [...new Set(selected)].filter((code) => !inherited.has(code)).sort();
}
