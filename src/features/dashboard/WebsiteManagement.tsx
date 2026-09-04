import { Badge, Panel } from "@/shared/components/ui";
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
        title="Website management"
        sub="Admin-only space for assigning websites and controlling their modules. Backend connections can be added later."
      >
        <div className="grid gap-4 p-5 lg:grid-cols-2">
          {sites.map((site) => (
            <article
              key={site.name}
              className="rounded-xl border border-slate-200 p-5"
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <h3 className="font-semibold">{site.name}</h3>
                  <p className="mt-1 text-xs text-slate-400">{site.domain}</p>
                </div>
                <Badge tone={site.status === "Live" ? "teal" : "amber"}>
                  {site.status}
                </Badge>
              </div>
              <div className="mt-5">
                <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                  Assigned modules
                </p>
                <div className="mt-3 flex flex-wrap gap-2">
                  {site.modules.map((module) => (
                    <span
                      key={module}
                      className="rounded-md bg-slate-100 px-2.5 py-1.5 text-xs text-slate-600"
                    >
                      {module}
                    </span>
                  ))}
                </div>
              </div>
              <button className="mt-5 text-xs font-semibold text-brand-600">
                Manage modules →
              </button>
            </article>
          ))}
        </div>
      </Panel>
      <div className="card border-dashed p-6 text-center">
        <p className="font-semibold">Add a website</p>
        <p className="mx-auto mt-2 max-w-lg text-sm text-slate-500">
          This reserved area will connect to the backend later to create
          websites, assign owners, and enable or disable individual modules.
        </p>
        <button className="mt-4 rounded-lg border border-brand-200 px-4 py-2 text-sm font-semibold text-brand-700">
          + Add website
        </button>
      </div>
    </div>
  );
}
