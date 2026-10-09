import assert from "node:assert/strict";
import { test } from "node:test";
import type { RepositoryFile } from "@/shared/lib/api";
import {
  buildFolders,
  fileCategory,
  filterByFolder,
  folderTrail,
  searchFiles,
  sortFiles,
} from "./repository-view.utils";

const ME = "emp-me";
const OTHER = "emp-other";

function makeFile(
  id: string,
  overrides: Partial<RepositoryFile> = {},
  version: Partial<RepositoryFile["currentVersion"]> = {},
): RepositoryFile {
  return {
    id,
    displayName: `File ${id}`,
    description: null,
    ownerEmployeeId: ME,
    currentVersionId: `${id}-v1`,
    createdAt: "2026-09-01T00:00:00Z",
    updatedAt: "2026-09-01T00:00:00Z",
    archivedAt: null,
    archivedByEmployeeId: null,
    isArchived: false,
    rowVersion: "rv",
    projectId: null,
    visibilityChannel: "General",
    visibilityDepartmentId: null,
    ...overrides,
    currentVersion: {
      id: `${id}-v1`,
      versionNumber: 1,
      originalFileName: `${id}.pdf`,
      uploadedAt: "2026-09-01T00:00:00Z",
      uploadedByEmployeeId: ME,
      contentType: "application/pdf",
      sizeBytes: 100,
      scanStatus: "Clean",
      ...version,
    },
  };
}

const files = [
  makeFile("a", { displayName: "Budget", projectId: "p1" }, { originalFileName: "budget.xlsx", sizeBytes: 500 }),
  makeFile("b", { displayName: "alpha brief", ownerEmployeeId: OTHER, updatedAt: "2026-09-05T00:00:00Z" }),
  makeFile("c", { displayName: "Logo", projectId: "p2" }, { originalFileName: "logo.PNG", contentType: "image/png", scanStatus: "Pending" }),
  makeFile("d", { displayName: "Deck", ownerEmployeeId: OTHER, description: "Quarterly review" }, { originalFileName: "deck.pptx", sizeBytes: 900 }),
];

const context = {
  currentEmployeeId: ME,
  projectNames: { p1: "Website", p2: "Branding" },
  departmentChannels: [],
  canViewAdministrationOnly: false,
};

test("categories come from the extension, case-insensitively", () => {
  assert.deepEqual(files.map(fileCategory), ["spreadsheet", "document", "image", "presentation"]);
  assert.equal(
    fileCategory(makeFile("x", {}, { originalFileName: "noext", contentType: "image/webp" })),
    "image",
  );
  assert.equal(
    fileCategory(makeFile("y", {}, { originalFileName: "noext", contentType: "application/zip" })),
    "other",
  );
});

test("folders count files per section and sort projects by name", () => {
  const sections = buildFolders(files, context, null);
  const library = sections.find((section) => section.key === "library")!;
  assert.deepEqual(
    library.folders.map((folder) => [folder.id, folder.count]),
    [["all", 4], ["mine", 2], ["general", 2]],
  );
  const projects = sections.find((section) => section.key === "projects")!;
  assert.deepEqual(
    projects.folders.map((folder) => [folder.label, folder.count]),
    [["Branding", 1], ["Website", 1]],
  );
  const status = sections.find((section) => section.key === "status")!;
  assert.deepEqual(
    status.folders.map((folder) => [folder.id, folder.count]),
    [["attention", 1], ["archived", null]],
  );
});

test("my uploads is unknown until the current employee is known", () => {
  const sections = buildFolders(files, { ...context, currentEmployeeId: null }, 3);
  assert.equal(sections[0].folders[1].count, null);
  assert.deepEqual(filterByFolder(files, "mine", null), []);
});

test("filters match each folder", () => {
  const ids = (list: RepositoryFile[]) => list.map((file) => file.id);
  assert.deepEqual(ids(filterByFolder(files, "all", ME)), ["a", "b", "c", "d"]);
  assert.deepEqual(ids(filterByFolder(files, "mine", ME)), ["a", "c"]);
  assert.deepEqual(ids(filterByFolder(files, "general", ME)), ["b", "d"]);
  assert.deepEqual(ids(filterByFolder(files, "project:p1", ME)), ["a"]);
  assert.deepEqual(ids(filterByFolder(files, "type:image", ME)), ["c"]);
  assert.deepEqual(ids(filterByFolder(files, "attention", ME)), ["c"]);
  const archived = [makeFile("z", { isArchived: true }), makeFile("q")];
  assert.deepEqual(ids(filterByFolder(archived, "archived", ME)), ["z"]);
});

test("breadcrumbs name nested folders", () => {
  assert.deepEqual(folderTrail("project:p2", context.projectNames), ["Projects", "Branding"]);
  assert.deepEqual(folderTrail("project:gone", context.projectNames), ["Projects", "Unnamed project"]);
  assert.deepEqual(folderTrail("type:spreadsheet", {}), ["By type", "Spreadsheets"]);
  assert.deepEqual(folderTrail("attention", {}), ["Needs attention"]);
});

test("search matches every term across title, file name and description", () => {
  const ids = (query: string) => searchFiles(files, query).map((file) => file.id);
  assert.deepEqual(ids(""), ["a", "b", "c", "d"]);
  assert.deepEqual(ids("BUDGET"), ["a"]);
  assert.deepEqual(ids("logo.png"), ["c"]);
  assert.deepEqual(ids("quarterly deck"), ["d"]);
  assert.deepEqual(ids("quarterly logo"), []);
});

test("sorts do not mutate the input", () => {
  const ids = (list: RepositoryFile[]) => list.map((file) => file.id);
  assert.deepEqual(ids(sortFiles(files, "updated")), ["b", "a", "d", "c"]);
  assert.deepEqual(ids(sortFiles(files, "name")), ["b", "a", "d", "c"]);
  assert.deepEqual(ids(sortFiles(files, "size")), ["d", "a", "b", "c"]);
  assert.deepEqual(ids(sortFiles(files, "type")), ["b", "c", "d", "a"]);
  assert.deepEqual(ids(files), ["a", "b", "c", "d"]);
});
