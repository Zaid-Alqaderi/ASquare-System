import { PageTitle, Panel } from "@/shared/components/ui";
import { VENDORS_CONTENT } from "@/features/management/content";
import { VENDORS } from "@/features/management/data";
import { VendorsGrid } from "./VendorsGrid";

export default function Vendors() {
  return (
    <Panel
      title={<PageTitle page="vendors">{VENDORS_CONTENT.title}</PageTitle>}
      sub={VENDORS_CONTENT.sub}
    >
      <VendorsGrid vendors={VENDORS} />
    </Panel>
  );
}
