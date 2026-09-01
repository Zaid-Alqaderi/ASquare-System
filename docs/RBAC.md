# RBAC and Resource Authorization

## Ownership boundary

Authentication and staff provisioning are external. The authentication owner
proves identity and supplies a trusted actor projection. The Internal Backend
decides whether that actor may perform an operation on a specific resource.
Never authorize from UI visibility or client-supplied role/Department fields.

## Business-role matrix

| Feature | Employee | Head of Department | Global Administrator | CEO |
| --- | ---: | ---: | ---: | ---: |
| Website content management | No | No | Yes | Yes |
| Career opportunity management | No | Own Department | No | Yes |
| Career submission inbox | No | No | Read all | Read all |
| Career submission status/approval | No | No | No | Yes |
| Service management | No | Own Department | No | Yes |
| Service-request inbox | No | No | Read all | Read all |
| Service-request status/approval | No | No | No | Yes |
| Internal chat | Yes | Yes | Yes | Yes |

Administration Committee membership is orthogonal to the business-role matrix:
any of the five committee members may view all career applications and service
requests, but committee membership grants no mutation authority.

## Named capabilities

| Capability | Employee | Head | Global Administrator | CEO |
| --- | ---: | ---: | ---: | ---: |
| `Content.ReadInternal` | No | No | Yes | Yes |
| `Content.Manage` | No | No | Yes | Yes |
| `CareerOpportunity.Manage` | No | Own Department | No | Yes |
| `CareerApplication.Read` | No | No | Committee/read projection | Committee/read projection |
| `CareerApplication.Manage` | No | No | No | Yes |
| `Service.Manage` | No | Own Department | No | Yes |
| `ServiceRequest.Read` | No | No | Committee/read projection | Committee/read projection |
| `ServiceRequest.Manage` | No | No | No | Yes |
| `Chat.Use` | Yes | Yes | Yes | Yes |

“Own Department” is a server-side resource check against the authenticated
actor's immutable Department mapping. Global Administrator and CEO content
access is global. Committee/read access is determined from the trusted
committee projection, never from a request body or query string.

## Resource and operation rules

- Default deny. Return `403` for an authenticated actor lacking authority; use `404` when cross-scope existence must be hidden.
- Heads may manage only career opportunities and services owned by a Department in their actor projection.
- Global Administrators cannot manage careers/services and cannot change any submission status or approval.
- The CEO is the only actor permitted to transition, approve/reject/progress, assign, or add an internal note to a submission.
- Employee, Head, and Global Administrator cannot elevate themselves by submitting a different role, committee flag, Department, status, sender, or audit value.
- All successful privileged operations write an append-only audit record without message bodies or unnecessary PII.

## Required actor contract

Application code consumes a provider-neutral actor abstraction with at least:

```text
tenantId
objectId
displayNameSnapshot (optional)
businessRole
departmentIds
isAdministrationCommitteeMember
capability tuples and scope-group identifiers (when supplied by the auth owner)
```

Exact token claims, Entra group IDs, and machine-token details are external. Raw
claim parsing belongs at the Host/auth adapter boundary, never in Domain code.

## Chat authorization

Every operation requires `Chat.Use` and active membership in the conversation.
Direct conversations contain exactly two active employees. Custom groups have a
creator owner, optional admins, and explicit active membership. Owners/admins
may add or remove group members; direct membership is immutable. Removing or
deactivating a member blocks future reads, sends, edits, downloads, and SignalR
joins while preserving historical rows.

## Website integration authorization

Website content, careers, services, and submission data remain Website Backend
owned. Internal commands use protected, authenticated service-to-service routes
and a short-lived machine identity. The Website Backend re-authorizes the
operation and records its own audit. Anonymous public `/api/v1` routes are not
used as an employee mutation channel.
