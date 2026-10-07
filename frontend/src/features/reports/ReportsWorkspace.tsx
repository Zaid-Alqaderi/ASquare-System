"use client";

import { useCallback, useEffect, useState } from "react";
import { MdAttachFile, MdDownload, MdSend } from "react-icons/md";
import { Notice } from "@/shared/components/data-panels/Notice";
import { Badge, Panel, UserAvatar } from "@/shared/components/ui";
import { useEmployeeAvatar } from "@/shared/hooks/useEmployeeAvatar";
import {
  api,
  describeApiError,
  type ReportCapabilities,
  type ReportDetail,
  type ReportRecipient,
  type ReportSummary,
  type ReportView,
} from "@/shared/lib/api";
import {
  REPORT_FILE_ACCEPT,
  validateReportFile,
} from "@/shared/lib/api/clients/reports.client";

const field =
  "w-full rounded-lg border border-asquare-border bg-asquare-panel px-3 py-2 text-sm text-primary outline-none focus:border-asquare-primary";
const primary =
  "rounded-lg bg-asquare-primary px-4 py-2 text-sm font-semibold text-white disabled:opacity-50";
const secondary =
  "rounded-lg border border-asquare-border px-4 py-2 text-sm font-semibold text-primary disabled:opacity-50";
const tone = (status: string) =>
  status === "Approved"
    ? "green"
    : status === "Returned"
      ? "red"
      : status === "Submitted"
        ? "amber"
        : "slate";

function RecipientRow({ recipient }: { recipient: ReportRecipient }) {
  const avatar = useEmployeeAvatar(recipient.reviewerEmployeeId);
  return (
    <div className="rounded-lg bg-asquare-muted px-3 py-2 text-sm">
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 items-center gap-3">
          <UserAvatar
            name={recipient.reviewerDisplayName}
            image={avatar}
            employeeId={recipient.reviewerEmployeeId}
            size="sm"
            showStatus={false}
          />
          <div className="min-w-0">
            <p className="truncate font-medium text-primary">
              {recipient.reviewerDisplayName}
            </p>
            <p className="text-xs text-muted">
              Submission {recipient.submissionNumber} ·{" "}
              {recipient.recipientKind}
            </p>
          </div>
        </div>
        <Badge tone={tone(recipient.decision)}>{recipient.decision}</Badge>
      </div>
      {recipient.comment && (
        <p className="mt-2 text-muted">{recipient.comment}</p>
      )}
    </div>
  );
}

export function ReportsWorkspace() {
  const [capabilities, setCapabilities] = useState<ReportCapabilities | null>(
    null,
  );
  const [view, setView] = useState<ReportView>("mine");
  const [items, setItems] = useState<ReportSummary[]>([]);
  const [selected, setSelected] = useState<ReportDetail | null>(null);
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [reviewComment, setReviewComment] = useState("");
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [message, setMessage] = useState<{
    tone: "error" | "info";
    text: string;
  } | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [caps, list] = await Promise.all([
        api.reports.capabilities(),
        api.reports.list({ view, pageSize: 100 }),
      ]);
      setCapabilities(caps);
      setItems(list.items);
      if (!caps.canReview && view === "inbox") setView("mine");
    } catch (e) {
      setMessage({ tone: "error", text: describeApiError(e) });
    } finally {
      setLoading(false);
    }
  }, [view]);
  useEffect(() => {
    void load();
  }, [load]);
  const open = async (id: string) => {
    setBusy(true);
    try {
      const report = await api.reports.byId(id);
      setSelected(report);
      setTitle(report?.title ?? "");
      setBody(report?.body ?? "");
      setReviewComment("");
    } catch (e) {
      setMessage({ tone: "error", text: describeApiError(e) });
    } finally {
      setBusy(false);
    }
  };
  const mutate = async (
    action: () => Promise<ReportDetail>,
    success: string,
  ) => {
    setBusy(true);
    setMessage(null);
    try {
      const report = await action();
      setSelected(report);
      setTitle(report.title);
      setBody(report.body);
      setMessage({ tone: "info", text: success });
      await load();
    } catch (e) {
      setMessage({ tone: "error", text: describeApiError(e) });
    } finally {
      setBusy(false);
    }
  };
  const create = () =>
    mutate(() => api.reports.create({ title, body }), "Draft created.");
  const save = () =>
    selected &&
    mutate(
      () =>
        api.reports.update(selected.id, {
          rowVersion: selected.rowVersion,
          title,
          body,
        }),
      "Draft saved.",
    );
  const submit = () =>
    selected &&
    mutate(
      () => api.reports.submit(selected.id, selected.rowVersion),
      "Report submitted to its reviewers.",
    );
  const review = (decision: "Approved" | "Returned") =>
    selected &&
    mutate(
      () =>
        api.reports.review(selected.id, {
          rowVersion: selected.rowVersion,
          decision,
          comment: reviewComment.trim() || null,
        }),
      decision === "Approved"
        ? "Review approved."
        : "Report returned to its author.",
    );
  const upload = async (file: File) => {
    if (!selected) return;
    const error = validateReportFile(file);
    if (error) {
      setMessage({ tone: "error", text: error });
      return;
    }
    await mutate(
      () => api.reports.upload(selected.id, selected.rowVersion, file),
      "Attachment uploaded and scanned.",
    );
  };
  const download = async (id: string, name: string) => {
    if (!selected) return;
    try {
      const result = await api.reports.download(selected.id, id);
      const url = URL.createObjectURL(result.blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = result.fileName ?? name;
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      setMessage({ tone: "error", text: describeApiError(e) });
    }
  };
  const editable =
    !selected || selected.status === "Draft" || selected.status === "Returned";

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <p className="text-xs font-semibold uppercase tracking-[.18em] text-asquare-primary">
            Work
          </p>
          <h1 className="text-2xl font-bold text-primary">Reports</h1>
          <p className="mt-1 text-sm text-muted">
            Draft, submit, review, and retain reports through the organization
            hierarchy.
          </p>
        </div>
        <button
          className={primary}
          onClick={() => {
            setSelected(null);
            setTitle("");
            setBody("");
            setView("mine");
          }}
        >
          New report
        </button>
      </div>
      {message && <Notice tone={message.tone}>{message.text}</Notice>}
      <div className="flex gap-2" role="tablist">
        <button
          className={view === "mine" ? primary : secondary}
          onClick={() => setView("mine")}
        >
          My reports
        </button>
        {capabilities?.canReview && (
          <button
            className={view === "inbox" ? primary : secondary}
            onClick={() => setView("inbox")}
          >
            Review inbox
          </button>
        )}
      </div>
      <div className="grid gap-6 xl:grid-cols-[.85fr_1.45fr]">
        <Panel
          title={view === "mine" ? "My reports" : "Assigned to me"}
          sub={loading ? "Loading…" : `${items.length} shown`}
        >
          <div className="divide-y divide-asquare-border">
            {!loading && items.length === 0 && (
              <p className="px-5 py-10 text-center text-sm text-muted">
                No reports here yet.
              </p>
            )}
            {items.map((item) => (
              <button
                key={item.id}
                onClick={() => void open(item.id)}
                className="flex w-full items-start justify-between gap-4 px-5 py-4 text-left hover:bg-asquare-muted"
              >
                <span className="min-w-0">
                  <span className="block truncate text-sm font-semibold text-primary">
                    {item.title}
                  </span>
                  <span className="mt-1 block text-xs text-muted">
                    Updated {new Date(item.updatedAt).toLocaleString()} ·{" "}
                    {item.attachmentCount} files
                  </span>
                  {item.status === "Returned" && item.latestReturnComment ? (
                    <span className="mt-2 block line-clamp-2 text-xs text-asquare-destructive">
                      Returned: {item.latestReturnComment}
                    </span>
                  ) : null}
                </span>
                <Badge tone={tone(item.status)} dot>
                  {item.status}
                </Badge>
              </button>
            ))}
          </div>
        </Panel>
        <Panel
          title={selected ? selected.title : "Compose a report"}
          sub={
            selected
              ? `Submission ${selected.submissionNumber}`
              : "Saved privately until submitted"
          }
        >
          <div className="space-y-4 border-t border-asquare-border p-5">
            <label className="block text-sm font-medium text-primary">
              Title
              <input
                className={`${field} mt-1`}
                value={title}
                maxLength={255}
                disabled={!editable || busy}
                onChange={(e) => setTitle(e.target.value)}
              />
            </label>
            <label className="block text-sm font-medium text-primary">
              Report
              <textarea
                className={`${field} mt-1 min-h-52 resize-y`}
                value={body}
                maxLength={20000}
                disabled={!editable || busy}
                onChange={(e) => setBody(e.target.value)}
              />
            </label>
            <div className="flex flex-wrap gap-2">
              {!selected && (
                <button
                  className={primary}
                  disabled={busy || !title.trim() || !body.trim()}
                  onClick={() => void create()}
                >
                  Create draft
                </button>
              )}
              {selected && editable && (
                <>
                  <button
                    className={secondary}
                    disabled={busy}
                    onClick={() => void save()}
                  >
                    Save
                  </button>
                  <button
                    className={primary}
                    disabled={busy}
                    onClick={() => void submit()}
                  >
                    <MdSend className="mr-1 inline" />
                    Submit
                  </button>
                  <label className={`${secondary} cursor-pointer`}>
                    <MdAttachFile className="mr-1 inline" />
                    Attach file
                    <input
                      className="sr-only"
                      type="file"
                      accept={REPORT_FILE_ACCEPT}
                      disabled={busy}
                      onChange={(e) => {
                        const f = e.target.files?.[0];
                        if (f) void upload(f);
                        e.target.value = "";
                      }}
                    />
                  </label>
                </>
              )}
              {selected && (
                <Badge tone={tone(selected.status)} dot>
                  {selected.status}
                </Badge>
              )}
            </div>
            {selected && selected.attachments.length > 0 && (
              <div>
                <h3 className="mb-2 text-sm font-semibold text-primary">
                  Attachments
                </h3>
                <div className="space-y-2">
                  {selected.attachments.map((a) => (
                    <button
                      className="flex w-full items-center justify-between rounded-lg border border-asquare-border px-3 py-2 text-left text-sm hover:bg-asquare-muted"
                      key={a.id}
                      onClick={() => void download(a.id, a.originalFileName)}
                    >
                      <span className="truncate">
                        {a.originalFileName} · {(a.sizeBytes / 1024).toFixed(1)}{" "}
                        KB
                      </span>
                      <MdDownload />
                    </button>
                  ))}
                </div>
              </div>
            )}
            {selected && selected.recipients.length > 0 && (
              <div>
                <h3 className="mb-2 text-sm font-semibold text-primary">
                  Review history
                </h3>
                <div className="space-y-2">
                  {selected.recipients.map((r) => (
                    <RecipientRow key={r.id} recipient={r} />
                  ))}
                </div>
              </div>
            )}
            {view === "inbox" && selected?.status === "Submitted" && (
              <div className="space-y-3 rounded-xl border border-asquare-border p-4">
                <label className="block text-sm font-medium text-primary">
                  Review comment
                  <textarea
                    className={`${field} mt-1 min-h-24`}
                    value={reviewComment}
                    maxLength={4000}
                    onChange={(e) => setReviewComment(e.target.value)}
                  />
                </label>
                <div className="flex gap-2">
                  <button
                    className={primary}
                    disabled={busy}
                    onClick={() => void review("Approved")}
                  >
                    Approve
                  </button>
                  <button
                    className="rounded-lg bg-asquare-destructive px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
                    disabled={busy || !reviewComment.trim()}
                    onClick={() => void review("Returned")}
                  >
                    Return with comment
                  </button>
                </div>
              </div>
            )}
          </div>
        </Panel>
      </div>
    </div>
  );
}
