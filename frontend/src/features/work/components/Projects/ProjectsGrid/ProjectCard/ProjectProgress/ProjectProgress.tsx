import { PROJECTS_CONTENT } from "../../../Projects.content";

interface ProjectProgressProps {
  value: number;
}

export default function ProjectProgress({ value }: ProjectProgressProps) {
  return (
    <div className="mt-5">
      <div className="mb-1.5 flex justify-between text-xs text-muted">
        <span>{PROJECTS_CONTENT.progressLabel}</span>
        <span>{value}%</span>
      </div>
      <div className="h-2 rounded bg-asquare-muted">
        <div
          className="h-2 rounded bg-asquare-primary"
          style={{ width: `${value}%` }}
        />
      </div>
    </div>
  );
}
