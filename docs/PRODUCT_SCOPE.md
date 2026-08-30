# Product Scope

## Goal

Provide the backend capabilities needed by A Square's internal system to manage selected public-website content, manage careers and services, review their incoming submissions, and support internal chat.

## In-scope features

| ID | Product feature | Backend interpretation |
| --- | --- | --- |
| 1 | Website content change | Authenticated draft, publish, unpublish, archive, restore, and reorder operations over the existing D-20 content model |
| 2 | Add careers | Create and manage career opportunities that feed the public careers APIs |
| 3 | View submitted careers | Department-scoped application inbox, detail, Clean CV access, history, and approved workflow actions |
| 4 | Add services | Create and manage Department-owned services and service catalog order |
| 5 | View submitted services | Department-scoped service-request inbox, detail, Clean attachment access, history, and approved workflow actions |
| 14 | Internal chat | Direct messages and system-managed General, Department, and Administration conversations |

## Users

- Employee
- Head
- Administration
- CEO

Authentication is implemented by another owner. This backend consumes authenticated identity and enforces authorization.

## Primary journeys

### Content publishing

1. Administration or CEO opens existing published content.
2. They save a new immutable draft revision.
3. They review the draft and publish it with an expected version.
4. The public API immediately projects only the new published revision.
5. Publication actor and correlation data remain auditable.

### Career opportunity

1. Administration or CEO creates a Draft opportunity under a Department.
2. They add ordered skills and validate the slug, content, engagement type, and deadline.
3. They open/publish the opportunity.
4. The landing page reads it from the existing public careers endpoint.
5. Closing or archiving removes it from public results without deleting application history.

### Career application review

1. The landing page submits an application through the existing public endpoint after its production gates are enabled.
2. The application remains outside the business inbox until its submission security state is `Clean` and its business status exists.
3. An authorized internal user lists and opens the application within allowed Department scope.
4. Clean CV download is mediated and audited by the Internal API.
5. Approved workflow actions use optimistic concurrency and append-only history.

### Service and service request

The same pattern applies to a Department-owned Service and its incoming Service Requests. A request may target a Department without selecting a specific Service.

### Chat

1. Every active internal user belongs to General.
2. Department members belong to their Department conversation; Administration users and the CEO are included in every Department conversation.
3. Administration users and the CEO belong to the Administration conversation.
4. Any two active internal users may use one direct conversation.
5. Messages are persisted before realtime notification is broadcast.

## MVP exclusions

- Authentication implementation, account provisioning, password reset, or in-app role assignment.
- Public applicant/customer accounts or public submission status lookup.
- Arbitrary custom group chats, chat attachments, reactions, threads, voice/video, presence, typing indicators, or message search.
- Calendar, task management, vendors, budgets, files repository, profiles, and meeting modules.
- Portfolio authoring, legal-page authoring, meeting booking, analytics dashboards, CSV export, or bulk submission actions.
- Editing submitted applicant/requester data.
- Direct browser access to PostgreSQL or Blob Storage.

## Success criteria

- The landing page's existing public read contracts remain compatible.
- Internal actions are authenticated externally and authorized by this backend.
- Department and conversation boundaries are enforced server-side.
- Public submissions cannot expose non-Clean files or bypass locked readiness controls.
- Content and workflow history is attributable and concurrency-safe.
- Chat history survives process restart and delivers realtime events after persistence.
- The abuse cases in [THREAT_MODEL.md](THREAT_MODEL.md) have preventative controls and automated evidence defined in [TESTING.md](TESTING.md).
