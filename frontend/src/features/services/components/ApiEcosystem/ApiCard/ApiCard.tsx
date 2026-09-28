import { Badge } from "@/shared/components/ui";
import { statusTone } from "@/shared/helpers/status-tone.helpers";
import { SECRET_MANAGEMENT_CONTENT } from "@/features/services/content";
import type { ApiService } from "@/features/services/types";

interface ApiCardProps {
  api: ApiService;
}

export default function ApiCard({ api }: ApiCardProps) {
  return (
    <article className="rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card">
      <div className="flex items-start justify-between gap-3">
        <div>
          <h3 className="font-semibold">{api.name}</h3>
          <p className="mt-1 text-xs text-subtle">
            {api.baseUrl} · {api.version}
          </p>
        </div>
        <Badge tone={statusTone(api.status)}>{api.status}</Badge>
      </div>
      <div className="mt-5">
        <p className="text-[11px] font-semibold uppercase tracking-wider text-subtle">
          {SECRET_MANAGEMENT_CONTENT.consumersLabel}
        </p>
        <div className="mt-3 flex flex-wrap gap-2">
          {api.consumers.map((consumer) => (
            <span
              key={consumer}
              className="rounded-md bg-asquare-muted px-2.5 py-1.5 text-xs text-primary"
            >
              {consumer}
            </span>
          ))}
        </div>
      </div>
    </article>
  );
}
