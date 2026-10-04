# Chat Phase 4 — Identity integration & configuration

## 4.1 Identity

### Finding: production boundary does not yet exist — seam documented, no code change

The plan requires replacing `TemporaryHumanJwtExternalRequestIdentityAccessor` only if the final
production boundary exists. It does not.

### Identity seam

| Layer | Interface | Implementation | Location |
|---|---|---|---|
| External identity read | `IExternalRequestIdentityAccessor` | `TemporaryHumanJwtExternalRequestIdentityAccessor` (placeholder) | `src/A.Square.InternalSystem.Host/` |
| Employee context resolution | `ICurrentEmployeeContextResolver` | `DatabaseCurrentEmployeeContextResolver` (**production**) | `src/Infrastructure/A.Square.InternalSystem.Persistence/` |
| Chat actor resolution | `IChatActorResolver` | `ChatActorResolver` | `src/A.Square.InternalSystem.Host/` |

Registration point: `Program.cs:23`
```csharp
builder.Services.AddSingleton<IExternalRequestIdentityAccessor, TemporaryHumanJwtExternalRequestIdentityAccessor>();
```

### What the temporary accessor does

Reads the Identity-issued Human JWT from (in precedence order):

1. SignalR hub access token — `ChatHubAccessToken.TryGet(context)` for `/hubs/chat` connections
2. HTTP cookie `identity_access` (`HumanAccess.AccessCookieName`)
3. HTTP `Authorization: Bearer` header

Validates the token with `IHumanAccessTokenValidator`. Returns `ExternalRequestIdentity` with
`Provider = HumanAccess.TemporaryProvider` ("identity") and `SubjectId = employeeId`.

### HTTP and SignalR share the same accessor ✓

Both paths flow through `TemporaryHumanJwtExternalRequestIdentityAccessor`. SignalR is not a
special case — the accessor inspects `IHttpContextAccessor.HttpContext`, which is set for hub
connections. The `ChatHubAccessToken.TryGet` branch handles the SignalR token-in-querystring
pattern before falling back to cookie and header. No second identity system exists.

### Chain downstream from the seam (already production-ready)

```
IExternalRequestIdentityAccessor.ReadAsync()
    → ExternalRequestIdentity { Provider, SubjectId=employeeId }
    → ICurrentEmployeeContextResolver.ResolveAsync()   [DatabaseCurrentEmployeeContextResolver]
        ─ queries EmployeeIdentityLinks (provider + subjectId match)
        ─ verifies Employee.EmploymentStatus == Active
        ─ loads roles, groups
        → CurrentEmployeeAuthorizationContext { EmployeeId, ... }
    → IChatActorResolver.ResolveAsync()   [ChatActorResolver]
        ─ queries Employees for DisplayName
        → ChatActor { EmployeeId, DisplayName }
```

`ICurrentEmployeeContextResolver` and `IChatActorResolver` are already wired to production
implementations. Only the top of the chain is temporary.

### What a production accessor must implement

A future Cloudflare Access accessor must:
- Implement `IExternalRequestIdentityAccessor`
- Read the Cloudflare Access JWT assertion header from `IHttpContextAccessor.HttpContext`
- For SignalR hub connections, extract the same identity from the hub context headers
- Return `ExternalRequestIdentity` with the correct `Provider`, `TenantId`, and `SubjectId`
  matching the `EmployeeIdentityLinks` table entries for the Cloudflare provider

No other changes are required when the production accessor is registered — the downstream chain
is already authoritative.

---

## 4.2 Configuration

### Audit result

| Config key | Location | Status |
|---|---|---|
| `Chat:Persistence:Enabled` | `appsettings.Example.json` | `false` — Chat disabled by default ✓ |
| `FileStorage:RootPath` | `appsettings.Example.json` | `"../../storage"` (dev-relative; resolved to absolute at startup) ✓ |
| `Chat:Attachments:MaxBytes` | `appsettings.Example.json` | `26214400` (25 MB) ✓ |
| `Chat:Attachments:Staged/Reconciliation/*` | `appsettings.Example.json` | All present ✓ |
| Scanner config | n/a | No runtime config key; presence of `IChatAttachmentScanner` in DI is the gate |

### Fail-fast coverage

| Scenario | Guard | Behaviour |
|---|---|---|
| `FileStorage:RootPath` empty or missing | `FileStorageServiceCollectionExtensions.ValidateOnStart()` + `LocalFileStorage` singleton ctor | Startup exception with clear message ✓ |
| Chat enabled + attachments usable + no `IChatAttachmentScanner` + not Development | `AddInternalChatInfrastructure` (`ChatInfrastructureServiceCollectionExtensions.cs:51-54`) | `InvalidOperationException` at startup ✓ |
| Chat disabled | Unavailable stub implementations registered | No partial behavior ✓ |

### Hard-coded environment paths

None found in source code. `FileStorage:RootPath: "../../storage"` in `appsettings.Example.json`
is an illustrative relative path; `PostConfigure` in `FileStorageServiceCollectionExtensions`
resolves it to an absolute path via `ContentRootPath` before use. Production must supply an
absolute durable path through environment variables or secrets.

### No changes required

All four conditions from the plan are satisfied:
1. Fail-fast on missing storage root ✓
2. Fail-fast on missing scanner when Chat enabled ✓
3. No hard-coded environment-specific paths in source ✓
4. Chat disabled by default ✓

### Open question

D3 in `decisions.md` (scanner) remains `NOT IMPLEMENTED` / `BLOCKED` for infra. Outside
Development, no `IChatAttachmentScanner` is registered, so enabling Chat attachments in
production will fail at startup today. This is intentional: the guard is correct and
fail-fast. A ClamAV adapter or equivalent must be added before Chat attachments can run
outside Development.
