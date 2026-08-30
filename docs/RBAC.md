# RBAC and Resource Authorization

## Ownership boundary

Authentication is external. The authentication owner proves identity and supplies trusted actor data. This backend decides whether that actor may perform a specific operation on a specific resource.

Never authorize from UI visibility alone.

The primary implementation risks are broken object-level authorization, fail-open claim handling, and role-only checks without Department/conversation scope. Required avoidance patterns are in [SECURE_CODING.md](SECURE_CODING.md); the complete role/resource negative-test matrix is in [TESTING.md](TESTING.md).

## Business-role matrix

| Feature | Employee | Head | Administration | CEO |
| --- | ---: | ---: | ---: | ---: |
| 1. Website content management | No | No | Yes | Yes |
| 2. Career opportunity management | No | No | Yes | Yes |
| 3. Career application inbox | No | Yes | Yes | Yes |
| 4. Service management | No | No | Yes | Yes |
| 5. Service request inbox | No | Yes | Yes | Yes |
| 14. Internal chat | Yes | Yes | Yes | Yes |

## Named application capabilities

Business-role checks should be translated once into named policies/capabilities rather than repeated as role-string conditionals in controllers.

| Capability | Employee | Head | Administration | CEO |
| --- | ---: | ---: | ---: | ---: |
| `Content.ReadInternal` | No | No | Yes | Yes |
| `Content.Manage` | No | No | Yes | Yes |
| `CareerOpportunity.Manage` | No | No | Yes | Yes |
| `CareerApplication.Read` | No | Own Department | Explicit mapped scope | Explicit mapped scope |
| `Service.Manage` | No | No | Yes | Yes |
| `ServiceRequest.Read` | No | Own Department | Explicit mapped scope | Explicit mapped scope |
| `Chat.Use` | Yes | Yes | Yes | Yes |

“Own Department” and “explicit mapped scope” are server-side resource checks. No wildcard Department ID should be persisted or accepted from clients.

## Submission workflow capabilities

Existing upstream D-18 defines finer-grained workflow roles:

- `CareerReviewer`
- `CareerDecisionManager`
- `ServiceRequestReviewer`
- `ServiceRequestDecisionManager`
- `SubmissionAuditor`
- `PrivacyOperator`

These do not get replaced by the four business roles. The authentication/authorization integration must provide exact Department-scoped capability tuples. A user's business role may make an inbox visible, but a transition endpoint still requires the applicable D-18 capability.

Until the authentication owner supplies the production mapping:

- Implement authorization behind abstractions and named policies.
- Use deterministic fake identities only in tests.
- Do not enable production transition routes or public submission switches.
- Do not assume Head, Administration, or CEO automatically has every workflow transition.

## Required actor contract

The Internal Host must make a trusted actor available to Application code with at least:

```text
tenantId
objectId
displayNameSnapshot (optional)
businessRole
departmentIds
capability tuples: (capability/applicationRole, departmentId, scopeGroupId)
```

Exact claim names and token parsing are external and remain open. Domain/Application code consumes a provider-neutral actor abstraction and never parses raw claims.

## Content and catalog scope

- Administration and CEO may manage all approved website-content aggregates.
- Department and Service writes still validate that referenced Department roots exist and are not archived.
- Stable canonical Department slugs and `public_route_key` values are not editable through ordinary internal operations.
- Content management does not grant identity administration or submission-file access.

## Chat authorization

Every operation requires `Chat.Use` plus conversation membership.

| Conversation type | Membership |
| --- | --- |
| General | Every active internal user |
| Department | Active users in that Department, its Head(s), every Administration user, and CEO |
| Administration | Every Administration user and CEO |
| Direct | Exactly the two selected active internal users |

Rules:

- System-room membership is computed from trusted staff role/Department data.
- Ordinary users cannot add/remove members or leave General, Department, or Administration conversations.
- Direct conversation creation cannot include the caller plus more than one other user.
- A user removed from the organization or a Department loses future access after membership synchronization. Historical retention follows policy; membership removal does not delete messages.
- CEO/Administration inclusion in Department rooms does not grant unrelated submission access.

## Denials and audit

- Default deny.
- Return `403` for an authenticated actor lacking capability or resource scope; use `404` where revealing resource existence would leak cross-scope data.
- Log denied attempts as security telemetry without PII/message bodies.
- Persist successful content publication, workflow transition, Clean-file download, and privileged membership synchronization audit events.
- Do not record denied attempts in business status history.
