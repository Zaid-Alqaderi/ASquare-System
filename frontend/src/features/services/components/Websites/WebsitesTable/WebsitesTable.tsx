import { WEBSITES_CONTENT } from "@/features/services/content";
import type { Website } from "@/features/services/types";
import { WebsiteRow } from "./WebsiteRow";

interface WebsitesTableProps {
  websites: Website[];
}

export default function WebsitesTable({ websites }: WebsitesTableProps) {
  const [environment, owner, lastDeploy, status] = WEBSITES_CONTENT.columns;

  return (
    <div className="overflow-x-auto">
      <table className="w-full min-w-[720px]">
        <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
          <tr>
            <th className="px-5 py-3">{WEBSITES_CONTENT.websiteColumn}</th>
            <th>{environment}</th>
            <th>{owner}</th>
            <th>{lastDeploy}</th>
            <th>{status}</th>
          </tr>
        </thead>
        <tbody>
          {websites.map((website) => (
            <WebsiteRow key={website.id} website={website} />
          ))}
        </tbody>
      </table>
    </div>
  );
}
