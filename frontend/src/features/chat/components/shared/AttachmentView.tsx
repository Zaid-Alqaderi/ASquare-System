"use client";

import { useEffect, useState } from "react";
import {
  FiArchive,
  FiDownload,
  FiFile,
  FiFileText,
  FiImage,
  FiShield,
} from "react-icons/fi";
import type { ChatAttachment } from "@/shared/lib/api";
import { formatBytes } from "@/shared/components/data-panels/format";
import { useChat } from "../../hooks/ChatProvider";
import { chatErrorMessage } from "../../lib/chat-errors";
import { displayFileName, fileKind, isImageType } from "../../lib/chat-format";
import { ChatDialog, Spinner } from "./chat-ui";

const KIND_ICON = {
  image: FiImage,
  pdf: FiFileText,
  sheet: FiFileText,
  doc: FiFileText,
  slides: FiFileText,
  archive: FiArchive,
  text: FiFileText,
  file: FiFile,
} as const;

/**
 * One attachment on a message. Everything here is Clean (the server scans during upload and only Clean files can be
 * attached), so there is no "pending scan" state to show: the shield just says so.
 */
export function AttachmentView({
  conversationId,
  attachment,
  mine,
}: {
  conversationId: string;
  attachment: ChatAttachment;
  mine: boolean;
}) {
  const name = displayFileName(attachment.originalName);
  return isImageType(attachment.contentType) ? (
    <ImageAttachment
      conversationId={conversationId}
      attachment={attachment}
      name={name}
    />
  ) : (
    <FileChip
      conversationId={conversationId}
      attachment={attachment}
      name={name}
      mine={mine}
    />
  );
}

function ImageAttachment({
  conversationId,
  attachment,
  name,
}: {
  conversationId: string;
  attachment: ChatAttachment;
  name: string;
}) {
  const { actions } = useChat();
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    let active = true;
    actions
      .attachmentUrl(conversationId, attachment.attachmentId)
      .then((value) => active && setUrl(value))
      .catch(() => active && setFailed(true));
    return () => {
      active = false;
    };
  }, [actions, conversationId, attachment.attachmentId]);

  if (failed)
    return (
      <FileChip
        conversationId={conversationId}
        attachment={attachment}
        name={name}
        mine={false}
      />
    );

  return (
    <>
      <button
        type="button"
        onClick={() => url && setOpen(true)}
        aria-label={`Open image ${name}`}
        className="block overflow-hidden rounded-xl border border-asquare-border bg-asquare-bg"
      >
        {url ? (
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={url}
            alt={name}
            className="max-h-64 max-w-full object-cover"
          />
        ) : (
          <span className="flex h-32 w-48 items-center justify-center text-muted">
            <Spinner />
          </span>
        )}
      </button>
      {open && url && (
        <ChatDialog
          title={name}
          onClose={() => setOpen(false)}
          widthClass="max-w-4xl"
        >
          <div className="space-y-3 p-4">
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img
              src={url}
              alt={name}
              className="mx-auto max-h-[70vh] max-w-full rounded-lg"
            />
            <div className="flex items-center justify-between text-xs text-muted">
              <span>
                {name} · {formatBytes(attachment.sizeBytes)}
              </span>
              <a
                href={url}
                download={name}
                className="inline-flex items-center gap-1 font-semibold text-asquare-primary hover:underline"
              >
                <FiDownload aria-hidden /> Download
              </a>
            </div>
          </div>
        </ChatDialog>
      )}
    </>
  );
}

function FileChip({
  conversationId,
  attachment,
  name,
  mine,
}: {
  conversationId: string;
  attachment: ChatAttachment;
  name: string;
  mine: boolean;
}) {
  const { actions } = useChat();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const Icon = KIND_ICON[fileKind(attachment.contentType, name)];

  const download = async () => {
    setBusy(true);
    setError(null);
    try {
      const url = await actions.attachmentUrl(
        conversationId,
        attachment.attachmentId,
      );
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = name;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
    } catch (caught) {
      setError(chatErrorMessage(caught, "The file could not be downloaded."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="max-w-xs">
      <button
        type="button"
        onClick={download}
        disabled={busy}
        aria-label={`Download ${name}`}
        className={`flex w-full items-center gap-3 rounded-xl border px-3 py-2 text-left transition hover:opacity-90 ${
          mine
            ? "border-white/30 bg-white/10 text-on-primary"
            : "border-asquare-border bg-asquare-bg text-primary"
        }`}
      >
        <span
          className={`grid h-9 w-9 shrink-0 place-items-center rounded-lg ${mine ? "bg-white/20" : "bg-asquare-muted"}`}
        >
          <Icon aria-hidden />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate text-sm font-medium">{name}</span>
          <span
            className={`flex items-center gap-1 text-[11px] ${mine ? "text-on-primary/80" : "text-muted"}`}
          >
            {attachment.sizeBytes > 0
              ? formatBytes(attachment.sizeBytes)
              : "File"}
            <span aria-hidden>·</span>
            <FiShield aria-hidden className="h-3 w-3" /> Scanned
          </span>
        </span>
        {busy ? <Spinner /> : <FiDownload aria-hidden />}
      </button>
      {error && (
        <p role="alert" className="mt-1 text-[11px] text-asquare-destructive">
          {error}
        </p>
      )}
    </div>
  );
}
