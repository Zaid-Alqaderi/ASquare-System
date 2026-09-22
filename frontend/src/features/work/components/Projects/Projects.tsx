import { PageTitle, Panel } from "@/shared/components/ui";
import { PROJECTS_CONTENT } from "@/features/work/content";
import { PROJECTS } from "@/features/work/data";
import { ProjectsGrid } from "./ProjectsGrid";

export default function Projects() {
  return (
    <Panel
      title={<PageTitle page="projects">{PROJECTS_CONTENT.title}</PageTitle>}
      sub={PROJECTS_CONTENT.sub}
    >
      <ProjectsGrid projects={PROJECTS} />
    </Panel>
  );
}
