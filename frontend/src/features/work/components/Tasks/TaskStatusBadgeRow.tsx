import { Badge } from "@/shared/components/ui";
import { humanize } from "@/shared/components/data-panels/format";
import type { TaskDetail } from "@/shared/lib/api";
import { priorityTone, workflowTone } from "./tasks.utils";

/**
 * The shared workflow/priority/archived status row - reused verbatim (same tone maps, same rules) by the Board
 * tab's cards (`BoardTaskCard`) and the Tasks page's Board view (`TasksBoardView`), so a task reads identically
 * everywhere it appears as a compact card. `TaskCard.tsx`'s own row-header layout stays as-is; it already draws
 * from these same tone maps, which is the actual consistency guarantee - only the visual *shape* differs there.
 *
 * Workflow status is always shown (a dot + short text label, never colour alone - WCAG "don't convey information
 * by colour alone"). Priority is shown only when it calls for attention (High/Urgent), so the common Normal/Low
 * case doesn't add a second badge nobody needs to read.
 */
export function TaskStatusBadgeRow({ task }: { task: TaskDetail }) {
  const showPriority = task.priority === "High" || task.priority === "Urgent";
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      <Badge tone={workflowTone[task.workflowStatus]} dot>
        {humanize(task.workflowStatus)}
      </Badge>
      {showPriority && <Badge tone={priorityTone[task.priority]}>{task.priority}</Badge>}
      {task.archivedAt && <Badge tone="slate">Archived</Badge>}
    </div>
  );
}
