"use client";

import type { RepositoryFile } from "@/shared/lib/api";
import { SidePanel } from "@/shared/components/ui";
import { FileDetailBody } from "./FileDetailBody";

export function FileDetailDrawer({
  initial,
  nameOf,
  projectName,
  onClose,
  onChanged,
}: {
  initial: RepositoryFile;
  nameOf: (employeeId: string | null | undefined) => string;
  projectName: string | null;
  onClose: () => void;
  onChanged: (file: RepositoryFile) => void;
}) {
  return (
    <FileDetailBody
      initial={initial}
      nameOf={nameOf}
      projectName={projectName}
      onChanged={onChanged}
      frame={(title, content) => (
        <SidePanel title={title} onClose={onClose} maxWidthClassName="max-w-lg">
          {content}
        </SidePanel>
      )}
    />
  );
}
