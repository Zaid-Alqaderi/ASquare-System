import { PageTitle, Panel } from "@/shared/components/ui";
import { WEBSITES_CONTENT } from "@/features/services/content";
import { WEBSITES } from "@/features/services/data";
import { WebsitesTable } from "./WebsitesTable";

export default function Websites() {
  return (
    <Panel
      title={<PageTitle page="websites">{WEBSITES_CONTENT.title}</PageTitle>}
      sub={WEBSITES_CONTENT.sub}
    >
      <WebsitesTable websites={WEBSITES} />
    </Panel>
  );
}
