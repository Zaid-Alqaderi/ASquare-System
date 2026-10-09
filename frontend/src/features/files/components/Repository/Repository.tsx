"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { FiFolder, FiSearch, FiUpload } from "react-icons/fi";
import { api } from "@/shared/lib/api";
import type { RepositoryFile } from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canUseAdministrationOnlyChannel,
  canUseDepartmentChannel,
} from "@/shared/lib/authorization";
import { REPOSITORY_CONTENT } from "../../content";
import {
  FILE_MAX_PAGES,
  FILE_PAGE_SIZE,
  useRepositoryFiles,
} from "../../hooks/useRepositoryFiles";
import {
  buildFolders,
  filterByFolder,
  filterLinksByFolder,
  folderTrail,
  searchFiles,
  sortFiles,
  type FileSort,
  type FolderId,
} from "../../utils/repository-view.utils";
import { useRepositoryExternalLinks } from "../../hooks/useRepositoryExternalLinks";
import { ExternalLinksPanel } from "./ExternalLinksPanel";
import { FileDetailDrawer } from "./FileDetailDrawer";
import { FileGrid } from "./FileGrid";
import { FileList } from "./FileList";
import { FilesToolbar, type FileView } from "./FilesToolbar";
import { FolderSidebar } from "./FolderSidebar";
import { UploadFileDialog } from "./UploadFileDialog";
import { describeFileError, saveBlob } from "./files.utils";

const VIEW_STORAGE_KEY = "asquare.files.view";

type EmptyKey = keyof typeof REPOSITORY_CONTENT.empty;

function emptyKeyFor(folder: FolderId, searching: boolean): EmptyKey {
  if (searching) return "search";
  if (folder.startsWith("project:")) return "project";
  if (folder.startsWith("type:")) return "type";
  if (folder.startsWith("channel:")) return "channel";
  return folder as EmptyKey;
}

function StatTile({
  label,
  value,
  active,
  onClick,
}: {
  label: string;
  value: number | null;
  active: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-pressed={active}
      onClick={onClick}
      className={`cursor-pointer rounded-xl border px-4 py-3 text-left transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white ${
        active
          ? "border-white bg-white text-asquare-primary-700"
          : "border-white/25 bg-white/10 hover:bg-white/20"
      }`}
    >
      <span
        className={`block text-[11px] font-semibold uppercase tracking-wide ${active ? "text-asquare-primary-700/80" : "text-on-primary/80"}`}
      >
        {label}
      </span>
      <span className="mt-1 block text-2xl font-semibold tabular-nums">
        {value ?? "-"}
      </span>
    </button>
  );
}

export default function Repository() {
  const directory = useEmployeeDirectory();
  const permissions = useEffectivePermissions();
  const departmentChannels = useMemo(
    () =>
      SEEDED_DEPARTMENTS.filter((department) =>
        canUseDepartmentChannel(permissions, department.id),
      ),
    [permissions],
  );
  const canViewAdministrationOnly = canUseAdministrationOnlyChannel(permissions);
  const [folder, setFolder] = useState<FolderId>("all");
  const [archivedRequested, setArchivedRequested] = useState(false);
  const [search, setSearch] = useState("");
  const [sort, setSort] = useState<FileSort>("updated");
  const [view, setView] = useState<FileView>("list");
  const [selected, setSelected] = useState<RepositoryFile | null>(null);
  const [uploading, setUploading] = useState(false);
  const [downloading, setDownloading] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const repository = useRepositoryFiles({ wantArchived: archivedRequested });
  const { files, archivedFiles, projectNames, reload, patch } = repository;
  const me = directory.myEmployeeId;
  const externalLinks = useRepositoryExternalLinks();

  useEffect(() => {
    const stored = window.localStorage.getItem(VIEW_STORAGE_KEY);
    if (stored === "list" || stored === "grid") setView(stored);
  }, []);

  const changeView = (next: FileView) => {
    setView(next);
    window.localStorage.setItem(VIEW_STORAGE_KEY, next);
  };

  const selectFolder = useCallback((next: FolderId) => {
    setFolder(next);
    if (next === "archived") setArchivedRequested(true);
  }, []);

  const sections = useMemo(
    () =>
      buildFolders(
        files ?? [],
        {
          currentEmployeeId: me,
          projectNames,
          departmentChannels,
          canViewAdministrationOnly,
        },
        archivedFiles?.length ?? null,
      ),
    [files, archivedFiles, me, projectNames, departmentChannels, canViewAdministrationOnly],
  );

  const counts = useMemo(() => {
    const byId = new Map(
      sections.flatMap((section) =>
        section.folders.map((entry) => [entry.id, entry.count] as const),
      ),
    );
    return (id: FolderId) => byId.get(id) ?? null;
  }, [sections]);

  const source = folder === "archived" ? archivedFiles : files;
  const visible = useMemo(
    () =>
      source
        ? sortFiles(searchFiles(filterByFolder(source, folder, me), search), sort)
        : null,
    [source, folder, me, search, sort],
  );

  const loadingFolder =
    folder === "archived"
      ? archivedFiles === null && repository.archivedLoading
      : files === null && repository.loading;
  const refreshing = repository.loading || repository.archivedLoading;
  const hasPending = visible?.some(
    (file) => file.currentVersion.scanStatus === "Pending",
  );
  const searching = search.trim().length > 0;
  const emptyCopy = REPOSITORY_CONTENT.empty[emptyKeyFor(folder, searching)];

  const download = async (file: RepositoryFile) => {
    setDownloading(file.id);
    setActionError(null);
    try {
      const version = file.currentVersion;
      const downloaded = await api.files.download(file.id, version.id);
      saveBlob(downloaded.blob, downloaded.fileName ?? version.originalFileName);
    } catch (caught) {
      setActionError(describeFileError(caught, "download"));
      reload(); // the scan status may have changed since this row was loaded
    } finally {
      setDownloading(null);
    }
  };

  const collectionProps = {
    files: visible ?? [],
    nameOf: directory.nameOf,
    projectNames,
    downloadingId: downloading,
    onOpen: setSelected,
    onDownload: download,
  };

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-2xl border border-asquare-border bg-gradient-to-br from-asquare-primary-700 via-asquare-primary-600 to-asquare-primary-500 p-6 text-on-primary shadow-lg md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <div className="mb-3 flex items-center gap-2 text-sm font-medium text-on-primary/85">
              <FiFolder aria-hidden /> {REPOSITORY_CONTENT.eyebrow}
            </div>
            <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
              {REPOSITORY_CONTENT.title}
            </h1>
            <p className="mt-2 max-w-xl text-sm leading-6 text-on-primary/85">
              {REPOSITORY_CONTENT.sub}
            </p>
          </div>
          <button
            type="button"
            onClick={() => setUploading(true)}
            className="inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-xl bg-white px-4 text-sm font-semibold text-asquare-primary-700 shadow-sm transition-colors duration-200 hover:bg-white/90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white"
          >
            <FiUpload aria-hidden /> {REPOSITORY_CONTENT.upload}
          </button>
        </div>

        <div
          role="group"
          aria-label="Quick folders"
          className="mt-7 grid grid-cols-2 gap-3 lg:grid-cols-4"
        >
          {(["all", "mine", "attention", "archived"] as const).map((id) => (
            <StatTile
              key={id}
              label={
                REPOSITORY_CONTENT.stats[id === "all" ? "total" : id]
              }
              value={files === null ? null : counts(id)}
              active={folder === id}
              onClick={() => selectFolder(id)}
            />
          ))}
        </div>
      </section>

      <ExternalLinksPanel
        links={
          externalLinks.links
            ? filterLinksByFolder(externalLinks.links, folder)
            : null
        }
        loading={externalLinks.loading}
        error={externalLinks.error}
        nameOf={directory.nameOf}
        onReload={externalLinks.reload}
        onChanged={externalLinks.patch}
      />

      <div className="grid gap-6 lg:grid-cols-[15rem_minmax(0,1fr)]">
        <aside className="lg:sticky lg:top-6 lg:self-start">
          <FolderSidebar
            sections={sections}
            selected={folder}
            onSelect={selectFolder}
          />
        </aside>

        <div className="min-w-0 space-y-4">
          <FilesToolbar
            trail={folderTrail(folder, projectNames, departmentChannels)}
            shown={visible ? visible.length : null}
            search={search}
            onSearch={setSearch}
            sort={sort}
            onSort={setSort}
            view={view}
            onView={changeView}
            onRefresh={reload}
            refreshing={refreshing}
          />

          {directory.failed && (
            <Notice tone="warning">
              The employee directory could not be loaded, so owner names may be
              missing.
            </Notice>
          )}
          {notice && (
            <Notice
              tone="info"
              action={
                <button
                  type="button"
                  onClick={() => setNotice(null)}
                  className="cursor-pointer font-semibold underline"
                >
                  Dismiss
                </button>
              }
            >
              {notice}
            </Notice>
          )}
          {(repository.error || actionError) && (
            <Notice
              tone="error"
              action={
                <button
                  type="button"
                  onClick={() => {
                    setActionError(null);
                    reload();
                  }}
                  className="cursor-pointer font-semibold underline"
                >
                  Retry
                </button>
              }
            >
              {actionError ?? repository.error}
            </Notice>
          )}
          {repository.truncated && (
            <Notice tone="warning">
              There are more than {FILE_PAGE_SIZE * FILE_MAX_PAGES} files, so
              only the first {FILE_PAGE_SIZE * FILE_MAX_PAGES} are shown here.
            </Notice>
          )}
          {hasPending && (
            <Notice tone="warning">
              Some files are still being scanned. Refresh to see their result.
            </Notice>
          )}

          {loadingFolder && (
            <div className="space-y-2" aria-busy="true" aria-label="Loading files">
              {Array.from({ length: 6 }, (_, index) => (
                <div
                  key={index}
                  className="h-16 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
                />
              ))}
            </div>
          )}

          {visible && visible.length === 0 && !loadingFolder && (
            <div className="rounded-2xl border border-dashed border-asquare-border px-6 py-16 text-center">
              <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-asquare-muted text-xl text-asquare-primary">
                {searching ? <FiSearch aria-hidden /> : <FiFolder aria-hidden />}
              </span>
              <p className="mt-4 font-semibold text-primary">{emptyCopy.title}</p>
              <p className="mt-1 text-xs text-muted">{emptyCopy.body}</p>
              <div className="mt-5 flex justify-center gap-2">
                {searching ? (
                  <button
                    type="button"
                    onClick={() => setSearch("")}
                    className="min-h-10 cursor-pointer rounded-lg border border-asquare-input px-4 text-xs font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10"
                  >
                    Clear search
                  </button>
                ) : (
                  folder !== "archived" &&
                  folder !== "attention" && (
                    <button
                      type="button"
                      onClick={() => setUploading(true)}
                      className="inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-lg bg-asquare-primary px-4 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600"
                    >
                      <FiUpload aria-hidden /> {REPOSITORY_CONTENT.upload}
                    </button>
                  )
                )}
              </div>
            </div>
          )}

          {visible && visible.length > 0 && (
            <div
              className={`transition-opacity duration-200 ${refreshing ? "opacity-60" : ""}`}
            >
              {view === "grid" ? (
                <FileGrid {...collectionProps} />
              ) : (
                <FileList {...collectionProps} />
              )}
            </div>
          )}
        </div>
      </div>

      {selected && (
        <FileDetailDrawer
          key={selected.id}
          initial={selected}
          nameOf={directory.nameOf}
          projectName={
            selected.projectId ? (projectNames[selected.projectId] ?? null) : null
          }
          onClose={() => {
            setSelected(null);
            reload();
          }}
          onChanged={patch}
        />
      )}

      {uploading && (
        <UploadFileDialog
          defaultVisibilityChannel={
            folder === "channel:AdministrationOnly"
              ? "AdministrationOnly"
              : folder.startsWith("channel:Department:")
                ? "Department"
                : "General"
          }
          defaultVisibilityDepartmentId={
            folder.startsWith("channel:Department:")
              ? folder.slice("channel:Department:".length)
              : null
          }
          onClose={() => setUploading(false)}
          onUploaded={(created, message) => {
            setUploading(false);
            setNotice(message);
            patch(created);
            if (folder === "archived") selectFolder("all");
            reload();
          }}
        />
      )}
    </div>
  );
}
