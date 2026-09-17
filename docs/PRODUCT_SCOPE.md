# Product Scope

## Goal

Deliver the internal-system capabilities needed for website content, careers,
career submissions, services, service requests, and employee chat. The Internal
Backend is a separate application and database from the Website Backend. It
uses the committed Website HTTP APIs for Website-owned reads and management; it
does not recreate or connect to website-owned tables. The Website protected
management/inbox contract is the source of truth, and the Internal proxy
remains fail-closed when that dependency or its production providers is
unavailable.

## In-scope features

| ID | Product feature | Backend interpretation |
| --- | --- | --- |
| 1 | Website content | Consume published Website content; proxy management through the Website management API |
| 2 | Careers | Consume published/open opportunities; proxy authoring through the Website management API |
| 3 | Career submissions | Read Clean submissions and proxy CEO-only workflow through the Website inbox API |
| 4 | Services | Consume published services; proxy authoring through the Website management API |
| 5 | Service requests | Read Clean requests and proxy CEO-only workflow through the Website inbox API |
| 14 | Chat | Direct messages and user-created group conversations with membership, history, unread state, and optional attachments |

## Users and authority

- Employee
- Head of Department
- Global Administrator
- CEO

Administration Committee membership is a separate submission-inbox attribute,
not a replacement for Global Administrator and not a universal administrative
role. Authentication and staff provisioning are external; this backend consumes
the trusted actor projection and enforces resource authorization.

## Primary journeys

### Website content

1. A CEO or Global Administrator opens a website content aggregate.
2. The Internal Backend reads the committed Website public API.
3. The public API projects only the Website Backend's published revision.

### Careers and services

1. Internal users read published career opportunities or services through the
   Website public API.
2. Authorized users author through the protected Website management API via the
   Internal proxy; no local duplicate is permitted.

### Submission review

1. The public Website Backend accepts an application/request only through its existing fail-closed intake.
2. CEO and Administration Committee members can view Clean submissions in the internal inbox.
3. Only the CEO may change status, approve/reject/progress, assign, or add an internal note.
4. Every transition records the previous/new status, CEO actor, UTC timestamp, and optional note. Notifications are sent only when explicitly selected by the CEO.

### Chat

1. Any active employee can start a direct conversation with another active employee.
2. Any active employee can create a custom group; the creator is owner and may appoint admins.
3. Only active members can read or send messages. Removed members retain no future access while history is preserved.
4. Messages are persisted before realtime notification. Attachments use the shared File Repository with chat-specific membership authorization.

## MVP exclusions

- Authentication implementation, account provisioning, password reset, or in-app role assignment.
- Public applicant/customer accounts or public submission status lookup.
- Automatic General/Department/Administration chat rooms.
- Reactions, threads, voice/video, presence, typing indicators, message search, external guests, and automatic retention deletion.
- Calendar, task management, vendors, profiles, and other internal modules not listed above.
- Physical deletion of website-owned opportunities, services, submissions, or files.
- Direct browser access to PostgreSQL, Blob Storage, or the Website Backend database.

## Success criteria

- Existing public Website API contracts remain compatible.
- Website-owned data is changed only through authenticated Website Backend APIs.
- CEO-only submission mutation is enforced server-side; committee visibility is read-only.
- Heads are limited to their own Department for careers and services.
- Global Administrators manage content and view submissions but cannot manage careers/services or mutate submissions.
- Chat membership, sender identity, attachment scope, ordering, and unread cursors are enforced server-side.
