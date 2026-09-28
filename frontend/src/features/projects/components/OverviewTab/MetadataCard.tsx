import { Panel } from "@/shared/components/ui";
import { formatDateOnly } from "@/shared/components/data-panels/format";
import type { ProjectSummary } from "@/shared/lib/api";

export function MetadataCard({ project }: { project: ProjectSummary }) {
  return (
    <Panel title="Details">
      <div className="space-y-4 px-5 pb-5 text-xs">
        <p className="text-primary">
          {project.description || (
            <span className="text-muted">No description.</span>
          )}
        </p>
        <dl className="grid grid-cols-2 gap-4">
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wide text-subtle">
              Start date
            </dt>
            <dd className="mt-1 text-primary">
              {formatDateOnly(project.startDate)}
            </dd>
          </div>
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wide text-subtle">
              End date
            </dt>
            <dd className="mt-1 text-primary">
              {formatDateOnly(project.endDate)}
            </dd>
          </div>
          <div className="col-span-2">
            <dt className="text-[11px] font-semibold uppercase tracking-wide text-subtle">
              Owner
            </dt>
            <dd className="mt-1 text-primary">{project.owner.name}</dd>
          </div>
        </dl>
      </div>
    </Panel>
  );
}
