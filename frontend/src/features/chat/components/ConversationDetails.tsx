"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";
import {
  FiArchive,
  FiCamera,
  FiCircle,
  FiEdit2,
  FiLogOut,
  FiTrash2,
  FiUserPlus,
  FiX,
} from "react-icons/fi";
import type {
  ChatConversation,
  ChatConversationParticipant,
  ChatMutualGroup,
} from "@/shared/lib/api";
import { api } from "@/shared/lib/api";
import { useChat, type ActionResult } from "../hooks/ChatProvider";
import { conversationTitle } from "../lib/chat-format";
import { setChatDisplayPref, useChatDisplayPrefs } from "../lib/chat-prefs";
import { DeactivatedMark } from "./shared/DeactivatedMark";
import { DeleteChatDialog } from "./shared/DeleteChatDialog";
import { StaffPicker } from "./shared/StaffPicker";
import {
  ChatAvatar,
  IconButton,
  RoleBadge,
  Spinner,
  inputClass,
  primaryButtonClass,
  secondaryButtonClass,
} from "./shared/chat-ui";

const PICTURE_TYPES = ["image/png", "image/jpeg", "image/webp"];
const PICTURE_MAX_BYTES = 2 * 1024 * 1024;

type Pending =
  | { kind: "remove"; member: ChatConversationParticipant }
  | { kind: "transfer"; member: ChatConversationParticipant }
  | { kind: "leave" };

/**
 * Everything about one conversation, in sections: who it is (or the group's name, picture and description), the people,
 * notifications, and how messages behave. Direct and group chats show different sections; controls you may not use are
 * left out or explained, and the server enforces every rule again.
 */
export function ConversationDetails({
  conversation,
  onClose,
}: {
  conversation: ChatConversation;
  onClose: () => void;
}) {
  const { myEmployeeId, actions } = useChat();
  const isGroup = conversation.type === "Group";
  const isOwner = conversation.membershipRole === "Owner";
  const canManage =
    isGroup && (isOwner || conversation.membershipRole === "Administrator");
  const count = conversation.participants.length;
  const atMinimum = count <= 2; // a group never drops below two members
  const other = conversation.participants.find(
    (p) => p.employeeId !== myEmployeeId,
  );

  const [deleting, setDeleting] = useState(false);
  const [pending, setPending] = useState<Pending | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const run = async (key: string, action: () => Promise<ActionResult>) => {
    setBusy(key);
    setError(null);
    const result = await action();
    setBusy(null);
    setPending(null);
    if (!result.ok) setError(result.message);
    return result.ok;
  };

  return (
    <aside
      aria-label="Conversation details"
      className="flex h-full min-h-0 flex-col"
      data-testid="chat-details"
    >
      <div className="flex items-center justify-between border-b border-asquare-border px-4 py-3">
        <h3 className="text-sm font-semibold">Details</h3>
        <IconButton label="Close details" onClick={onClose}>
          <FiX aria-hidden />
        </IconButton>
      </div>

      <div className="min-h-0 flex-1 space-y-6 overflow-y-auto p-4">
        {error && (
          <p
            role="alert"
            className="rounded-lg border border-asquare-destructive/40 p-2 text-xs text-asquare-destructive"
          >
            {error}
          </p>
        )}

        {isGroup ? (
          <GroupSection
            conversation={conversation}
            canManage={canManage}
            onError={setError}
          />
        ) : (
          <ProfileSection conversation={conversation} other={other} />
        )}

        {isGroup ? (
          <MembersSection
            conversation={conversation}
            canManage={canManage}
            isOwner={isOwner}
            atMinimum={atMinimum}
            pending={pending}
            setPending={setPending}
            busy={busy}
            run={run}
          />
        ) : (
          <MutualGroupsSection conversationId={conversation.id} />
        )}

        <Section title="Notifications">
          <Switch
            label="Mute messages"
            hint="You won't be notified about new messages here. This only affects you."
            checked={conversation.isMuted}
            onChange={(next) =>
              void run("mute", () => actions.setMuted(conversation.id, next))
            }
            disabled={busy !== null}
          />
        </Section>

        <BehaviorSection conversationId={conversation.id} />

        <Section title="Conversation">
          <div className="space-y-2">
            <button
              type="button"
              className={`${secondaryButtonClass} w-full justify-start`}
              disabled={busy !== null}
              onClick={() =>
                void run("archive", () =>
                  actions.setArchived(
                    conversation.id,
                    !conversation.isArchived,
                  ),
                )
              }
            >
              <FiArchive aria-hidden />{" "}
              {conversation.isArchived
                ? "Unarchive conversation"
                : "Archive conversation"}
            </button>
            <p className="px-1 text-[11px] text-subtle">
              Archiving hides it from your list only. A new message brings it
              back.
            </p>

            <button
              type="button"
              className={`${secondaryButtonClass} w-full justify-start`}
              disabled={busy !== null}
              data-testid="chat-mark-unread"
              onClick={() =>
                void run("unread", () => actions.markUnread(conversation.id))
              }
            >
              <FiCircle aria-hidden /> Mark as unread
            </button>

            <button
              type="button"
              className={`${secondaryButtonClass} w-full justify-start text-asquare-destructive`}
              disabled={busy !== null}
              data-testid="chat-delete"
              onClick={() => setDeleting(true)}
            >
              <FiTrash2 aria-hidden /> Delete chat
            </button>
            <p className="px-1 text-[11px] text-subtle">
              Deleting clears the messages from your view only
              {isGroup ? ", and you stay in the group" : ""}. A new message
              brings the chat back without the old history.
            </p>

            {isGroup && pending?.kind !== "leave" && (
              <>
                <button
                  type="button"
                  className={`${secondaryButtonClass} w-full justify-start text-asquare-destructive`}
                  disabled={busy !== null || isOwner || atMinimum}
                  onClick={() => setPending({ kind: "leave" })}
                >
                  <FiLogOut aria-hidden /> Leave group
                </button>
                {isOwner && (
                  <p className="px-1 text-[11px] text-subtle">
                    You are the owner: make someone else the owner before
                    leaving.
                  </p>
                )}
                {!isOwner && atMinimum && (
                  <p className="px-1 text-[11px] text-subtle">
                    A group needs at least two members, so you cannot leave this
                    one.
                  </p>
                )}
              </>
            )}
            {pending?.kind === "leave" && (
              <div
                className="space-y-2 rounded-lg bg-asquare-muted p-3 text-xs"
                role="alertdialog"
                aria-label="Confirm leave"
              >
                <p>Leave this group? You will stop receiving its messages.</p>
                <div className="flex gap-3 font-semibold">
                  <button
                    type="button"
                    className="text-asquare-destructive"
                    disabled={busy !== null}
                    onClick={() =>
                      void run("leave", () => actions.leave(conversation.id))
                    }
                  >
                    {busy === "leave" ? "…" : "Leave"}
                  </button>
                  <button
                    type="button"
                    className="text-muted"
                    onClick={() => setPending(null)}
                  >
                    Cancel
                  </button>
                </div>
              </div>
            )}
          </div>
        </Section>
      </div>
      {deleting && (
        <DeleteChatDialog
          conversation={conversation}
          onClose={() => setDeleting(false)}
        />
      )}
    </aside>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section aria-label={title}>
      <h4 className="mb-2 text-xs font-semibold uppercase tracking-wide text-muted">
        {title}
      </h4>
      {children}
    </section>
  );
}

function Switch({
  label,
  hint,
  checked,
  onChange,
  disabled,
}: {
  label: string;
  hint: string;
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
}) {
  return (
    <div className="flex items-start justify-between gap-3">
      <div className="min-w-0">
        <p className="text-sm font-medium">{label}</p>
        <p className="text-[11px] text-subtle">{hint}</p>
      </div>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        aria-label={label}
        disabled={disabled}
        onClick={() => onChange(!checked)}
        className={`relative mt-0.5 h-6 w-11 shrink-0 cursor-pointer rounded-full transition-colors duration-200 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-asquare-primary disabled:cursor-not-allowed disabled:opacity-50 ${
          checked ? "bg-asquare-primary" : "bg-asquare-muted"
        }`}
      >
        <span
          aria-hidden
          className={`absolute left-0.5 top-0.5 h-5 w-5 rounded-full bg-white shadow transition-transform duration-200 ${checked ? "translate-x-5" : ""}`}
        />
      </button>
    </div>
  );
}

/** Read status and typing: what this device shows. It never changes what other people can see about you. */
function BehaviorSection({ conversationId }: { conversationId: string }) {
  const prefs = useChatDisplayPrefs(conversationId);
  return (
    <Section title="Message behavior">
      <div className="space-y-3">
        <Switch
          label="Read status"
          hint="Shows Sent, Delivered and Seen under your latest message."
          checked={prefs.showReadStatus}
          onChange={(next) =>
            setChatDisplayPref(conversationId, { showReadStatus: next })
          }
        />
        <Switch
          label="Typing status"
          hint="Shows when someone is typing. Others still see when you type."
          checked={prefs.showTyping}
          onChange={(next) =>
            setChatDisplayPref(conversationId, { showTyping: next })
          }
        />
      </div>
    </Section>
  );
}

/** Inline nickname editing. The real account name is always shown next to it and never changes. */
function NicknameEditor({
  conversationId,
  employeeId,
  nickname,
  realName,
  canEdit,
  scopeHint,
}: {
  conversationId: string;
  employeeId: string;
  nickname: string | null;
  realName: string;
  canEdit: boolean;
  scopeHint: string;
}) {
  const { actions } = useChat();
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(nickname ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const save = async (value: string) => {
    setBusy(true);
    setError(null);
    const result = await actions.setNickname(conversationId, employeeId, value);
    setBusy(false);
    if (result.ok) setEditing(false);
    else setError(result.message);
  };

  if (!editing) {
    return (
      <div className="flex items-center gap-2 text-xs">
        <span className="min-w-0 truncate text-muted">
          {nickname ? (
            <>
              Nickname:{" "}
              <span className="font-medium text-primary">{nickname}</span>
            </>
          ) : canEdit ? (
            "No nickname"
          ) : (
            ""
          )}
        </span>
        {canEdit && (
          <button
            type="button"
            title={nickname ? "Change nickname" : "Set a nickname"}
            className="inline-flex shrink-0 items-center gap-1 font-semibold text-asquare-primary hover:underline"
            onClick={() => {
              setDraft(nickname ?? "");
              setError(null);
              setEditing(true);
            }}
          >
            <FiEdit2 aria-hidden /> {nickname ? "Edit" : "Add"}
          </button>
        )}
      </div>
    );
  }

  return (
    <form
      className="w-full space-y-1.5 text-left"
      onSubmit={(event) => {
        event.preventDefault();
        void save(draft);
      }}
    >
      <label className="block text-[11px] font-medium text-muted">
        Nickname for {realName}
        <input
          autoFocus
          value={draft}
          maxLength={60}
          placeholder={realName}
          onChange={(event) => setDraft(event.target.value)}
          onKeyDown={(event) => event.key === "Escape" && setEditing(false)}
          className={`${inputClass} mt-1`}
        />
      </label>
      <p className="text-[11px] text-subtle">{scopeHint}</p>
      {error && (
        <p role="alert" className="text-[11px] text-asquare-destructive">
          {error}
        </p>
      )}
      <div className="flex items-center gap-3 text-xs font-semibold">
        <button
          type="submit"
          disabled={busy}
          className="text-asquare-primary hover:underline"
        >
          {busy ? "Saving…" : "Save"}
        </button>
        {nickname && (
          <button
            type="button"
            disabled={busy}
            className="text-asquare-destructive hover:underline"
            onClick={() => void save("")}
          >
            Remove
          </button>
        )}
        <button
          type="button"
          disabled={busy}
          className="text-muted hover:underline"
          onClick={() => setEditing(false)}
        >
          Cancel
        </button>
      </div>
    </form>
  );
}

/** Direct chats: who this is. */
function ProfileSection({
  conversation,
  other,
}: {
  conversation: ChatConversation;
  other: ChatConversationParticipant | undefined;
}) {
  const { myEmployeeId } = useChat();
  const title = conversationTitle(conversation, myEmployeeId);
  return (
    <Section title="Profile">
      <div className="flex flex-col items-center gap-2 text-center">
        <ChatAvatar
          name={title}
          seed={other?.employeeId}
          employeeId={other?.employeeId}
          size="lg"
        />
        <div>
          <p className="flex items-center justify-center gap-1.5 text-base font-semibold">
            {other?.displayName ?? title}
            {other?.isDeactivated && <DeactivatedMark />}
          </p>
          <p className="text-xs text-muted">Direct message</p>
        </div>
        {other && (
          <NicknameEditor
            conversationId={conversation.id}
            employeeId={other.employeeId}
            nickname={other.nickname}
            realName={other.displayName}
            canEdit
            scopeHint="Only you see this nickname. It doesn't change their name."
          />
        )}
      </div>
    </Section>
  );
}

/** Direct chats: the groups you and this person are both in. */
function MutualGroupsSection({ conversationId }: { conversationId: string }) {
  const { state, actions } = useChat();
  const [groups, setGroups] = useState<ChatMutualGroup[] | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    setGroups(null);
    setFailed(false);
    api.chat.conversations
      .mutualGroups(conversationId, controller.signal)
      .then(setGroups)
      .catch(() => !controller.signal.aborted && setFailed(true));
    return () => controller.abort();
  }, [conversationId]);

  return (
    <Section title="Groups in common">
      {failed ? (
        <p className="text-xs text-muted">Shared groups could not be loaded.</p>
      ) : groups === null ? (
        <p className="flex items-center gap-2 text-xs text-muted">
          <Spinner /> Loading…
        </p>
      ) : groups.length === 0 ? (
        <p className="rounded-lg border border-dashed border-asquare-border p-3 text-center text-xs text-muted">
          No groups in common yet.
        </p>
      ) : (
        <ul className="space-y-1">
          {groups.map((group) => {
            const name = group.title?.trim() || "Untitled group";
            const open = Boolean(state.conversations[group.id]);
            return (
              <li key={group.id}>
                <button
                  type="button"
                  disabled={!open}
                  title={open ? `Open ${name}` : undefined}
                  onClick={() => actions.select(group.id)}
                  className="flex w-full items-center gap-3 rounded-lg px-2 py-1.5 text-left transition hover:bg-asquare-muted/60 disabled:cursor-default disabled:hover:bg-transparent"
                >
                  <ChatAvatar
                    name={name}
                    seed={group.id}
                    group
                    groupPicture={{
                      conversationId: group.id,
                      updatedAt: group.pictureUpdatedAt,
                    }}
                    size="sm"
                  />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium">
                      {name}
                    </span>
                    <span className="block text-[11px] text-muted">
                      {group.memberCount} members
                    </span>
                  </span>
                </button>
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}

/** Groups: picture, name and optional description. Owners and administrators can edit; everyone can read. */
function GroupSection({
  conversation,
  canManage,
  onError,
}: {
  conversation: ChatConversation;
  canManage: boolean;
  onError: (message: string | null) => void;
}) {
  const { actions } = useChat();
  const title = conversationTitle(conversation, null);
  const fileRef = useRef<HTMLInputElement>(null);
  const [name, setName] = useState(conversation.title ?? "");
  const [description, setDescription] = useState(
    conversation.description ?? "",
  );
  const [saving, setSaving] = useState(false);
  const [pictureBusy, setPictureBusy] = useState(false);

  // Follow the server's copy when it changes (an edit from elsewhere, or right after saving).
  useEffect(() => setName(conversation.title ?? ""), [conversation.title]);
  useEffect(
    () => setDescription(conversation.description ?? ""),
    [conversation.description],
  );

  const dirty =
    name.trim() !== (conversation.title ?? "") ||
    description.trim() !== (conversation.description ?? "");

  const save = async () => {
    setSaving(true);
    onError(null);
    const result = await actions.updateGroupDetails(
      conversation.id,
      name,
      description,
    );
    setSaving(false);
    if (!result.ok) onError(result.message);
  };

  const pick = async (file: File | undefined) => {
    if (!file) return;
    if (!PICTURE_TYPES.includes(file.type))
      return onError("Choose a PNG, JPEG or WebP image.");
    if (file.size > PICTURE_MAX_BYTES)
      return onError("That image is over 2 MB. Choose a smaller one.");
    setPictureBusy(true);
    onError(null);
    const result = await actions.setGroupPicture(conversation.id, file);
    setPictureBusy(false);
    if (!result.ok) onError(result.message);
  };

  const removePicture = async () => {
    setPictureBusy(true);
    onError(null);
    const result = await actions.removeGroupPicture(conversation.id);
    setPictureBusy(false);
    if (!result.ok) onError(result.message);
  };

  return (
    <Section title="Group">
      <div className="flex flex-col items-center gap-3">
        <div className="relative">
          <ChatAvatar
            name={title}
            seed={conversation.id}
            group
            groupPicture={{
              conversationId: conversation.id,
              updatedAt: conversation.pictureUpdatedAt,
            }}
            size="lg"
          />
          {pictureBusy && (
            <span className="absolute inset-0 grid place-items-center rounded-full bg-black/40 text-white">
              <Spinner />
            </span>
          )}
        </div>
        {canManage && (
          <div className="flex items-center gap-3 text-xs font-semibold">
            <input
              ref={fileRef}
              type="file"
              accept={PICTURE_TYPES.join(",")}
              className="sr-only"
              aria-label="Group picture"
              onChange={(event) => {
                void pick(event.target.files?.[0]);
                event.target.value = "";
              }}
            />
            <button
              type="button"
              disabled={pictureBusy}
              title="Upload a group picture"
              className="inline-flex items-center gap-1 text-asquare-primary hover:underline"
              onClick={() => fileRef.current?.click()}
            >
              <FiCamera aria-hidden />{" "}
              {conversation.pictureUpdatedAt ? "Change picture" : "Add picture"}
            </button>
            {conversation.pictureUpdatedAt && (
              <button
                type="button"
                disabled={pictureBusy}
                className="text-asquare-destructive hover:underline"
                onClick={() => void removePicture()}
              >
                Remove
              </button>
            )}
          </div>
        )}
      </div>

      {canManage ? (
        <form
          className="mt-4 space-y-3"
          onSubmit={(event) => {
            event.preventDefault();
            void save();
          }}
        >
          <label className="block text-xs font-medium text-muted">
            Group name
            <input
              value={name}
              maxLength={160}
              required
              onChange={(event) => setName(event.target.value)}
              className={`${inputClass} mt-1`}
            />
          </label>
          <label className="block text-xs font-medium text-muted">
            Description{" "}
            <span className="font-normal text-subtle">(optional)</span>
            <textarea
              value={description}
              maxLength={500}
              rows={3}
              placeholder="What is this group for?"
              onChange={(event) => setDescription(event.target.value)}
              className={`${inputClass} mt-1 resize-none`}
            />
          </label>
          <div className="flex justify-end">
            <button
              type="submit"
              className={primaryButtonClass}
              disabled={saving || !dirty || !name.trim()}
            >
              {saving ? <Spinner /> : "Save changes"}
            </button>
          </div>
        </form>
      ) : (
        <div className="mt-4 space-y-1 text-center">
          <p className="text-base font-semibold">{title}</p>
          {conversation.description ? (
            <p className="whitespace-pre-wrap text-xs text-muted">
              {conversation.description}
            </p>
          ) : (
            <p className="text-xs text-subtle">No description.</p>
          )}
        </div>
      )}
    </Section>
  );
}

/** Groups: everyone in the group, with pictures and nicknames, and (for owners and administrators) the controls. */
function MembersSection({
  conversation,
  canManage,
  isOwner,
  atMinimum,
  pending,
  setPending,
  busy,
  run,
}: {
  conversation: ChatConversation;
  canManage: boolean;
  isOwner: boolean;
  atMinimum: boolean;
  pending: Pending | null;
  setPending: (pending: Pending | null) => void;
  busy: string | null;
  run: (key: string, action: () => Promise<ActionResult>) => Promise<boolean>;
}) {
  const { myEmployeeId, actions } = useChat();
  const [adding, setAdding] = useState(false);
  const ordered = [...conversation.participants].sort(
    (a, b) => rank(a) - rank(b) || a.displayName.localeCompare(b.displayName),
  );

  return (
    <Section title={`Members (${conversation.participants.length})`}>
      {canManage && (
        <div className="mb-2 flex justify-end">
          <button
            type="button"
            onClick={() => setAdding((v) => !v)}
            className="inline-flex items-center gap-1 text-xs font-semibold text-asquare-primary hover:underline"
          >
            <FiUserPlus aria-hidden /> {adding ? "Done" : "Add"}
          </button>
        </div>
      )}
      {adding && canManage && (
        <div className="mb-3">
          <StaffPicker
            autoFocus
            actionLabel="Add"
            excludeIds={conversation.participants.map((p) => p.employeeId)}
            onPick={(person) =>
              void run(`add:${person.employeeId}`, () =>
                actions.addMember(conversation.id, person.employeeId),
              )
            }
          />
          {busy?.startsWith("add:") && (
            <p className="mt-2 flex items-center gap-2 text-xs text-muted">
              <Spinner /> Adding…
            </p>
          )}
        </div>
      )}

      <ul className="space-y-1">
        {ordered.map((member) => {
          const isMe = member.employeeId === myEmployeeId;
          const canRemove =
            canManage && !isMe && member.membershipRole !== "Owner";
          const canPromote =
            isOwner && !isMe && member.membershipRole !== "Owner";
          const canNickname = isMe || canManage;
          const confirming =
            pending &&
            "member" in pending &&
            pending.member.employeeId === member.employeeId
              ? pending
              : null;
          const shownName = member.nickname ?? member.displayName;
          return (
            <li
              key={member.employeeId}
              data-testid="chat-member"
              data-employee-id={member.employeeId}
              className="rounded-lg px-2 py-2 hover:bg-asquare-muted/50"
            >
              <div className="flex items-center gap-3">
                <ChatAvatar
                  name={shownName}
                  seed={member.employeeId}
                  employeeId={member.employeeId}
                  size="sm"
                />
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-medium">
                    {shownName}
                    {member.isDeactivated && (
                      <DeactivatedMark className="ml-1.5" />
                    )}
                    {isMe && (
                      <span className="ml-1 text-xs font-normal text-muted">
                        (you)
                      </span>
                    )}
                  </span>
                  {member.nickname && (
                    <span className="block truncate text-[11px] text-muted">
                      {member.displayName}
                    </span>
                  )}
                </span>
                <RoleBadge role={member.membershipRole} />
              </div>
              <div className="mt-1 pl-11">
                <NicknameEditor
                  conversationId={conversation.id}
                  employeeId={member.employeeId}
                  nickname={member.nickname}
                  realName={member.displayName}
                  canEdit={canNickname}
                  scopeHint="Everyone in this group sees this nickname here. It doesn't change their account name."
                />
              </div>
              {(canPromote || canRemove) && !confirming && (
                <div className="mt-1.5 flex flex-wrap gap-x-3 gap-y-1 pl-11 text-[11px] font-semibold">
                  {canPromote && member.membershipRole === "Member" && (
                    <button
                      type="button"
                      disabled={busy !== null}
                      className="text-asquare-primary hover:underline"
                      onClick={() =>
                        void run(`role:${member.employeeId}`, () =>
                          actions.setRole(
                            conversation.id,
                            member.employeeId,
                            "Administrator",
                          ),
                        )
                      }
                    >
                      {busy === `role:${member.employeeId}`
                        ? "…"
                        : "Make admin"}
                    </button>
                  )}
                  {canPromote && member.membershipRole === "Administrator" && (
                    <button
                      type="button"
                      disabled={busy !== null}
                      className="text-asquare-primary hover:underline"
                      onClick={() =>
                        void run(`role:${member.employeeId}`, () =>
                          actions.setRole(
                            conversation.id,
                            member.employeeId,
                            "Member",
                          ),
                        )
                      }
                    >
                      {busy === `role:${member.employeeId}`
                        ? "…"
                        : "Remove admin"}
                    </button>
                  )}
                  {canPromote && (
                    <button
                      type="button"
                      disabled={busy !== null}
                      className="text-asquare-primary hover:underline"
                      onClick={() => setPending({ kind: "transfer", member })}
                    >
                      Make owner
                    </button>
                  )}
                  {canRemove && (
                    <button
                      type="button"
                      disabled={busy !== null || atMinimum}
                      title={
                        atMinimum
                          ? "A group needs at least two members."
                          : undefined
                      }
                      className="text-asquare-destructive hover:underline disabled:opacity-40 disabled:no-underline"
                      onClick={() => setPending({ kind: "remove", member })}
                    >
                      Remove
                    </button>
                  )}
                </div>
              )}
              {confirming && (
                <div
                  className="mt-2 space-y-2 rounded-lg bg-asquare-muted p-2 pl-3 text-xs"
                  role="alertdialog"
                  aria-label="Confirm"
                >
                  <p>
                    {confirming.kind === "transfer"
                      ? `Make ${member.displayName} the owner? You become an administrator and can no longer change roles.`
                      : `Remove ${member.displayName} from the group? They lose access to the conversation.`}
                  </p>
                  <div className="flex gap-3 font-semibold">
                    <button
                      type="button"
                      disabled={busy !== null}
                      className={
                        confirming.kind === "remove"
                          ? "text-asquare-destructive"
                          : "text-asquare-primary"
                      }
                      onClick={() =>
                        void run(
                          `${confirming.kind}:${member.employeeId}`,
                          () =>
                            confirming.kind === "transfer"
                              ? actions.transferOwnership(
                                  conversation.id,
                                  member.employeeId,
                                )
                              : actions.removeMember(
                                  conversation.id,
                                  member.employeeId,
                                ),
                        )
                      }
                    >
                      {busy
                        ? "…"
                        : confirming.kind === "transfer"
                          ? "Transfer ownership"
                          : "Remove"}
                    </button>
                    <button
                      type="button"
                      className="text-muted"
                      onClick={() => setPending(null)}
                    >
                      Cancel
                    </button>
                  </div>
                </div>
              )}
            </li>
          );
        })}
      </ul>
    </Section>
  );
}

const rank = (p: ChatConversationParticipant) =>
  p.membershipRole === "Owner"
    ? 0
    : p.membershipRole === "Administrator"
      ? 1
      : 2;
