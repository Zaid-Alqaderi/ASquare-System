import { PageTitle, Panel } from "@/shared/components/ui";
import { SECRET_MANAGEMENT_CONTENT } from "@/features/services/content";
import { API_SERVICES } from "@/features/services/data";
import { ApiCard } from "./ApiCard";

export default function ApiEcosystem() {
  return (
    <Panel
      title={
        <PageTitle page="api-ecosystem">
          {SECRET_MANAGEMENT_CONTENT.title}
        </PageTitle>
      }
      sub={SECRET_MANAGEMENT_CONTENT.sub}
    >
      <div className="grid gap-4 p-5 lg:grid-cols-2 xl:grid-cols-3">
        {API_SERVICES.map((api) => (
          <ApiCard key={api.id} api={api} />
        ))}
      </div>
    </Panel>
  );
}
