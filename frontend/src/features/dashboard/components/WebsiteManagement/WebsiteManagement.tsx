import { Badge, Panel } from "@/shared/components/ui";
import { PageIcon } from "../PageIcon";

const sites = [
  {
    name: "Main Website",
    domain: "asquare.co",
    status: "Live",
    modules: ["Homepage", "Services", "Careers", "Contact"],
  },
  {
    name: "Client Portal",
    domain: "portal.asquare.co",
    status: "In development",
    modules: ["Authentication", "Dashboard", "Documents", "Support"],
  },
];

export function WebsiteManagement() {
  return (
    <div className="space-y-6">
      <Panel
        title={
          <span className="flex items-center gap-2">
            <PageIcon page="website-management" className="text-lg" />
            Website management
          </span>
        }
        sub="Admin-only space for assigning websites and controlling their modules. Backend connections can be added later."
      >
        <div className="grid gap-4 p-5 lg:grid-cols-2">
          {sites.map((site) => (
            <article
              key={site.name}
              className="rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card transition-all duration-200 hover:-translate-y-0.5 hover:shadow-lg"
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <h3 className="font-semibold">{site.name}</h3>
                  <p className="mt-1 text-xs text-subtle">{site.domain}</p>
                </div>
                <Badge tone={site.status === "Live" ? "teal" : "amber"}>
                  {site.status}
                </Badge>
              </div>
              <div className="mt-5">
                <p className="text-[11px] font-semibold uppercase tracking-wider text-subtle">
                  Assigned modules
                </p>
                <div className="mt-3 flex flex-wrap gap-2">
                  {site.modules.map((module) => (
                    <span
                      key={module}
                      className="rounded-md bg-asquare-muted px-2.5 py-1.5 text-xs text-primary"
                    >
                      {module}
                    </span>
                  ))}
                </div>
              </div>
              <button className="mt-5 text-xs font-semibold text-asquare-primary">
                Manage modules →
              </button>
            </article>
          ))}
        </div>
      </Panel>
      <div className="rounded-xl border border-dashed border-asquare-border bg-asquare-panel p-6 text-center">
        <p className="font-semibold">Add a website</p>
        <p className="mx-auto mt-2 max-w-lg text-sm text-muted">
          This reserved area will connect to the backend later to create
          websites, assign owners, and enable or disable individual modules.
        </p>
        <button className="mt-4 rounded-lg border border-asquare-border-strong px-4 py-2 text-sm font-semibold text-asquare-primary">
          + Add website
        </button>
      </div>
    </div>
  );
}
