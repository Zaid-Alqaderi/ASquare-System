# 09 — Files Repository

**Status:** Not started

> Coordination only. Storage, authorization and public-attachment decisions remain subject to normative gates.

## Purpose

Coordinate a company-wide private file repository backed by authorized operations and immutable file versions.

## Included scope

- Upload, view and download for active employees.
- Uploader/CEO rename, replacement, archive and restore, with replacement creating a new version.
- Private Azure Blob storage, PostgreSQL metadata, malware-scan state and access auditing.

## Excluded scope and boundaries

- No public Blob URLs or file bytes in PostgreSQL.
- No modification of another employee's logical file except through CEO authority.
- Profile photos and Chat attachments may reuse stored objects but do not automatically become repository files.

## Authorization summary

Every active employee may upload, view and download eligible clean repository files. Only the original uploader and CEO may rename, replace, archive or restore a logical file. Deactivation removes normal access.

## Data and integration boundaries

File-storage foundation owns `stored_file_objects`; Files Repository owns logical files, immutable versions and access-audit rows. Public submission attachment reuse or adaptation remains behind public-site reconciliation.

## Expected implementation locations

- File-storage and repository production modules under `src/Modules/` as approved.
- Security, authorization and storage integration tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Ratify the feature physical model, contracts, exact constraints/indexes, owners and migration ordering.
- Approve exact file-size/type limits, malware-scanning configuration and Blob containers.
- Complete public reconciliation before sharing or adapting public submission attachments.

## Required completion evidence

- Active/inactive, uploader/other-user/CEO and private-download authorization tests.
- Scan-state, version replacement, archive/restore, audit and storage-failure tests.
- Upload/download smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
