import { Badge, PageIcon } from "@/shared/components/ui";
import { statusTone } from "@/shared/helpers/status-tone.helpers";
import type { Project } from "@/features/work/types";
import { ProjectProgress } from "./ProjectProgress";

interface ProjectCardProps {
  project: Project;
}

export default function ProjectCard({ project }: ProjectCardProps) {
  return (
    <div className="rounded-lg border border-asquare-border p-4">
      <div className="flex justify-between">
        <div>
          <p className="font-semibold">{project.name}</p>
          <p className="mt-1 text-xs text-subtle">
            <PageIcon page={project.department} className="mr-2 text-sm" />
            {project.manager}
          </p>
        </div>
        <Badge tone={statusTone(project.status)}>{project.status}</Badge>
      </div>
      <ProjectProgress value={project.progress} />
      <div className="mt-4 flex justify-between text-xs text-subtle">
        <span>{project.team} team members</span>
        <span>Due {project.deadline}</span>
      </div>
    </div>
  );
}
