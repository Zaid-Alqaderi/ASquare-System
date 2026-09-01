# A.Square Internal System — Vendor Directory

## Document status

Approved Requirements Wave 4. This standalone document combines the Vendor Directory requirements and logical data model.

## 1. Purpose

The Vendor Directory stores authorized internal information about vendors used by the company, including contacts, services, links, and collaboration notes.

## 2. Authority and lifecycle

1. The Events Head and CEO may create, update, archive, and restore vendors.
2. Events employees, all five Administration Committee members, and CEO may view vendors.
3. Global administrators and non-Events Heads receive view access through committee membership but cannot modify vendors.
4. Other employees cannot view the directory.
5. Vendor records are archived rather than permanently deleted.

## 3. Vendor information

Vendor records capture:

- Vendor or company name.
- Category.
- Description and services provided.
- Contact person, phone, and email.
- Location or address.
- Website or social links.
- Internal notes.
- Active, inactive, or archived status.
- Creation and update attribution.

## 4. Authorization matrix

| Actor | View full record | Create/update/archive/restore |
| --- | --- | --- |
| Active Events employee | Yes | No |
| Events Head | Yes | Yes |
| Other Department Head | Yes through committee membership | No |
| Global administrator | Yes through committee membership | No |
| CEO | Yes | Yes |
| Other employee | No | No |

Committee membership is distinct from the global `Administration` security role. Authorization is derived from active employee status, active department membership, scoped Head role assignment, and active Administration Committee membership.

## 5. Logical data model

### 5.1 `vendors`

Main internal vendor record, archived rather than permanently deleted.

| Column | Meaning and rule |
| --- | --- |
| `id` | Vendor UUID. |
| `display_name` | Vendor or company name. |
| `category` | General vendor category. |
| `description`, `address` | Internal description and location. |
| `internal_notes` | Collaboration notes visible to authorized viewers. |
| `status` | `Active`, `Inactive`, or `Archived`. |
| `created_by_employee_id` | Events Head or CEO. |
| `created_at`, `updated_at` | UTC record timestamps. |
| `archived_at`, `archived_by_employee_id` | Archive attribution. |
| `row_version` | Optimistic-concurrency token. |

### 5.2 `vendor_contacts`

Normalized vendor contacts prevent repeating groups and comma-separated values.

| Column | Meaning |
| --- | --- |
| `id`, `vendor_id` | Contact and vendor identifiers. |
| `full_name`, `job_title` | Contact identity and role. |
| `email`, `phone_number` | Contact details. |
| `is_primary` | Primary-contact marker. |
| Timestamps | UTC creation/update values. |

At most one active primary contact is permitted per vendor.

### 5.3 `vendor_service_offerings`

Normalized services supplied by a vendor.

| Column | Meaning |
| --- | --- |
| `id`, `vendor_id` | Offering and vendor identifiers. |
| `service_name` | Vendor service name. |
| `description` | Internal offering description. |
| `created_at` | UTC creation timestamp. |

### 5.4 `vendor_links`

Normalized website and social links.

| Column | Meaning |
| --- | --- |
| `id`, `vendor_id` | Link and vendor identifiers. |
| `link_type` | Link classification. |
| `url` | Validated HTTPS URL. |
| `created_at` | UTC creation timestamp. |

## 6. Behavior and invariants

1. Child collections are normalized and reconciled during an authorized vendor update.
2. Vendor links must use HTTPS URLs.
3. One active primary contact is allowed per vendor.
4. Archived vendors disappear from normal active lists and remain available only through authorized archive filtering.
5. Updates use optimistic concurrency.
6. Sensitive create, update, archive, restore, and status operations are audited.
7. Normal operations do not hard-delete vendor records.

