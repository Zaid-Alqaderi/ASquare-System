"use client";

import { WEBSITES_CONTENT } from "@/features/services/content";
import type { WebsiteDraft } from "@/features/services/utils/website-form";
import { Field, Section, inputClass } from "./ui";

const copy = WEBSITES_CONTENT.analytics;

export function AnalyticsSection({
  draft,
  onChange,
}: {
  draft: WebsiteDraft;
  onChange: (patch: Partial<WebsiteDraft>) => void;
}) {
  return (
    <Section title={copy.title} sub={copy.sub}>
      <div className="max-w-sm">
        <Field label={copy.id} hint={copy.idHint}>
          {(id) => (
            <input
              id={id}
              placeholder="G-XXXXXXXXXX"
              value={draft.analyticsId}
              onChange={(event) =>
                onChange({ analyticsId: event.target.value })
              }
              className={`${inputClass} font-mono`}
              data-testid="website-analytics"
            />
          )}
        </Field>
      </div>
    </Section>
  );
}
