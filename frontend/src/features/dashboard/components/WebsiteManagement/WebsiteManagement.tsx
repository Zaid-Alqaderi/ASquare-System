"use client";

import { useState } from "react";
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
  const [modal, setModal] = useState<"add" | "modules" | null>(null);
  const [selectedSite, setSelectedSite] = useState("");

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
            <article key={site.name} className="card-hover p-5">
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
              <button
                type="button"
                onClick={() => {
                  setSelectedSite(site.name);
                  setModal("modules");
                }}
                className="mt-5 text-xs font-semibold text-brand-600"
              >
                Manage modules →
              </button>
            </article>
          ))}
        </div>
      </Panel>

      <div className="card border-dashed p-6 text-center">
        <p className="font-semibold">Add a website</p>
        <p className="mx-auto mt-2 max-w-lg text-sm text-slate-500">
          This reserved area will connect to the backend later to create websites,
          assign owners, and enable or disable individual modules.
        </p>
        <button
          type="button"
          onClick={() => setModal("add")}
          className="mt-4 rounded-lg border border-brand-200 px-4 py-2 text-sm font-semibold text-brand-700"
        >
          + Add website
        </button>
      </div>

      {modal && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/40 p-4 backdrop-blur-sm"
          role="presentation"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setModal(null);
          }}
        >
          <form
            className="w-full max-w-md rounded-2xl bg-white p-6 shadow-2xl"
            onSubmit={(event) => {
              event.preventDefault();
              setModal(null);
            }}
          >
            <div className="mb-5 flex items-start justify-between gap-4">
              <div>
                <p className="text-xs font-semibold uppercase tracking-wider text-brand-600">
                  {modal === "add" ? "New website" : "Website modules"}
                </p>
                <h2 className="mt-1 text-xl font-semibold text-slate-900">
                  {modal === "add" ? "Add a website" : `Manage ${selectedSite}`}
                </h2>
              </div>
              <button
                type="button"
                onClick={() => setModal(null)}
                aria-label="Close website window"
                className="grid h-8 w-8 place-items-center rounded-lg text-xl text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
              >
                ×
              </button>
            </div>

            {modal === "add" ? (
              <div className="space-y-4">
                <label className="block">
                  <span className="mb-1.5 block text-xs font-semibold text-slate-600">
                    Website name
                  </span>
                  <input
                    required
                    name="name"
                    placeholder="e.g. Partner portal"
                    className="w-full rounded-lg border border-slate-200 px-3 py-2.5 text-sm outline-none focus:border-brand-400 focus:ring-2 focus:ring-brand-100"
                  />
                </label>
                <label className="block">
                  <span className="mb-1.5 block text-xs font-semibold text-slate-600">
                    Domain
                  </span>
                  <input
                    required
                    name="domain"
                    placeholder="example.com"
                    className="w-full rounded-lg border border-slate-200 px-3 py-2.5 text-sm outline-none focus:border-brand-400 focus:ring-2 focus:ring-brand-100"
                  />
                </label>
              </div>
            ) : (
              <div className="space-y-3">
                {["Homepage", "Services", "Careers", "Contact"].map(
                  (module) => (
                    <label
                      key={module}
                      className="flex items-center gap-3 rounded-lg border border-slate-200 px-3 py-2.5 text-sm text-slate-700"
                    >
                      <input type="checkbox" defaultChecked name={module} />
                      {module}
                    </label>
                  ),
                )}
              </div>
            )}

            <div className="mt-6 flex justify-end gap-3 border-t border-slate-100 pt-4">
              <button
                type="button"
                onClick={() => setModal(null)}
                className="rounded-lg border border-slate-200 px-4 py-2.5 text-sm font-semibold text-slate-600"
              >
                Cancel
              </button>
              <button
                type="submit"
                className="rounded-lg bg-brand-700 px-4 py-2.5 text-sm font-semibold text-white"
              >
                {modal === "add" ? "Add website" : "Save modules"}
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
