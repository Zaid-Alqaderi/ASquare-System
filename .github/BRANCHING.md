# Branching Guide

A beginner-friendly guide to how we use Git branches on this project. If you're new to Git, read this top to bottom — it will save you from the most common mistakes.

> Source of truth: [`docs/rules.md` § 9 Git & Branching](../docs/rules.md).
> This file explains **how** to follow those rules day-to-day.

---

## 1. The Golden Rules (read first)

1. **`main` is always production-ready.** If it's broken, it doesn't go in `main`.
2. **Never work directly on `main`.** Always cut a new branch.
3. **Never force-push to `main`** (`git push --force`). Ever.
4. **Every change goes through a Pull Request** — even when you're working alone.
5. **Delete your branch after it's merged.** Keep the branch list clean.

---

## 2. Branch Naming

Every branch name has two parts:

```
<type>/<short-description>
```

### Allowed types

| Type       | Use it when...                                             |
| ---------- | ---------------------------------------------------------- |
| `feature/` | You're adding something new (an endpoint, a page, a form). |
| `fix/`     | You're fixing a bug.                                       |
| `chore/`   | Tooling, dependencies, config, CI, non-code housekeeping.  |
| `refactor/`| You're restructuring code without changing behavior.       |
| `docs/`    | Documentation-only changes.                                |
| `test/`    | Adding or improving tests only.                            |

### Description rules

- Use **kebab-case** (words separated by hyphens): `event-registration`, not `eventRegistration` or `event_registration`.
- Keep it **short** (2–5 words).
- Describe **what the branch does**, not how.
- No issue numbers, names, or dates in the branch name.

### Good examples

```
feature/event-registration
feature/user-profile-page
fix/login-redirect-loop
fix/null-pointer-in-payment-service
chore/update-dependencies
chore/add-github-actions
refactor/extract-payment-service
docs/add-api-error-reference
test/add-event-service-unit-tests
```

### Bad examples (and why)

| Branch name             | Why it's wrong                                     |
| ----------------------- | -------------------------------------------------- |
| `my-branch`             | No type, no meaning.                               |
| `feature`               | Missing description.                               |
| `feature/stuff`         | "stuff" tells nobody anything.                     |
| `Feature/NewLogin`      | Wrong case — use lowercase kebab-case.             |
| `feature/new_login`     | Use hyphens, not underscores.                      |
| `fix/issue-42`          | Describe the problem, not the ticket number.       |
| `feature/asstorer-work` | Branches describe work, not people.                |
| `main-fix`              | Never put `main` in a branch name, just cut a new one. |

---

## 3. The Day-to-Day Workflow

### Step 1 — Make sure `main` is up to date

Always start from the latest `main`:

```bash
git checkout main
git pull origin main
```

### Step 2 — Create your branch

```bash
git checkout -b feature/event-registration
```

That single command does two things:

- Creates the branch.
- Switches you onto it.

> If you forget to cut a branch and accidentally commit on `main` — **don't push**. Ask for help. It's fixable, but only before you push.

### Step 3 — Do your work

Make changes, stage them, commit them (see [`COMMITS.md`](./COMMITS.md)).

### Step 4 — Push the branch to GitHub

The **first** time you push a new branch:

```bash
git push -u origin feature/event-registration
```

The `-u` sets the "upstream" so that from now on you can just run:

```bash
git push
```

### Step 5 — Open a Pull Request

- Open a PR from your branch into `main`.
- Fill out the PR template (checkboxes matter — don't skip them).
- Wait for CI to pass before asking for review.

### Step 6 — After the PR is merged

Clean up:

```bash
git checkout main
git pull origin main
git branch -d feature/event-registration           # delete the local branch
git push origin --delete feature/event-registration # delete the remote branch (if not auto-deleted)
```

---

## 4. Keeping Your Branch Up To Date with `main`

While you're working, other people (or you, in other branches) may merge things into `main`. Your branch can fall behind.

**Use merge, not rebase**, unless you know what you're doing:

```bash
git checkout main
git pull origin main
git checkout feature/event-registration
git merge main
```

Resolve any conflicts, commit, and push.

> Why merge and not rebase? Rebase rewrites history. If you've already pushed your branch and someone else has pulled it, rebase will cause pain. Stick to merge until you're comfortable.

---

## 5. Common Mistakes & How to Fix Them

### "I committed to `main` by accident"

**Before pushing:**

```bash
git branch feature/my-work         # save your work on a new branch
git reset --hard origin/main       # reset main back to what's on GitHub
git checkout feature/my-work       # continue your work on the new branch
```

**After pushing:** stop and ask for help. Do not force-push `main`.

### "I named my branch wrong"

Rename it locally and on the remote:

```bash
git branch -m feature/correct-name                     # rename local
git push origin -u feature/correct-name                # push the renamed branch
git push origin --delete feature/old-wrong-name        # delete the old remote branch
```

### "My branch is really far behind `main`"

Merge `main` in (see §4). Don't reset, don't rebase. If there are many conflicts, fix them one file at a time and commit the merge.

### "I want to throw away everything on my branch"

```bash
git checkout main
git branch -D feature/abandoned-branch          # force delete local
git push origin --delete feature/abandoned-branch
```

---

## 6. One-Branch-Per-Concern

A branch exists to deliver **one logical change**. If halfway through a `feature/` branch you discover an unrelated bug:

- Don't fix it on the same branch.
- Commit/stash what you have, go back to `main`, cut a new `fix/` branch for the bug, and finish that separately.

Small, focused branches = easier reviews = faster merges = fewer bugs.

---

## 7. Quick Checklist Before You Push

- [ ] Branch name follows `type/short-description` (kebab-case).
- [ ] Type matches the actual work (`feature/`, `fix/`, `chore/`, etc.).
- [ ] Branch is cut from the latest `main`.
- [ ] You're not on `main` (`git branch --show-current` — verify).
- [ ] Every commit on the branch follows the [commit rules](./COMMITS.md).

---

## 8. Where to Learn More

- [Pro Git book (free)](https://git-scm.com/book/en/v2) — chapters 1–3 cover everything you need for day-to-day work.
- [GitHub Flow overview](https://docs.github.com/en/get-started/using-github/github-flow) — the branching model we use.
- [`docs/rules.md` § 9](../docs/rules.md) — the authoritative rules.
- [`COMMITS.md`](./COMMITS.md) — how to write commit messages.
