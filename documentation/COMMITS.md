# Commit Message Guide

A beginner-friendly guide to writing commit messages on this project. If Git feels intimidating, this guide is for you.

> Current repository contribution and agent rules: [`AGENTS.md`](../AGENTS.md).
> This file provides the project's day-to-day commit-message guidance.

---

## 1. The Golden Rules (read first)

1. **One commit = one logical change.** Don't mix unrelated work.
2. **Use the imperative mood.** Write "add", not "added" or "adds".
3. **Prefix every commit with a type** (`feat`, `fix`, `chore`, etc.).
4. **Never commit secrets** (`.env`, API keys, passwords, tokens).
5. **Never commit broken code to `main`.** Work happens on branches.

---

## 2. The Format

```
<type>: <short imperative description>
```

- `<type>` — one of the allowed types below.
- `<short imperative description>` — written as if you're giving an order to the codebase.
- Keep the whole line **under 72 characters**.
- **Lowercase** after the colon. No period at the end.

### The "imperative mood" trick

A good commit message finishes this sentence:

> _"If applied, this commit will ___."_

- `feat: add event registration endpoint` → "...will **add event registration endpoint**." ✅
- `feat: added event registration` → "...will **added event registration**." ❌ (doesn't read right)
- `feat: adds event registration` → "...will **adds event registration**." ❌

Write it like you're telling Git what to do, not describing what you did.

---

## 3. Allowed Types

| Type       | Use it when...                                                       |
| ---------- | -------------------------------------------------------------------- |
| `feat`     | You're **adding** new functionality (endpoint, page, button, field). |
| `fix`      | You're **fixing a bug** (something was broken before).               |
| `refactor` | You're **restructuring** code — no behavior change.                  |
| `chore`    | Tooling, dependencies, config, build pipeline.                       |
| `test`     | You're **only** adding/changing tests.                               |
| `docs`     | You're **only** changing documentation or comments.                  |

> Tip: if you're not sure whether a change is a `feat` or a `fix`, ask yourself: "Did the user see this problem before?" Yes → `fix`. No → `feat`.

---

## 4. Good vs. Bad Examples

### ✅ Good

```
feat: add event registration endpoint
feat: add password reset form
fix: correct null handling in UserService
fix: prevent duplicate event sign-ups
refactor: extract payment logic into PaymentService
chore: update laravel to 11.5
chore: add github actions workflow for pest
test: add unit tests for EventService
docs: add api error response reference
```

Each one:

- Starts with a type.
- Uses imperative mood.
- Describes the change clearly.
- Fits on one line.

### ❌ Bad (and why)

| Commit message                          | What's wrong                                              |
| --------------------------------------- | --------------------------------------------------------- |
| `update`                                | No type, no meaning.                                      |
| `fix stuff`                             | "stuff" is not a description.                             |
| `WIP`                                   | Never commit "work in progress" to a shared branch.       |
| `feat: Added new login page.`           | Past tense + period at end.                               |
| `Fix: login bug`                        | Wrong case — `fix`, not `Fix`.                            |
| `feat - event registration`             | Wrong separator — use `:`.                                |
| `fix: fix bug`                          | Describes nothing. Which bug? Where?                      |
| `feat: add login page and fix payments` | Two unrelated changes in one commit — split them.         |
| `chore: asdf`                           | No.                                                       |

---

## 5. Atomic Commits

A commit should represent **one logical change**. Not "everything I did today".

### Example: a bad commit

You're adding event registration, and you also fix a typo in the footer, and you also bump a dependency.

❌ Bad:

```
feat: add event registration, fix footer, bump laravel
```

### Example: the same work, done right

✅ Good — three separate commits:

```
feat: add event registration endpoint
fix: correct typo in footer copyright
chore: bump laravel to 11.5
```

Now if the dependency bump breaks something, you can revert **only that commit** without losing the feature work.

### How to actually do this

Stage and commit files separately:

```bash
git add app/Services/EventService.php routes/api.php
git commit -m "feat: add event registration endpoint"

git add resources/views/layouts/footer.blade.php
git commit -m "fix: correct typo in footer copyright"

git add composer.json composer.lock
git commit -m "chore: bump laravel to 11.5"
```

Or stage parts of a single file interactively:

```bash
git add -p path/to/file.php
```

Press `y` to stage a chunk, `n` to skip, `s` to split a chunk into smaller pieces.

---

## 6. Writing a Longer Commit Body (Optional)

Most commits only need one line. But if a change needs explanation — **why** it was made, a trade-off, a link to context — add a body.

Format:

```
<type>: <short description>
<blank line>
<longer explanation — focus on WHY, not WHAT>
```

Example:

```
fix: disable event sign-up after capacity is reached

Registrations were being accepted past the event capacity because the
check was happening in the controller after validation, before hitting
the service. Moving the check into EventService.register() ensures any
caller (API, console, future mobile) gets the same behavior.
```

Rules for the body:

- Leave one blank line between subject and body.
- Wrap lines at ~72 characters.
- Explain **why** the change was needed, not **what** lines changed (the diff already shows that).

---

## 7. Committing Safely

Before every commit, run:

```bash
git status           # what am I about to commit?
git diff --staged    # what exactly will be committed?
```

**Stop and review** the diff. Look for:

- Accidental `dd()`, `console.log`, `var_dump`, debug code.
- Hardcoded credentials, API keys, tokens, passwords.
- Files that shouldn't be in the repo (`.env`, local config, IDE files).
- Commented-out code (delete it instead of committing it).

If you see any of the above — **don't commit**. Fix it first.

---

## 8. Fixing Mistakes

### "I typed the wrong commit message"

If you haven't pushed yet:

```bash
git commit --amend -m "feat: correct event registration message"
```

If you already pushed — **leave it**, or ask for help. Don't force-push shared branches.

### "I forgot to add a file to my last commit"

If you haven't pushed:

```bash
git add forgotten-file.php
git commit --amend --no-edit
```

### "I committed to the wrong branch"

Stop pushing. Move the commit to the right branch:

```bash
git log --oneline -1                   # note the commit hash
git reset --hard HEAD~1                # undo the commit on the current branch
git checkout feature/correct-branch
git cherry-pick <commit-hash>          # apply it here instead
```

If this sounds scary — it's okay to ask for help. Git is recoverable as long as you haven't force-pushed.

### "I want to see what I'm about to push"

```bash
git log origin/main..HEAD --oneline
```

This shows every commit on your branch that isn't on `main` yet.

---

## 9. What Never to Commit

- `.env` files — ever.
- Secrets, API keys, access tokens, passwords.
- Binary files that aren't assets (node_modules, vendor, build artifacts).
- Large files over a few MB unless absolutely necessary.
- IDE settings (`.idea/`, `.vscode/` — except shared project configs already tracked).
- Debug output, commented-out code, print/log statements added while debugging.

If you accidentally committed a secret:

1. **Don't just delete it in a new commit** — it's still in Git history.
2. Rotate the secret immediately (treat it as leaked).
3. Ask for help removing it from history (requires `git filter-repo` or BFG).

---

## 10. Quick Checklist Before You Commit

- [ ] Commit does **one logical thing**.
- [ ] Message starts with a valid type (`feat:`, `fix:`, `chore:`, `refactor:`, `test:`, `docs:`).
- [ ] Message is in the **imperative mood** ("add", not "added").
- [ ] Message is **lowercase** after the colon, no period at the end.
- [ ] Line is **under 72 characters**.
- [ ] `git diff --staged` shows only what you intended.
- [ ] No secrets, debug code, or unrelated changes.

---

## 11. Where to Learn More

- [Conventional Commits](https://www.conventionalcommits.org/) — the convention we loosely follow.
- [How to write a Git commit message (Chris Beams)](https://cbea.ms/git-commit/) — the classic reference.
- [`AGENTS.md`](../AGENTS.md) — current repository contribution and agent rules.
- Branch naming and management follow the current repository instructions and team-approved conventions; no separate branching guide is currently tracked.
