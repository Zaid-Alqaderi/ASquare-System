## Branching & Git
- Never create new branches or worktrees unless explicitly asked. Stay on the current branch (usually integration/internal-system) and confirm with `git branch --show-current` before committing.
- Do not commit or push unless the task says to. When cleaning up branches or worktrees, run each removal as a separate command, not a `&&` chain, then show `git branch -a` and `git worktree list` as proof.

## Exports & Reports
- When asked to export or dump results, write the existing findings as-is to a single markdown file (e.g. blockN.md or the named file) right away. Do not generate elaborate audit packages, scripts or extra tooling.
- Keep chat replies short. Put detailed reports in the file, and reply with only the path and a 3-5 line summary.

## Environment (macOS / zsh)
- Shell is zsh on macOS. Use `sed -i ''` or prefer the Edit tool over sed. There is no `timeout` command. Quote globs and variables to avoid zsh word-splitting and glob errors.
- .NET: `dotnet test` at the solution level can report 0 tests. Run the test projects directly (e.g. `dotnet test tests/<Project>`). For `dotnet ef`, always pass `--project` and `--startup-project`, and make sure a connection string is available.
- Make sure Docker is running (`docker info`) before running PostgreSQL/ClamAV integration tests.

## Scope & Execution
- When a task says fix or implement, make the code changes. Don't stop at investigation. Report investigation-only results only when explicitly asked for an audit.
- When removing a component or file, grep the whole repo (both root src/ and frontend/) for all copies and usages before declaring it done.
- After auth or cookie changes, verify behavior over live HTTP (logout cookie deletion, Secure flag outside Development), not only with in-process tests.
- Always add required `using` directives when introducing new extension methods, and build before running tests.

## Definition of Done for Auth/Middleware/Cookie Changes
Any change touching auth, middleware, cookies or routing is not done until you have:
1. Started the backend (and Worker, if relevant) locally.
2. Run curl-based checks over the real request chain: login, refresh, logout.
3. Confirmed cookies are cleared on logout and the Secure flag is enforced outside Development.
4. Printed the raw Set-Cookie headers as evidence.
Do not report a task in this category as done without this step.

## Stale local backend (recurring failure mode)
`dotnet run` rebuilds automatically, but two things in this workflow bypass that: (a) falling back to running the raw
prebuilt DLL (`dotnet src/A.Square.InternalSystem.Host/bin/.../A.Square.InternalSystem.Host.dll`) to dodge a transient
build error, which never rebuilds; (b) editing backend code without restarting an already-running `dotnet run`
process, since it only builds once at startup. Both make a working fix look like it "isn't working" when it is
actually being tested against old code. Before spending time debugging a "still broken" report against a local API
that has been running for more than a few minutes, run `scripts/check-fresh-backend.sh [port]` — it warns when the
built DLL is newer than the running process's start time, or newer than any `.cs` file was rebuilt from.