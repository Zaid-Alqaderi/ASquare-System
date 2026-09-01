# Open Questions and External Inputs

These items do not invalidate the product/architecture pack. They identify where coding may proceed behind abstractions and where production must remain blocked.

## Required before WP0

### Backend source ownership

Resolved for the current product scope: the Website repository remains the
owner of public content, careers, services, and submission data. The Internal
repository owns only Internal data (Chat plus the staff-directory projection)
and consumes Website-owned data through the committed public HTTPS API. Do not copy Website entities, EF
migrations, connection strings, or storage credentials into this repository.

## Required before production auth wiring

Owned by the authentication contributor:

- Authentication scheme/provider and Internal Host middleware contract.
- Token audience/issuer.
- Exact tenant/object/business-role/Department/group claim names.
- How Department memberships and active staff are synchronized.
- Exact mapping from business roles to Internal capabilities and the committee
  membership projection.
- Offboarding/session-revocation behavior.
- Production internal portal origin and CORS configuration.

Agents may use abstractions and test identities before these arrive. Production must fail closed.

## Submission workflow integration

The Website API now exposes the protected inbox, workflow-transition, and
mediated clean-file contract. The Internal routes proxy it and remain fail
closed when the Website, workload identity, or clean-file provider is
unavailable. Remaining questions are production tenant/provider evidence and
staging verification; do not create local Website data copies.

## Chat decisions before WP8/WP9 completion

- Final message edit/delete window; current default is 15 minutes.
- Final chat retention and legal-hold/export process.
- The identities and synchronization source for the five Administration Committee members.
- Source and cadence for staff/Department membership synchronization (the
  Internal persistence and synchronizer port are implemented).
- Expected Internal Host production instance count.
- Redis SignalR endpoint/credentials if instance count exceeds one; wiring and a
  fail-closed startup switch are implemented.

## Content/career decisions before production

- Maximum career opportunity description length for internal writes.
- Whether Closed opportunities may be reopened in MVP (current provisional rule: yes when deadline is future/null).
- Whether content publication needs two-person approval; current scope allows Global Administrator or CEO to publish independently.
- Cache invalidation beyond existing TTLs, if immediate global propagation is required.

## Infrastructure and compliance gates

- Live Azure subscription/resource names and managed identities.
- Private Blob containers and Defender scan-result integration.
- Published immutable privacy-policy version and approved notice.
- Production domain/hostname and Entra tenant/licensing evidence.
- Approved deployment region, transfer assessment, RPO/RTO, retention jobs, and incident runbooks.
- SignalR scale-out infrastructure if required.

No credential, tenant/group ID, domain, storage key, SAS, or production URL should be placed in this document.
