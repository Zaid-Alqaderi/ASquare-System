import { Badge } from "@/shared/components/ui";
import { statusTone } from "@/shared/helpers/status-tone.helpers";
import type { Website } from "@/features/services/types";

interface WebsiteRowProps {
  website: Website;
}

export default function WebsiteRow({ website }: WebsiteRowProps) {
  return (
    <tr className="border-b border-asquare-border last:border-0">
      <td className="px-5 py-4">
        <p className="font-medium">{website.name}</p>
        <p className="text-xs text-subtle">{website.domain}</p>
      </td>
      <td className="text-muted">{website.environment}</td>
      <td className="text-muted">{website.owner}</td>
      <td className="text-xs text-muted">{website.lastDeploy}</td>
      <td>
        <Badge tone={statusTone(website.status)}>{website.status}</Badge>
      </td>
    </tr>
  );
}
