# 09 — Files Repository

**Status:** Backend implemented (D-014); automated validation complete; manual acceptance pending

> Coordination only. Normative gates are owned by `docs/internal-system/` and [D-014](../../docs/internal-system/decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md).

## Purpose

Coordinate a company-wide private file repository backed by authorized operations, immutable file versions, File Storage–owned object metadata, and privacy-safe auditing.

## Included scope

- Upload, list, view, version history, and download for every active employee (company-wide V1; no per-file visibility scopes).
- Uploader/CEO rename, replacement, archive and restore, with replacement creating a new version.
- Private object storage (dev local filesystem; prod Azure Blob), PostgreSQL metadata, malware-scan state, Shared Audit for mutations, and module-owned download access auditing.

## Excluded scope and boundaries

- No public Blob URLs or SAS URLs; no file bytes in PostgreSQL.
- No per-file visibility scopes, department filters, or client-selected visibility in V1.
- No modification of another employee's logical file except through CEO authority.
- Profile photos and Chat attachments may reuse stored objects but do not automatically become repository files.
- No folders, tags, categories, or linked-business-resource behavior in V1.

## Authorization summary

Every active employee may upload, view, and download eligible clean non-archived repository files company-wide. Only the original uploader and CEO may rename, replace, archive, or restore a logical file. Archived direct access and `includeArchived` inclusion follow D-014. Deactivation removes normal access.

## Data and integration boundaries

File Storage foundation owns `stored_file_objects`; Files Repository owns logical files, immutable versions, and access-audit rows. Public submission attachment reuse or adaptation remains behind public-site reconciliation.

## Expected implementation locations

- Files Repository production module under `src/Modules/FilesRepository/` as approved by D-014.
- File Storage foundation ownership ratified; concrete module layout implemented only when authorized.
- Security, authorization and storage integration tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- D-014 is **Accepted / owner-ratified**. Backend is **implemented** (migration `20260920151313_AddFilesRepository`). Automated validation is **complete**. Manual acceptance pending.
- Complete public reconciliation before sharing or adapting public submission attachments.

## Required completion evidence

- Active/inactive, uploader/other-user/CEO and private-download authorization tests.
- Scan-state, version replacement, archive/restore, audit and storage-failure tests.
- Upload/download smoke tests and independent review approval.

## Normative references

- [D-014 Files Repository physical and behavior](../../docs/internal-system/decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md)
- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
