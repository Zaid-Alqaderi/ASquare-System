#!/usr/bin/env python3
"""Inventory src/Modules for overlaps and unused shells. Writes NDJSON debug logs."""
from __future__ import annotations

import json
import re
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MODULES = ROOT / "src" / "Modules"
SLNX = ROOT / "A.Square.InternalSystem.slnx"
HOST_CS = ROOT / "src" / "A.Square.InternalSystem.Host" / "Program.cs"
HOST_EXT = (
    ROOT
    / "src"
    / "A.Square.InternalSystem.Host"
    / "Configuration"
    / "HostWebServiceCollectionExtensions.cs"
)
HOST_CSPROJ = ROOT / "src" / "A.Square.InternalSystem.Host" / "A.Square.InternalSystem.Host.csproj"
LOG = ROOT / "debug-6f4d12.log"
SESSION = "6f4d12"
RUN_ID = "module-inventory-1"


def log(hypothesis_id: str, location: str, message: str, data: dict) -> None:
    entry = {
        "sessionId": SESSION,
        "runId": RUN_ID,
        "hypothesisId": hypothesis_id,
        "location": location,
        "message": message,
        "data": data,
        "timestamp": int(time.time() * 1000),
    }
    with LOG.open("a", encoding="utf-8") as f:
        f.write(json.dumps(entry, ensure_ascii=False) + "\n")


def project_paths_in_slnx() -> set[str]:
    text = SLNX.read_text(encoding="utf-8")
    return set(re.findall(r'Project Path="([^"]+\.csproj)"', text))


def host_project_refs() -> set[str]:
    text = HOST_CSPROJ.read_text(encoding="utf-8")
    return set(re.findall(r'Include="([^"]+\.csproj)"', text))


def collect_module_roots() -> list[str]:
    roots: list[str] = []
    for child in sorted(MODULES.iterdir()):
        if not child.is_dir() or child.name.startswith("."):
            continue
        if child.name == "Website":
            for sub in sorted(child.iterdir()):
                if sub.is_dir():
                    roots.append(f"Website/{sub.name}")
        else:
            roots.append(child.name)
    return roots


def files_under(rel: str) -> list[Path]:
    base = MODULES / rel.replace("/", "\\")
    if not base.exists():
        return []
    out: list[Path] = []
    for p in base.rglob("*"):
        if not p.is_file():
            continue
        s = str(p)
        if "\\bin\\" in s or "\\obj\\" in s:
            continue
        out.append(p)
    return out


def csprojs_under(rel: str) -> list[str]:
    return [
        str(p.relative_to(ROOT)).replace("\\", "/")
        for p in files_under(rel)
        if p.suffix == ".csproj"
    ]


def main() -> None:
    if LOG.exists():
        LOG.unlink()

    slnx = project_paths_in_slnx()
    host_refs = host_project_refs()
    host_text = HOST_CS.read_text(encoding="utf-8") + "\n" + HOST_EXT.read_text(encoding="utf-8")
    roots = collect_module_roots()

    inventory = []
    for root in roots:
        csprojs = csprojs_under(root)
        files = files_under(root)
        byte_sizes = [p.stat().st_size for p in files]
        zero_byte = [str(p.relative_to(ROOT)).replace("\\", "/") for p in files if p.stat().st_size == 0]
        in_slnx = [c for c in csprojs if c in slnx or c.replace("/", "\\") in slnx]
        # slnx uses forward slashes
        in_slnx = [c for c in csprojs if any(c.replace("\\", "/") == s.replace("\\", "/") for s in slnx)]
        host_hit = any(root.replace("/", "\\") in r.replace("/", "\\") or root in r for r in host_refs)
        di_hit = any(
            token in host_text
            for token in (
                root.split("/")[-1],
                root.replace("/", "."),
                f"Add{root.split('/')[-1]}",
            )
        )
        inventory.append(
            {
                "root": root,
                "csprojCount": len(csprojs),
                "csprojs": csprojs,
                "fileCount": len(files),
                "totalBytes": sum(byte_sizes),
                "zeroByteFiles": zero_byte,
                "inSolution": len(in_slnx) > 0,
                "solutionCsprojs": in_slnx,
                "referencedByHostCsproj": host_hit,
            }
        )

    log(
        "H5",
        "debug-module-inventory.py:inventory",
        "Full module root inventory",
        {"roots": inventory, "solutionModuleProjectCount": sum(1 for s in slnx if "Modules/" in s.replace("\\", "/"))},
    )

    # H1: Submissions overlap
    top = next((i for i in inventory if i["root"] == "Submissions"), None)
    web = next((i for i in inventory if i["root"] == "Website/Submissions"), None)
    log(
        "H1",
        "debug-module-inventory.py:submissions",
        "Top-level Submissions vs Website/Submissions",
        {
            "topLevel": top,
            "website": web,
            "canonicalPerD027": "Website.Submissions",
            "topLevelUnused": bool(top and top["csprojCount"] == 0 and not top["inSolution"]),
            "overlapName": True,
        },
    )

    # H2: Departments leftover
    dept = next((i for i in inventory if i["root"] == "Departments"), None)
    org = next((i for i in inventory if i["root"] == "Organization"), None)
    services = next((i for i in inventory if i["root"] == "Services"), None)
    log(
        "H2",
        "debug-module-inventory.py:departments",
        "Departments folder vs Organization/Services",
        {
            "departments": dept,
            "organization": org,
            "services": services,
            "departmentsHasServiceController": any(
                p.name == "ServicesController.cs" for p in files_under("Departments")
            ),
            "departmentsUnusedShell": bool(dept and dept["csprojCount"] == 0 and not dept["inSolution"]),
        },
    )

    # H3: ContentGovernance Api/Application leftover
    cg_files = files_under("ContentGovernance")
    cg_api_app = [
        str(p.relative_to(ROOT)).replace("\\", "/")
        for p in cg_files
        if "ContentGovernance.Api" in str(p) or "ContentGovernance.Application" in str(p)
    ]
    cg_domain_pers = [
        str(p.relative_to(ROOT)).replace("\\", "/")
        for p in cg_files
        if p.suffix == ".csproj"
    ]
    log(
        "H3",
        "debug-module-inventory.py:content-governance",
        "ContentGovernance live Domain/Persistence vs leftover Api/Application",
        {
            "csprojs": cg_domain_pers,
            "apiApplicationFiles": cg_api_app,
            "apiApplicationInSolution": any("ContentGovernance.Api" in s or "ContentGovernance.Application" in s for s in slnx),
            "domainPersistenceInSolution": any("ContentGovernance.Domain" in s or "ContentGovernance.Persistence" in s for s in slnx),
            "deferredOwnerPerDocs": "entra_role_assignment_audit_events only",
        },
    )

    # H4: CMS vs Content
    cms = next((i for i in inventory if i["root"] == "Website/CMS"), None)
    content = next((i for i in inventory if i["root"] == "Website/Content"), None)
    cms_controllers = [p.name for p in files_under("Website/CMS") if "Controller" in p.name]
    content_controllers = [p.name for p in files_under("Website/Content") if "Controller" in p.name]
    cms_domain_entities = [
        p.name
        for p in files_under("Website/CMS/A.Square.InternalSystem.Website.Cms.Domain")
        if p.suffix == ".cs" and "AssemblyInfo" not in p.name and "GlobalUsings" not in p.name and ".NETCore" not in p.name
    ]
    log(
        "H4",
        "debug-module-inventory.py:cms-vs-content",
        "Website.CMS vs Website.Content packaging",
        {
            "cms": cms,
            "content": content,
            "bothInSolution": bool(cms and content and cms["inSolution"] and content["inSolution"]),
            "bothRegisteredInHost": "AddWebsiteCmsInfrastructure" in host_text
            and "AddWebsiteContentInfrastructure" in host_text,
            "cmsControllers": cms_controllers,
            "contentControllers": content_controllers,
            "cmsDomainHasTableEntities": len(cms_domain_entities) > 3,
            "cmsDomainFiles": cms_domain_entities,
            "ownershipDocOwner": "Website.Content owns CMS tables; Website.CMS is management API layer",
        },
    )

    unused = [
        i
        for i in inventory
        if i["csprojCount"] == 0 or (not i["inSolution"] and i["root"] not in ("Website/CMS",))
    ]
    # refine: unused = no csproj OR csproj none in solution
    unused_roots = [
        i["root"]
        for i in inventory
        if i["csprojCount"] == 0 or not i["inSolution"]
    ]
    log(
        "H5",
        "debug-module-inventory.py:unused-summary",
        "Unused or non-solution module roots",
        {"unusedOrNonSolutionRoots": unused_roots, "inventoryCount": len(inventory)},
    )

    print(f"Wrote {LOG} with module inventory for {len(inventory)} roots.")
    print("Unused/non-solution:", ", ".join(unused_roots) or "(none)")


if __name__ == "__main__":
    main()
