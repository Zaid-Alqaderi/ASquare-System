"use client";

import { WEBSITES_CONTENT } from "@/features/services/content";
import {
  METADATA_DESCRIPTION_MAX,
  type WebsiteDraft,
} from "@/features/services/utils/website-form";
import { Field, Section, inputClass } from "./ui";

const copy = WEBSITES_CONTENT.metadata;

export function MetadataSection({
  draft,
  onChange,
}: {
  draft: WebsiteDraft;
  onChange: (patch: Partial<WebsiteDraft>) => void;
}) {
  return (
    <Section title={copy.title} sub={copy.sub}>
      <Field
        label={copy.description}
        hint={copy.descriptionHint}
        counter={`${draft.metadataDescription.length} / ${METADATA_DESCRIPTION_MAX}`}
      >
        {(id) => (
          <textarea
            id={id}
            rows={3}
            value={draft.metadataDescription}
            maxLength={METADATA_DESCRIPTION_MAX + 200}
            onChange={(event) =>
              onChange({ metadataDescription: event.target.value })
            }
            className={inputClass}
            data-testid="website-description"
          />
        )}
      </Field>
    </Section>
  );
}
