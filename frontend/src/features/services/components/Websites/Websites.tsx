"use client";

import { Badge, PageTitle } from "@/shared/components/ui";
import { WEBSITES_CONTENT } from "@/features/services/content";
import { AnalyticsSection } from "./AnalyticsSection";
import { AvailabilitySection } from "./AvailabilitySection";
import { ConnectionSection } from "./ConnectionSection";
import { MetadataSection } from "./MetadataSection";
import { TogglesSection } from "./TogglesSection";
import { primaryButtonClass, secondaryButtonClass } from "./ui";
import { useWebsitePanel } from "./useWebsitePanel";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { isCeo } from "@/shared/lib/authorization";

/**
 * The single "Main Website" control panel: the public site's connection, metadata, availability and visibility toggles,
 * the global schedule, branding and analytics. Signed-in employees only for now: role checks are deferred project-wide.
 */
export default function Websites() {
  const panel = useWebsitePanel();
  const permissions = useEffectivePermissions();
  const { draft, saved } = panel;

  return (
    <div className="space-y-5" data-testid="website-panel">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0">
          <h1 className="text-lg font-semibold text-primary">
            <PageTitle page="websites">{WEBSITES_CONTENT.title}</PageTitle>
          </h1>
          <p className="mt-1 max-w-2xl text-xs leading-relaxed text-muted">
            {WEBSITES_CONTENT.sub}
          </p>
        </div>
        {saved ? (
          <div className="flex flex-wrap items-center gap-3">
            <Badge tone={saved.maintenanceMode ? "amber" : "green"} dot>
              {saved.maintenanceMode
                ? WEBSITES_CONTENT.statusMaintenance
                : WEBSITES_CONTENT.statusLive}
            </Badge>
            {isCeo(permissions) && (
              <button
                type="button"
                className={secondaryButtonClass}
                disabled={panel.cmsBusy}
                onClick={() => void panel.openCms()}
                data-testid="website-open-cms"
              >
                {panel.cmsBusy
                  ? WEBSITES_CONTENT.cmsOpening
                  : WEBSITES_CONTENT.cmsOpen}
              </button>
            )}
          </div>
        ) : null}
      </header>

      {panel.cmsError ? (
        <p
          role="alert"
          className="text-xs font-semibold text-asquare-destructive"
          data-testid="website-cms-error"
        >
          {panel.cmsError}
        </p>
      ) : null}

      {panel.load.status === "loading" ? (
        <p
          role="status"
          className="rounded-xl border border-asquare-border bg-asquare-panel p-6 text-sm text-muted"
        >
          {WEBSITES_CONTENT.loading}
        </p>
      ) : null}

      {panel.load.status === "error" ? (
        <div
          role="alert"
          className="space-y-3 rounded-xl border border-asquare-destructive/40 bg-asquare-panel p-6 text-sm text-asquare-destructive"
        >
          <p>{panel.load.message}</p>
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={panel.reload}
          >
            {WEBSITES_CONTENT.retry}
          </button>
        </div>
      ) : null}

      {panel.load.status === "ready" && draft ? (
        <>
          {isCeo(permissions) ? (
            <ConnectionSection
              client={panel.client}
              error={panel.clientError}
              busy={panel.clientBusy}
              secret={panel.secret}
              onRotate={() => void panel.rotate()}
              onRevokePrevious={() => void panel.revokePrevious()}
              onDismissSecret={panel.dismissSecret}
            />
          ) : null}
          {isCeo(permissions) ? (
            <>
              <MetadataSection draft={draft} onChange={panel.update} />
              <TogglesSection draft={draft} onChange={panel.update} />
            </>
          ) : null}
          <AvailabilitySection draft={draft} onChange={panel.update} />
          {isCeo(permissions) ? (
            <AnalyticsSection draft={draft} onChange={panel.update} />
          ) : null}

          <div
            className="sticky bottom-0 z-10 -mx-1 rounded-xl border border-asquare-border bg-asquare-panel/95 p-4 shadow-card backdrop-blur"
            data-testid="website-save-bar"
          >
            {panel.problems.length > 0 ? (
              <div
                role="alert"
                className="mb-3 text-xs text-asquare-destructive"
              >
                <p className="font-semibold">{WEBSITES_CONTENT.problems}</p>
                <ul className="mt-1 list-disc space-y-0.5 pl-5">
                  {panel.problems.map((problem) => (
                    <li key={problem}>{problem}</li>
                  ))}
                </ul>
              </div>
            ) : null}
            {panel.notice ? (
              <p
                role={panel.notice.tone === "error" ? "alert" : "status"}
                className={`mb-3 text-xs font-semibold ${panel.notice.tone === "error" ? "text-asquare-destructive" : "text-asquare-success"}`}
                data-testid="website-notice"
              >
                {panel.notice.text}
              </p>
            ) : null}
            <div className="flex flex-wrap items-center justify-between gap-3">
              <p className="text-xs text-muted" aria-live="polite">
                {panel.dirty ? WEBSITES_CONTENT.unsaved : ""}
              </p>
              <div className="flex gap-2">
                <button
                  type="button"
                  className={secondaryButtonClass}
                  disabled={!panel.dirty || panel.saving}
                  onClick={panel.discard}
                >
                  {WEBSITES_CONTENT.discard}
                </button>
                <button
                  type="button"
                  className={primaryButtonClass}
                  disabled={
                    !panel.dirty || panel.saving || panel.problems.length > 0
                  }
                  onClick={() => void panel.save()}
                  data-testid="website-save"
                >
                  {panel.saving
                    ? WEBSITES_CONTENT.saving
                    : WEBSITES_CONTENT.save}
                </button>
              </div>
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
}
