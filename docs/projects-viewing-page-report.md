# Projects viewing page — report

Branch `integration/internal-system`, frontend only. No branch created, nothing committed.

## Scope decisions confirmed before building

- **No backend API exists yet** for the Projects module (Phase 1 was schema-only). Built the full UI now with real
  fetch calls through the same `api.client`/resource/mutation pattern every other feature uses. Every endpoint it
  calls is documented as provisional in `shared/lib/api/api.config.ts` and `shared/lib/api/types/projects.types.ts`
  (`GET .../overview`, `GET .../board`, `PATCH .../board/cards/{id}/move`, `POST .../board/columns/{id}/cards`,
  `GET/DELETE .../members`, `GET .../docs`, `GET .../files`, `GET .../chat`, `PATCH .../rename`). Until Phase 2 ships
  these, every tab except the sticky shell shows the app's real 404/error state, not a crash.
- **`features/work/components/Projects`** (department/manager/deadline/progress, its own creation flow and drawer)
  is Calendar's `Project` entry type (AGENTS.md §8) and is untouched — not routed to, not imported from, not modified.
  Confirmed per D-040: the two "Projects" share only a name.
- **`@dnd-kit/core` + `@dnd-kit/sortable` + `@dnd-kit/utilities`** added at exact versions 6.3.1 / 10.0.0 / 3.2.2.

## Route

`src/app/(workspace)/(standard)/projects/[id]/page.tsx` — new, separate from `/work/projects`. Async Server
Component awaiting `params: Promise<{ id: string }>` (this Next.js version's convention; verified against
`node_modules/next/dist/docs` per the repo's own AGENTS.md warning before writing it).

## Component tree

```
ProjectPage                                    (features/projects/components/ProjectPage)
├─ ProjectHeader                                sticky top-16 z-10; name (click-to-edit if role=Manager),
│                                                status Badge, owner UserAvatar, AvatarStack (max 5 + "+N")
└─ <Suspense> (useSearchParams boundary)
   └─ ProjectTabs                               role=tablist, tab state in ?tab=, keyboard nav (mirrors
      │                                         ProfileTabs' visual language; URL instead of useState)
      ├─ OverviewTab (default)
      │  ├─ MetadataCard                        description, start/end date, owner
      │  ├─ ActivityFeed                        last 10 SharedAudit-style events from the overview payload
      │  ├─ BoardSummary                        5 column chips + live counts, Link → ?tab=board
      │  └─ RecentList × 2                      recent docs / recent files, Link → ?tab=docs|files
      ├─ BoardTab
      │  ├─ DndContext (PointerSensor, closestCorners)
      │  ├─ BoardColumn × N                     header (name+count), droppable+SortableContext, "+ Add task"
      │  │  └─ BoardTaskCard × N                 useSortable; title, assignee avatar, due chip (red if overdue)
      │  ├─ DragOverlay
      │  └─ TaskDetailPanel                     SidePanel (Sheet), opened on card click, not a route change
      ├─ DocsTab                                 list: title, updated_by, RelativeTime
      ├─ FilesTab                                list: displayName, uploaded_by, RelativeTime
      ├─ ChatTab                                 shows whether chat_conversations.project_id is linked; links to
      │                                          /communication/chat (no Chat internals touched, D-040/D-034)
      └─ MembersTab                              role badge per member; Manager can remove (soft delete, D-040)
```

## shared/ui reused vs. created

**Reused as-is:** `Badge`, `Avatar`, `UserAvatar`, `Panel`, `RelativeTime`, `data-panels/Notice`,
`data-panels/format` (`formatDateOnly`, `formatInstant`). Tab bar keyboard nav and markup pattern copied from
`features/profile/components/ProfileTabs` (only the state source differs: URL vs `useState`), per the instruction
to match the app's existing tab language. Card visual language (rounded-xl/border/shadow-card, Avatar rings, due
chip) matches `features/work/components/Tasks/TaskCard`.

**Created (checked first, no equivalent existed):**
- `shared/components/ui/AvatarStack.tsx` — overlapping avatars + "+N" overflow, composed from `Avatar`.
- `shared/components/ui/SidePanel.tsx` — generic Sheet/Drawer; extracted from the ad hoc overlay markup that
  `features/work/components/Projects/ProjectDrawer` already had inline, so it stops being duplicated a second time.
- `shared/providers/ToastProvider.tsx` (+ `useToast`) — no toast primitive existed anywhere in the app; the brief
  requires one for the optimistic-move rollback. Mounted in `AppProviders`, inside `AuthGate`.

## Verification

**Build:** `tsc --noEmit` clean, `next build` succeeds, `/projects/[id]` registers as a dynamic (`ƒ`) route.

**Live render, 0 tasks:** No `chromium-cli`/display/Playwright was available out of the box in this environment
(headless Chromium had to be installed from a local `~/Library/Caches/ms-playwright` cache; screenshots below are
from that real headless browser against the actual running `next dev` + Host, not a mock). As agreed beforehand,
`projects.client.ts`'s `overview`/`board` and `api.ts`'s `session.me` were temporarily replaced with fixture data
(5 named empty columns, one project, one member) so the real page could be exercised past `AuthGate` without the
separate Cloudflare human-identity login flow; both edits were reverted immediately after and confirmed absent
(`grep TEMP-VERIFY` — no matches) before the final `tsc`/`build` re-run above.

Confirmed on screen: all 5 columns (Backlog, Todo, In Progress, Review, Done) render with a 0 count badge and the
"No tasks here yet." dashed empty state; Overview's 3-column grid, board-summary chips and recent-docs/files panels
all populate from the one fixture payload; the tab bar's URL state works (`?tab=board`, `?tab=overview`); clicking
"+ Add task" optimistically shows then (correctly) rolls back with a toast once the real POST 404s; the Members tab,
left un-stubbed, shows the app's real "This item no longer exists or is not visible to you." error Notice instead of
crashing — confirming the not-yet-implemented tabs degrade gracefully.

## Known gaps / follow-ups

- Drag-and-drop only reorders on `dragEnd` (no live cross-column reflow while hovering); correct and optimistic, just
  not as fluid as a full `dragOver`-based implementation.
- Fractional positioning (`utils/position.utils.ts`) does not rebalance a shrinking gap from repeated inserts at the
  same spot — noted in its own comment, a later concern.
- Docs/Files/Members tabs are read (+ remove-member) only; no create/upload flow, since none was specified.
- Chat tab is a link-out only, by design (D-040 keeps Chat's own UI out of scope here).
- The Projects Application/Api layer this page calls does not exist yet; every tab beyond the header will show a
  real error state in production until Phase 2 ships it.
