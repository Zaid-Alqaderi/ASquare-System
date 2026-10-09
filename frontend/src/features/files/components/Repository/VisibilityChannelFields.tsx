"use client";

import { useMemo } from "react";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canUseAdministrationOnlyChannel,
  canUseDepartmentChannel,
} from "@/shared/lib/authorization";
import {
  VISIBILITY_CHANNELS,
  type VisibilityChannel,
} from "@/shared/lib/api/types/files.types";
import { REPOSITORY_CONTENT } from "../../content";

const inputClass =
  "mt-1.5 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2.5 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary disabled:opacity-60";

/**
 * Shared visibility-channel picker reused by file upload and link creation (D-049). Channel is immutable once
 * set, so this only ever renders for a *new* file/link; existing ones display their channel as read-only text.
 * The department/Administration-Only options shown here are UI gating only - the backend re-checks every rule.
 */
export function VisibilityChannelFields({
  channel,
  departmentId,
  onChannelChange,
  onDepartmentChange,
  disabled = false,
}: {
  channel: VisibilityChannel;
  departmentId: string | null;
  onChannelChange: (channel: VisibilityChannel) => void;
  onDepartmentChange: (departmentId: string | null) => void;
  disabled?: boolean;
}) {
  const permissions = useEffectivePermissions();

  const availableChannels = useMemo(
    () =>
      VISIBILITY_CHANNELS.filter((candidate) =>
        candidate === "AdministrationOnly"
          ? canUseAdministrationOnlyChannel(permissions)
          : true,
      ),
    [permissions],
  );

  const departmentOptions = useMemo(
    () =>
      SEEDED_DEPARTMENTS.filter((department) =>
        canUseDepartmentChannel(permissions, department.id),
      ),
    [permissions],
  );

  return (
    <div className="space-y-2">
      <span className="block font-medium text-primary">
        {REPOSITORY_CONTENT.visibility.label}
      </span>
      <div role="radiogroup" aria-label={REPOSITORY_CONTENT.visibility.label} className="space-y-1.5">
        {availableChannels.map((candidate) => (
          <label
            key={candidate}
            className={`flex cursor-pointer items-start gap-2 rounded-lg border px-3 py-2 transition-colors duration-200 ${
              channel === candidate
                ? "border-asquare-primary bg-asquare-primary/5"
                : "border-asquare-input"
            } ${disabled ? "cursor-not-allowed opacity-60" : ""}`}
          >
            <input
              type="radio"
              name="visibility-channel"
              className="mt-0.5"
              checked={channel === candidate}
              disabled={disabled}
              onChange={() => {
                onChannelChange(candidate);
                if (candidate !== "Department") onDepartmentChange(null);
                else if (!departmentId) {
                  onDepartmentChange(departmentOptions[0]?.id ?? null);
                }
              }}
            />
            <span>
              <span className="block font-semibold text-primary">
                {REPOSITORY_CONTENT.visibility.channelLabel[candidate]}
              </span>
              <span className="block text-subtle">
                {REPOSITORY_CONTENT.visibility.channelHint[candidate]}
              </span>
            </span>
          </label>
        ))}
      </div>

      {channel === "Department" && (
        <label className="block font-medium text-primary">
          {REPOSITORY_CONTENT.visibility.departmentLabel}
          <select
            required
            disabled={disabled}
            value={departmentId ?? ""}
            onChange={(event) => onDepartmentChange(event.target.value || null)}
            className={inputClass}
          >
            <option value="" disabled>
              {REPOSITORY_CONTENT.visibility.departmentPlaceholder}
            </option>
            {departmentOptions.map((department) => (
              <option key={department.id} value={department.id}>
                {department.label}
              </option>
            ))}
          </select>
        </label>
      )}
    </div>
  );
}
