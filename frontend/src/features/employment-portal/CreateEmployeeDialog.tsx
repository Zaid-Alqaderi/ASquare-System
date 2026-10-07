"use client";

import {
  useEffect,
  useMemo,
  useState,
  type FormEvent,
  type ReactNode,
} from "react";
import { Badge } from "@/shared/components/ui";
import {
  committeesApi,
  employmentApi,
  newEmploymentMutationIds,
  type CommitteeSummary,
  type EmploymentCreateResult,
  type Gender,
  type PermissionDefinition,
  type RoleCode,
} from "@/shared/lib/api";
import { invalidateEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  PermissionChips,
  PermissionPicker,
} from "./committees/PermissionPicker";
import { EffectivePermissionsList } from "./components/EffectivePermissionsList";
import { departmentName } from "./departments";
import { describeError, shouldRotateIds } from "./errors";
import { RolePlanFields } from "./RolePlanFields";
import { useMutationIds } from "./useMutationIds";
import {
  buildPermissionSources,
  extraGrantCodes,
} from "./utils/permission-sources.utils";
import {
  committeePlanSchema,
  employeeDetailsSchema,
  firstIssue,
  reasonSchema,
  rolePlanSchema,
  toIsoInstant,
  validateRolePlan,
} from "./validation";
import {
  Field,
  inputClass,
  Modal,
  primaryButtonClass,
  secondaryButtonClass,
} from "./ui";

const STEPS = [
  "Details",
  "Department & roles",
  "Committees",
  "Review",
] as const;

interface CommitteePlan {
  committeeId: string;
  grants: string[];
}

export type CommitteeSetupStatus = "added" | "grantsFailed" | "failed";

export interface CommitteeSetupResult {
  committeeId: string;
  committeeName: string;
  status: CommitteeSetupStatus;
  detail?: string;
}

function nowLocalValue() {
  const now = new Date();
  now.setMinutes(now.getMinutes() - now.getTimezoneOffset());
  return now.toISOString().slice(0, 16);
}

function Stepper({ step }: { step: number }) {
  return (
    <ol className="mb-5 grid grid-cols-4 gap-2" aria-label="Hire steps">
      {STEPS.map((label, index) => {
        const state =
          index < step ? "done" : index === step ? "current" : "todo";
        return (
          <li
            key={label}
            aria-current={state === "current" ? "step" : undefined}
            className={`border-t-2 pt-2 text-[11px] font-semibold ${
              state === "todo"
                ? "border-asquare-border text-subtle"
                : "border-asquare-primary text-primary"
            }`}
          >
            <span className="block text-subtle">Step {index + 1}</span>
            {label}
          </li>
        );
      })}
    </ol>
  );
}

/** Required two-way toggle: no unselected state once a value is chosen, matching the backend's non-nullable field. */
function GenderToggle({
  value,
  onChange,
}: {
  value: Gender | null;
  onChange: (next: Gender) => void;
}) {
  return (
    <div
      role="radiogroup"
      aria-label="Gender"
      className="inline-flex rounded-lg border border-asquare-input bg-asquare-panel p-1"
    >
      {(["Female", "Male"] as const).map((option) => (
        <button
          key={option}
          type="button"
          role="radio"
          aria-checked={value === option}
          onClick={() => onChange(option)}
          className={`rounded-md px-4 py-1.5 text-xs font-semibold transition-colors duration-150 ${
            value === option
              ? "bg-asquare-primary text-on-primary"
              : "text-muted hover:bg-asquare-primary/10 hover:text-primary"
          }`}
        >
          {option}
        </button>
      ))}
    </div>
  );
}

function ReviewRow({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) {
  return (
    <div className="grid grid-cols-3 gap-2 py-2 text-sm">
      <dt className="text-muted">{label}</dt>
      <dd className="col-span-2 text-primary">{children}</dd>
    </div>
  );
}

/**
 * Hire wizard. Creates the employee (`POST /employment/employees`), then adds each chosen committee membership and
 * its individual grants. The employee always stays created; per-committee failures are reported to the caller so the
 * CEO can fix them on the employee page.
 */
export function CreateEmployeeDialog({
  onCreated,
  onClose,
}: {
  onCreated: (
    result: EmploymentCreateResult,
    committees: CommitteeSetupResult[],
  ) => void;
  onClose: () => void;
}) {
  const ids = useMutationIds();
  const [step, setStep] = useState(0);
  const [displayName, setDisplayName] = useState("");
  const [workEmail, setWorkEmail] = useState("");
  const [gender, setGender] = useState<Gender | null>(null);
  const [hiredAt, setHiredAt] = useState(nowLocalValue);
  const [jobTitle, setJobTitle] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [roles, setRoles] = useState<RoleCode[]>([]);
  const [plans, setPlans] = useState<CommitteePlan[]>([]);
  const [expanded, setExpanded] = useState<string | null>(null);
  const [reason, setReason] = useState("");
  const [committees, setCommittees] = useState<CommitteeSummary[] | null>(null);
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [loadError, setLoadError] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [progress, setProgress] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([
      committeesApi.list(controller.signal),
      committeesApi.permissions(controller.signal),
    ])
      .then(([list, permissions]) => {
        setCommittees(list.filter((committee) => committee.isActive));
        setCatalog(permissions);
      })
      .catch((cause) => {
        if (!controller.signal.aborted) {
          setLoadError(describeError(cause, "Could not load committees."));
        }
      });
    return () => controller.abort();
  }, []);

  const committeeById = useMemo(
    () =>
      new Map((committees ?? []).map((committee) => [committee.id, committee])),
    [committees],
  );

  const previewGroups = useMemo(
    () =>
      buildPermissionSources(
        plans.flatMap((plan) => {
          const committee = committeeById.get(plan.committeeId);
          return committee
            ? [
                {
                  committeeId: committee.id,
                  displayName: committee.displayName,
                  isActive: committee.isActive,
                  committeePermissionCodes: committee.permissionCodes,
                  memberPermissionCodes: extraGrantCodes(
                    committee.permissionCodes,
                    plan.grants,
                  ),
                },
              ]
            : [];
        }),
        catalog,
      ),
    [plans, committeeById, catalog],
  );

  function togglePlan(committeeId: string) {
    setPlans((current) =>
      current.some((plan) => plan.committeeId === committeeId)
        ? current.filter((plan) => plan.committeeId !== committeeId)
        : [...current, { committeeId, grants: [] }],
    );
    setExpanded((current) => (current === committeeId ? null : current));
  }

  function setPlanGrants(committeeId: string, grants: string[]) {
    setPlans((current) =>
      current.map((plan) =>
        plan.committeeId === committeeId ? { ...plan, grants } : plan,
      ),
    );
  }

  function validateStep(index: number): string | null {
    if (index === 0) {
      const problem = firstIssue(
        employeeDetailsSchema.safeParse({
          displayName,
          workEmail,
          gender,
          hiredAt,
          jobTitle,
        }),
      );
      return (
        problem ?? (toIsoInstant(hiredAt) ? null : "Hire date is invalid.")
      );
    }
    if (index === 1) {
      return (
        firstIssue(rolePlanSchema.safeParse({ departmentId, roles })) ??
        validateRolePlan(roles, departmentId)
      );
    }
    if (index === 2) {
      return firstIssue(committeePlanSchema.safeParse(plans));
    }
    return firstIssue(reasonSchema.safeParse(reason));
  }

  function next() {
    const problem = validateStep(step);
    setError(problem ?? "");
    if (!problem) setStep((current) => Math.min(current + 1, STEPS.length - 1));
  }

  async function setUpCommittees(employeeId: string, auditReason: string) {
    const results: CommitteeSetupResult[] = [];
    for (const plan of plans) {
      const committee = committeeById.get(plan.committeeId);
      const committeeName = committee?.displayName ?? plan.committeeId;
      setProgress(`Adding to ${committeeName}…`);
      let detail;
      try {
        detail = await committeesApi.addMember(
          plan.committeeId,
          { employeeId, reason: auditReason },
          newEmploymentMutationIds(),
        );
      } catch (cause) {
        results.push({
          committeeId: plan.committeeId,
          committeeName,
          status: "failed",
          detail: describeError(cause, "Could not add the membership."),
        });
        continue;
      }

      const extras = extraGrantCodes(
        committee?.permissionCodes ?? [],
        plan.grants,
      );
      const membership = detail.members.find(
        (member) => member.employeeId === employeeId,
      );
      if (extras.length > 0 && membership) {
        try {
          await committeesApi.setMemberPermissions(
            plan.committeeId,
            membership.membershipId,
            { rowVersion: detail.rowVersion, permissionCodes: extras },
            newEmploymentMutationIds(),
          );
        } catch (cause) {
          results.push({
            committeeId: plan.committeeId,
            committeeName,
            status: "grantsFailed",
            detail: describeError(
              cause,
              "Could not save the individual grants.",
            ),
          });
          continue;
        }
      }
      results.push({
        committeeId: plan.committeeId,
        committeeName,
        status: "added",
      });
    }
    return results;
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (step < STEPS.length - 1) {
      next();
      return;
    }

    for (let index = 0; index < STEPS.length; index += 1) {
      const problem = validateStep(index);
      if (problem) {
        setStep(index);
        setError(problem);
        return;
      }
    }
    const details = employeeDetailsSchema.parse({
      displayName,
      workEmail,
      gender,
      hiredAt,
      jobTitle,
    });
    const auditReason = reasonSchema.parse(reason);
    const hiredAtIso = toIsoInstant(hiredAt)!;

    setError("");
    setSubmitting(true);
    setProgress("Creating employee…");
    let result: EmploymentCreateResult;
    try {
      result = await employmentApi.create(
        {
          displayName: details.displayName,
          workEmail: details.workEmail,
          gender: details.gender,
          hiredAt: hiredAtIso,
          jobTitle: details.jobTitle,
          departmentId: departmentId || null,
          initialRoleAssignments: roles.map((roleCode) => ({ roleCode })),
          reason: auditReason,
        },
        ids.current(),
      );
      ids.rotate();
    } catch (cause) {
      if (shouldRotateIds(cause)) {
        ids.rotate();
      }
      setError(describeError(cause, "Could not create the employee."));
      setSubmitting(false);
      setProgress("");
      return;
    }

    const committeeResults = await setUpCommittees(
      result.employee.id,
      auditReason,
    );
    if (committeeResults.length > 0) {
      invalidateEffectivePermissions();
    }
    onCreated(result, committeeResults);
  }

  return (
    <Modal
      wide
      title="New employee"
      description="Creates a Pending onboarding employee, emails them an activation link, and sets up their committees."
      onClose={submitting ? () => undefined : onClose}
    >
      <Stepper step={step} />
      <form className="grid gap-4" onSubmit={onSubmit}>
        {step === 0 ? (
          <>
            <Field label="Hired at *">
              <input
                required
                className={inputClass}
                type="datetime-local"
                value={hiredAt}
                onChange={(e) => setHiredAt(e.target.value)}
              />
            </Field>
            <Field label="Display name *" hint="One full name, first and last">

              <input
                required
                className={inputClass}
                maxLength={200}
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                autoComplete="off"
              />
            </Field>
            <Field label="Work email *">
              <input
                required
                className={inputClass}
                type="email"
                maxLength={320}
                value={workEmail}
                onChange={(e) => setWorkEmail(e.target.value)}
                autoComplete="off"
              />
            </Field>
            <Field label="Gender *">
              <GenderToggle value={gender} onChange={setGender} />
            </Field>
            <Field label="Job title *">
              <input
                required
                className={inputClass}
                maxLength={255}
                value={jobTitle}
                onChange={(e) => setJobTitle(e.target.value)}
              />
            </Field>
          </>
        ) : null}

        {step === 1 ? (
          <>
            <p className="text-xs text-muted">
              Roles are organizational authority. Extra access to modules comes
              from committees in the next step.
            </p>
            <RolePlanFields
              roles={roles}
              onRolesChange={setRoles}
              departmentId={departmentId}
              onDepartmentChange={setDepartmentId}
            />
          </>
        ) : null}

        {step === 2 ? (
          <div className="grid gap-4">
            <p className="text-xs text-muted">
              Optional. The employee inherits every permission of each committee
              you pick. Add individual grants for access only this employee
              should have.
            </p>
            {loadError ? (
              <p className="text-sm text-asquare-destructive" role="alert">
                {loadError}
              </p>
            ) : null}
            {!committees && !loadError ? (
              <p className="text-sm text-muted">Loading committees…</p>
            ) : null}
            {committees?.length === 0 ? (
              <p className="text-sm text-muted">No active committees.</p>
            ) : null}
            <ul className="grid gap-2">
              {committees?.map((committee) => {
                const plan = plans.find(
                  (item) => item.committeeId === committee.id,
                );
                const extras = plan
                  ? extraGrantCodes(committee.permissionCodes, plan.grants)
                  : [];
                return (
                  <li
                    key={committee.id}
                    className={`rounded-lg border p-3 ${
                      plan ? "border-asquare-primary" : "border-asquare-border"
                    }`}
                  >
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <label className="flex items-start gap-2 text-sm">
                        <input
                          type="checkbox"
                          className="mt-1"
                          checked={Boolean(plan)}
                          onChange={() => togglePlan(committee.id)}
                        />
                        <span>
                          <span className="font-semibold text-primary">
                            {committee.displayName}
                          </span>
                          {committee.isSystem ? (
                            <span className="ml-2 text-[11px] text-subtle">
                              system
                            </span>
                          ) : null}
                          {committee.description ? (
                            <span className="block text-[11px] text-subtle">
                              {committee.description}
                            </span>
                          ) : null}
                        </span>
                      </label>
                      {plan ? (
                        <button
                          type="button"
                          className="text-xs font-semibold text-asquare-primary hover:underline"
                          aria-expanded={expanded === committee.id}
                          onClick={() =>
                            setExpanded((current) =>
                              current === committee.id ? null : committee.id,
                            )
                          }
                        >
                          {expanded === committee.id
                            ? "Hide individual grants"
                            : `Individual grants (${extras.length})`}
                        </button>
                      ) : null}
                    </div>
                    <div className="mt-2 pl-6">
                      <PermissionChips
                        codes={committee.permissionCodes}
                        catalog={catalog}
                        empty="Grants no permissions."
                      />
                    </div>
                    {plan && expanded === committee.id ? (
                      <div className="mt-3 pl-6">
                        <PermissionPicker
                          catalog={catalog}
                          selected={plan.grants}
                          inherited={committee.permissionCodes}
                          onChange={(grants) =>
                            setPlanGrants(committee.id, grants)
                          }
                        />
                      </div>
                    ) : null}
                  </li>
                );
              })}
            </ul>
            <div className="rounded-lg border border-asquare-border p-3">
              <p className="mb-2 text-xs font-semibold text-muted">
                Effective permissions preview
              </p>
              <EffectivePermissionsList
                groups={previewGroups}
                empty="No committees selected, so no permissions beyond the chosen roles."
              />
            </div>
          </div>
        ) : null}

        {step === 3 ? (
          <div className="grid gap-4">
            <dl className="divide-y divide-asquare-border rounded-lg border border-asquare-border px-3">
              <ReviewRow label="Employee">
                {displayName.trim()}
                <span className="block text-xs text-muted">
                  Employee number is assigned automatically on creation.
                </span>
              </ReviewRow>
              <ReviewRow label="Work email">{workEmail.trim()}</ReviewRow>
              <ReviewRow label="Gender">{gender}</ReviewRow>
              <ReviewRow label="Job title">{jobTitle.trim()}</ReviewRow>
              <ReviewRow label="Department">
                {departmentName(departmentId || null)}
              </ReviewRow>
              <ReviewRow label="Roles">
                <span className="flex flex-wrap gap-1">
                  {roles.map((role) => (
                    <Badge key={role}>{role}</Badge>
                  ))}
                </span>
              </ReviewRow>
              <ReviewRow label="Committees">
                {plans.length === 0 ? (
                  "None"
                ) : (
                  <ul className="grid gap-1">
                    {plans.map((plan) => {
                      const committee = committeeById.get(plan.committeeId);
                      const extras = extraGrantCodes(
                        committee?.permissionCodes ?? [],
                        plan.grants,
                      );
                      return (
                        <li key={plan.committeeId}>
                          {committee?.displayName ?? plan.committeeId}
                          {extras.length > 0 ? (
                            <span className="text-xs text-muted">
                              {" "}
                              + {extras.length} individual grant
                              {extras.length === 1 ? "" : "s"}
                            </span>
                          ) : null}
                        </li>
                      );
                    })}
                  </ul>
                )}
              </ReviewRow>
            </dl>
            <EffectivePermissionsList
              groups={previewGroups}
              showLegend={previewGroups.length > 0}
              empty="No committee permissions."
            />
            <Field
              label="Reason *"
              hint="Recorded in the employee's audit history and on each committee membership."
            >
              <textarea
                required
                className={inputClass}
                rows={2}
                maxLength={1000}
                value={reason}
                disabled={submitting}
                onChange={(e) => setReason(e.target.value)}
              />
            </Field>
          </div>
        ) : null}

        {error ? (
          <p className="text-sm text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        {submitting && progress ? (
          <p className="text-sm text-muted" role="status">
            {progress}
          </p>
        ) : null}

        <div className="flex justify-between gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={submitting}
          >
            Cancel
          </button>
          <div className="flex gap-2">
            {step > 0 ? (
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => {
                  setError("");
                  setStep((current) => current - 1);
                }}
                disabled={submitting}
              >
                Back
              </button>
            ) : null}
            <button
              type="submit"
              className={primaryButtonClass}
              disabled={submitting}
            >
              {step < STEPS.length - 1
                ? "Next"
                : submitting
                  ? "Creating…"
                  : "Create employee"}
            </button>
          </div>
        </div>
      </form>
    </Modal>
  );
}
