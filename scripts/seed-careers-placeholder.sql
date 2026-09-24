-- =====================================================================================================================
-- PLACEHOLDER Careers openings (D-033 M8). NOT a migration and NOT EF InsertData.
--
-- Purpose : give a freshly reset environment a few visible openings so the public Careers page is not empty.
-- Content : every title, summary and description below is a PLACEHOLDER written by engineering, not approved
--           recruiting copy. Replace or archive these rows through the CMS before launch.
-- Safety  : idempotent. Re-running never duplicates or overwrites rows: it inserts by slug and skips existing ones.
--           Departments are the ones seeded by InitialInternalFoundation (10000000-...-0001 IT Solutions,
--           ...-0002 Marketing, ...-0003 Events).
-- Usage   : psql "$INTERNAL_DB" -v ON_ERROR_STOP=1 -f scripts/seed-careers-placeholder.sql
-- =====================================================================================================================

BEGIN;

INSERT INTO internal.career_opportunities
    (id, department_id, title, slug, summary, description, engagement_type, status, published_at, deadline,
     display_order, created_at, updated_at)
VALUES
    ('c0000000-0000-4000-8000-000000000001',
     '10000000-0000-0000-0000-000000000001',
     '[Placeholder] Software Engineering Intern',
     'placeholder-software-engineering-intern',
     'Placeholder opening: help build and operate A Square digital products.',
     'PLACEHOLDER COPY. This opening exists only so the Careers page has content in non-production environments. Replace before launch.',
     'internship', 'Open', now(), NULL, 1, now(), now()),
    ('c0000000-0000-4000-8000-000000000002',
     '10000000-0000-0000-0000-000000000002',
     '[Placeholder] Marketing Associate',
     'placeholder-marketing-associate',
     'Placeholder opening: support brand, content and campaign work.',
     'PLACEHOLDER COPY. This opening exists only so the Careers page has content in non-production environments. Replace before launch.',
     'part-time', 'Open', now(), NULL, 2, now(), now()),
    ('c0000000-0000-4000-8000-000000000003',
     '10000000-0000-0000-0000-000000000003',
     '[Placeholder] Event Coordination Volunteer',
     'placeholder-event-coordination-volunteer',
     'Placeholder opening: assist with logistics for campus and professional events.',
     'PLACEHOLDER COPY. This opening exists only so the Careers page has content in non-production environments. Replace before launch.',
     'contract', 'Open', now(), NULL, 3, now(), now())
ON CONFLICT (slug) DO NOTHING;

COMMIT;
