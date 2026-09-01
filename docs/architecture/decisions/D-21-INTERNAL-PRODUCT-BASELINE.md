---
title: "D-21 — Internal product roles, ownership, and chat baseline"
version: "1"
status: "Locked by INT-19 on 2026-09-01"
---

# D-21: Internal product roles, ownership, and chat baseline

This decision records the role and feature rules from the supplied
Authentication Strategy, Internal System Requirements, and System Internal Data
Model documents. It applies to this Internal System; immutable public Website
decisions remain governed by D-12 through D-20.

## Roles

The canonical business roles are Employee, Head of Department, Global
Administrator, and CEO. Administration Committee membership is a separate
read-only submission-inbox attribute for the five committee members.

- Global Administrator and CEO manage website content.
- CEO and a Head manage careers/services, with the Head restricted to the owning Department.
- CEO and committee members read career applications/service requests.
- Only CEO changes submission status, approves/rejects/progresses, assigns, or adds an internal note.
- All four roles may use Chat, subject to conversation membership.

The historical D-18 reviewer/decision-manager tuples remain provenance and are
not copied into new Internal API routes.

## Website boundary

Website content, careers, services, submissions, publication/workflow state, and
files remain Website Backend-owned. The Internal Backend uses the committed
Website public HTTPS API for reads and the protected Website integration
contract for management and submissions. It never connects to or duplicates
Website tables. Calls remain fail-closed when the Website, workload identity, or
clean-file provider is unavailable.

## Chat

Chat has only Direct and custom Group conversations. Any active employee can
create either. Direct membership is immutable and limited to two members.
Groups have an owner and optional admins; owners/admins manage membership and
must transfer ownership before leaving. Removed/deactivated members lose future
access while history remains. Messages are ordered, idempotent, editable/deletable
by their sender for the approved window, and support staged private attachment
references under a chat-specific membership scope. The current provider stores
opaque files in the configured private filesystem quarantine and permits
downloads only after `Clean`.

The Internal PostgreSQL database is canonical for chat. REST is the persistence
source of truth; SignalR events are emitted only after commit and clients recover
missed events through authorized history. Automatic General/Department/
Administration rooms are out of scope.

## Consequences

The Internal Backend has its own PostgreSQL migration stream and post-commit
SignalR publisher. The independent `/internal` portal uses Internal APIs only.
Website management endpoints, workload identity, committee synchronization,
production token claims, and live attachment/email providers remain external
deployment gates. The Internal side provides typed public-read and
management/submission proxy clients plus a migration-backed staff projection.
Management remains fail closed until the Website and workload identity are
available.
