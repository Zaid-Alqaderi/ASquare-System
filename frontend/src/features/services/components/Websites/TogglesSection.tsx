"use client";

import { WEBSITES_CONTENT } from "@/features/services/content";
import type { WebsiteDraft } from "@/features/services/utils/website-form";
import { Section, Toggle } from "./ui";

const copy = WEBSITES_CONTENT.toggles;

export function TogglesSection({
  draft,
  onChange,
}: {
  draft: WebsiteDraft;
  onChange: (patch: Partial<WebsiteDraft>) => void;
}) {
  return (
    <Section title={copy.title} sub={copy.sub}>
      <div className="space-y-5" data-testid="website-toggles">
        <Toggle
          label={copy.serviceRequests}
          hint={copy.serviceRequestsHint}
          checked={draft.allowSubmissions}
          onChange={(allowSubmissions) => onChange({ allowSubmissions })}
        />
        <Toggle
          label={copy.meetings}
          hint={copy.meetingsHint}
          checked={draft.allowMeetings}
          onChange={(allowMeetings) => onChange({ allowMeetings })}
        />
        <Toggle
          label={copy.careers}
          hint={copy.careersHint}
          checked={draft.allowCareers}
          onChange={(allowCareers) => onChange({ allowCareers })}
        />
        <div className="border-t border-asquare-border pt-5">
          <Toggle
            label={copy.robots}
            hint={copy.robotsHint}
            checked={draft.robotsIndexingEnabled}
            onChange={(robotsIndexingEnabled) =>
              onChange({ robotsIndexingEnabled })
            }
          />
        </div>
        <Toggle
          label={copy.maintenance}
          hint={copy.maintenanceHint}
          warning={copy.maintenanceWarning}
          checked={draft.maintenanceMode}
          danger
          onChange={(maintenanceMode) => onChange({ maintenanceMode })}
        />
      </div>
    </Section>
  );
}
