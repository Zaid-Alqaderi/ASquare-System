"use client";

import { useEffect, useRef, useState } from "react";
import { MdPhotoCamera } from "react-icons/md";
import { UserAvatar } from "@/shared/components/ui";
import { describeApiError, type ProfileGender } from "@/shared/lib/api";
import {
  AVATAR_ACCEPT,
  AVATAR_CONTENT_TYPES,
  AVATAR_MAX_BYTES,
} from "../../config";
import { PROFILE_CONTENT } from "../../content";
import { saveMyAvatar, useMyAvatar } from "../../hooks";

/**
 * The large avatar. Hover, focus or tap opens the file picker; the chosen image shows as a local preview and nothing
 * is sent until Save. The saved photo replaces the current one on the server; Cancel drops the preview.
 */
export default function ProfileAvatarEditor({
  name,
  gender,
}: {
  name: string;
  gender?: ProfileGender | null;
}) {
  const copy = PROFILE_CONTENT.avatar;
  const avatar = useMyAvatar();
  const input = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    if (!file) {
      setPreview(null);
      return;
    }
    const url = URL.createObjectURL(file);
    setPreview(url);
    return () => URL.revokeObjectURL(url);
  }, [file]);

  const reset = () => {
    setFile(null);
    if (input.current) input.current.value = "";
  };

  const onPick = (picked: File | undefined) => {
    setSaved(false);
    if (!picked) return;
    if (!(AVATAR_CONTENT_TYPES as readonly string[]).includes(picked.type)) {
      setError(copy.wrongType);
      reset();
      return;
    }
    if (picked.size > AVATAR_MAX_BYTES) {
      setError(copy.tooLarge);
      reset();
      return;
    }
    setError(null);
    setFile(picked);
  };

  const onSave = async () => {
    if (!file || saving) return;
    setSaving(true);
    setError(null);
    try {
      await saveMyAvatar(file);
      reset();
      setSaved(true);
    } catch (caught) {
      setError(describeApiError(caught, copy.saveFailed));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="flex flex-col items-center gap-3">
      <div className="group relative rounded-full">
        <UserAvatar
          name={name}
          image={preview ?? avatar.url}
          gender={gender}
          size="xl"
          showStatus={false}
          className="[&>span]:size-28 [&>span]:text-3xl"
        />
        <button
          type="button"
          onClick={() => input.current?.click()}
          disabled={saving}
          aria-label={copy.overlay}
          title={`${copy.overlay}. ${copy.hint}`}
          data-testid="avatar-edit"
          className="absolute inset-0 grid place-items-center rounded-full bg-black/45 text-white opacity-0 transition-opacity duration-200 focus-visible:opacity-100 group-hover:opacity-100 disabled:cursor-wait"
        >
          <MdPhotoCamera className="size-7" aria-hidden />
        </button>
        {/* Touch screens have no hover, so a small badge shows the avatar is tappable. */}
        <span
          aria-hidden
          className="pointer-events-none absolute bottom-1 right-1 grid size-7 place-items-center rounded-full border-2 border-asquare-panel bg-asquare-primary text-white [@media(hover:hover)]:hidden"
        >
          <MdPhotoCamera className="size-3.5" />
        </span>
      </div>
      <input
        ref={input}
        type="file"
        accept={AVATAR_ACCEPT}
        className="sr-only"
        aria-label={copy.choose}
        data-testid="avatar-file-input"
        onChange={(event) => onPick(event.target.files?.[0])}
      />

      {file && (
        <div className="flex flex-col items-center gap-2">
          <span className="text-[11px] text-muted">{copy.previewLabel}</span>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => void onSave()}
              disabled={saving}
              data-testid="avatar-save"
              className="rounded-lg bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-white transition-opacity hover:opacity-90 disabled:cursor-wait disabled:opacity-60"
            >
              {saving ? copy.saving : copy.save}
            </button>
            <button
              type="button"
              onClick={reset}
              disabled={saving}
              className="rounded-lg px-3 py-1.5 text-xs font-semibold text-muted transition-colors hover:text-primary disabled:opacity-60"
            >
              {copy.cancel}
            </button>
          </div>
        </div>
      )}
      <p
        role="status"
        aria-live="polite"
        className={`min-h-4 text-center text-xs ${error ? "text-asquare-destructive" : "text-asquare-success"}`}
      >
        {error ?? (saved ? copy.saved : "")}
      </p>
    </div>
  );
}
