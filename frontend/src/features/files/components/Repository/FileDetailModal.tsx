"use client";

import type { RepositoryFile } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { FileDetailBody } from "./FileDetailBody";

export function FileDetailModal({
  initial,
  nameOf,
  onClose,
  onChanged,
}: {
  initial: RepositoryFile;
  nameOf: (employeeId: string | null | undefined) => string;
  onClose: () => void;
  onChanged: (file: RepositoryFile) => void;
}) {
  return (
    <FileDetailBody
      initial={initial}
      nameOf={nameOf}
      onChanged={onChanged}
      frame={(title, content) => (
        <Modal wide onClose={onClose} title={title}>
          {content}
        </Modal>
      )}
    />
  );
}
