---
title: Dedicated Internal Database and Migration Boundary
status: accepted-and-locked
date: 2026-09-02
---

# Decision

- Status: Accepted and locked
- Date: 2026-09-02

The internal system uses a dedicated PostgreSQL database shared by all internal modules. All internal physical business tables use the `internal` schema.

The public website retains its separate database, `DbContext` and migration history. Public/internal integration uses APIs or explicitly approved contracts. Internal tables cannot directly write public tables, and public tables cannot directly write internal tables. Public identifiers may later be stored only as approved integration references.

The internal `departments` table is authoritative for internal organizational membership. Public department records remain public-site records; future integration maps them through stable approved contracts.

The internal database has one `InternalSystemDbContext`, one migrations assembly, one model snapshot and one serialized migration sequence. A designated migration maintainer controls migration generation and conflict resolution. Feature authors own their tables and EF configurations but cannot create competing contexts or migration streams.

# Consequences

Public reconciliation remains open for Website Content, Careers, Services and Submission integration. It does not block migrations belonging exclusively to the dedicated internal database. It continues to block any migration or feature design that overlaps, recreates or directly writes the public migration stream.
