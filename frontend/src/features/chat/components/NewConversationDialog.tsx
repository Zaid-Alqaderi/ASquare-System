"use client";

import { useState } from "react";
import { FiX } from "react-icons/fi";
import type { StaffMember } from "@/shared/lib/api";
import { useChat } from "../hooks/ChatProvider";
import { StaffPicker } from "./shared/StaffPicker";
import {
  ChatAvatar,
  ChatDialog,
  Spinner,
  inputClass,
  primaryButtonClass,
} from "./shared/chat-ui";

/** Start a direct conversation (one click on a person) or create a group (title + members). */
export function NewConversationDialog({ onClose }: { onClose: () => void }) {
  const { myEmployeeId, actions } = useChat();
  const [mode, setMode] = useState<"direct" | "group">("direct");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [members, setMembers] = useState<StaffMember[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const exclude = myEmployeeId ? [myEmployeeId] : [];

  const startDirect = async (person: StaffMember) => {
    setBusy(true);
    setError(null);
    const result = await actions.createDirect(person.employeeId);
    setBusy(false);
    if (result.ok) onClose();
    else setError(result.message);
  };

  const toggle = (person: StaffMember) =>
    setMembers((current) =>
      current.some((m) => m.employeeId === person.employeeId)
        ? current.filter((m) => m.employeeId !== person.employeeId)
        : [...current, person],
    );

  const createGroup = async () => {
    setBusy(true);
    setError(null);
    const result = await actions.createGroup(
      title,
      members.map((m) => m.employeeId),
      description,
    );
    setBusy(false);
    if (result.ok) onClose();
    else setError(result.message);
  };

  return (
    <ChatDialog title="New conversation" onClose={onClose}>
      <div className="space-y-4 p-5">
        <div
          role="tablist"
          aria-label="Conversation type"
          className="flex gap-1 rounded-lg bg-asquare-muted p-1 text-sm font-semibold"
        >
          {(["direct", "group"] as const).map((value) => (
            <button
              key={value}
              role="tab"
              type="button"
              aria-selected={mode === value}
              onClick={() => {
                setMode(value);
                setError(null);
              }}
              className={`flex-1 rounded-md px-3 py-1.5 transition ${mode === value ? "bg-asquare-panel text-primary shadow-card" : "text-muted hover:text-primary"}`}
            >
              {value === "direct" ? "Direct message" : "Group"}
            </button>
          ))}
        </div>

        {mode === "group" && (
          <label className="block space-y-1 text-xs font-medium text-muted">
            Group name
            <input
              value={title}
              maxLength={160}
              onChange={(event) => setTitle(event.target.value)}
              placeholder="e.g. Launch team"
              className={inputClass}
            />
          </label>
        )}

        {mode === "group" && (
          <label className="block space-y-1 text-xs font-medium text-muted">
            Description{" "}
            <span className="font-normal text-subtle">(optional)</span>
            <textarea
              value={description}
              maxLength={500}
              rows={2}
              onChange={(event) => setDescription(event.target.value)}
              placeholder="What is this group for?"
              className={`${inputClass} resize-none`}
            />
          </label>
        )}

        {mode === "group" && members.length > 0 && (
          <ul className="flex flex-wrap gap-2" aria-label="Selected people">
            {members.map((person) => (
              <li
                key={person.employeeId}
                className="flex items-center gap-1.5 rounded-full bg-asquare-muted py-1 pl-1 pr-2 text-xs"
              >
                <ChatAvatar
                  name={person.displayName}
                  seed={person.employeeId}
                  employeeId={person.employeeId}
                  size="xs"
                />
                {person.displayName}
                <button
                  type="button"
                  aria-label={`Remove ${person.displayName}`}
                  onClick={() => toggle(person)}
                  className="text-muted hover:text-primary"
                >
                  <FiX aria-hidden />
                </button>
              </li>
            ))}
          </ul>
        )}

        <StaffPicker
          key={mode}
          autoFocus
          excludeIds={exclude}
          selectedIds={
            mode === "group" ? members.map((m) => m.employeeId) : undefined
          }
          actionLabel={mode === "direct" ? "Message" : undefined}
          onPick={(person) =>
            mode === "direct" ? void startDirect(person) : toggle(person)
          }
        />

        {error && (
          <p role="alert" className="text-xs text-asquare-destructive">
            {error}
          </p>
        )}

        {mode === "group" ? (
          <div className="flex items-center justify-between gap-3">
            <p className="text-xs text-muted">
              {members.length === 0
                ? "Pick at least one person. You become the owner."
                : `${members.length + 1} people including you`}
            </p>
            <button
              type="button"
              className={primaryButtonClass}
              disabled={busy || !title.trim() || members.length === 0}
              onClick={() => void createGroup()}
            >
              {busy ? <Spinner /> : "Create group"}
            </button>
          </div>
        ) : (
          busy && (
            <p className="flex items-center gap-2 text-xs text-muted">
              <Spinner /> Opening conversation…
            </p>
          )
        )}
      </div>
    </ChatDialog>
  );
}
