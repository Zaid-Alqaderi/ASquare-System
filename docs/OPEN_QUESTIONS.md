# Open Questions and External Inputs

These items do not invalidate the product/architecture pack. They identify where coding may proceed behind abstractions and where production must remain blocked.

## Required before WP0

### Backend source ownership

Confirm how the canonical `backend/` at `ASquare-Main-Website` snapshot `4804a393a689a6ddaafc8a872a3aad6d60efdd2b` should move into this repository:

- History-preserving subtree/filter move, or
- Reviewed copy followed by removal from the website repository.

Do not restore the obsolete local `6d48745` scaffold as the final baseline.

## Required before production auth wiring

Owned by the authentication contributor:

- Authentication scheme/provider and Internal Host middleware contract.
- Token audience/issuer.
- Exact tenant/object/business-role/Department/group claim names.
- How Department memberships and active staff are synchronized.
- Exact mapping from business roles to D-18 capability tuples.
- Offboarding/session-revocation behavior.
- Production internal portal origin and CORS configuration.

Agents may use abstractions and test identities before these arrive. Production must fail closed.

## Submission workflow clarification

The user-approved feature matrix grants inbox access but does not by itself assign D-18 reviewer/decision transitions. Confirm which business-role/group mappings receive:

- `CareerReviewer`
- `CareerDecisionManager`
- `ServiceRequestReviewer`
- `ServiceRequestDecisionManager`
- `SubmissionAuditor`
- `PrivacyOperator`

Do not infer that CEO or Administration has universal Department scope; use explicit mapped Departments.

## Chat decisions before WP8/WP9 completion

- Final message edit/delete window; current default is 15 minutes.
- Final chat retention and legal-hold/export process.
- Whether Administration includes one or multiple users and whether all are in every Department conversation (current approved interpretation: yes).
- Source and cadence for staff/Department membership synchronization.
- Expected Internal Host production instance count.
- Realtime scale-out provider if instance count exceeds one.

## Content/career decisions before production

- Maximum career opportunity description length for internal writes.
- Whether Closed opportunities may be reopened in MVP (current provisional rule: yes when deadline is future/null).
- Whether content publication needs two-person approval; current scope allows Administration or CEO to publish independently.
- Cache invalidation beyond existing TTLs, if immediate global propagation is required.

## Infrastructure and compliance gates

- Live Azure subscription/resource names and managed identities.
- Private Blob containers and Defender scan-result integration.
- Published immutable privacy-policy version and approved notice.
- Production domain/hostname and Entra tenant/licensing evidence.
- Approved deployment region, transfer assessment, RPO/RTO, retention jobs, and incident runbooks.
- SignalR scale-out infrastructure if required.

No credential, tenant/group ID, domain, storage key, SAS, or production URL should be placed in this document.
