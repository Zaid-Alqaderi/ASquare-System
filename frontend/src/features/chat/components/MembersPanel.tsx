"use client";

import { useState } from "react";
import { FiArchive, FiLogOut, FiUserPlus, FiX } from "react-icons/fi";
import type { ChatConversation, ChatConversationParticipant } from "@/shared/lib/api";
import { useChat, type ActionResult } from "../hooks/ChatProvider";
import { conversationTitle } from "../lib/chat-format";
import { StaffPicker } from "./shared/StaffPicker";
import { ChatAvatar, IconButton, RoleBadge, Spinner, secondaryButtonClass } from "./shared/chat-ui";

type Pending =
  | { kind: "remove"; member: ChatConversationParticipant }
  | { kind: "transfer"; member: ChatConversationParticipant }
  | { kind: "leave" };

/** Details side panel: who is in the conversation and what you may do about it (rules enforced by the server too). */
export function MembersPanel({ conversation, onClose }: { conversation: ChatConversation; onClose: () => void }) {
  const { myEmployeeId, actions } = useChat();
  const isGroup = conversation.type === "Group";
  const title = conversationTitle(conversation, myEmployeeId);
  const isOwner = conversation.membershipRole === "Owner";
  const canManage = isGroup && (isOwner || conversation.membershipRole === "Administrator");
  const count = conversation.participants.length;
  const atMinimum = count <= 2; // a group never drops below two members

  const [adding, setAdding] = useState(false);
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

  const ordered = [...conversation.participants].sort((a, b) => rank(a) - rank(b) || a.displayName.localeCompare(b.displayName));

  return (
    <aside aria-label="Conversation details" className="flex h-full min-h-0 flex-col" data-testid="chat-details">
      <div className="flex items-center justify-between border-b border-asquare-border px-4 py-3">
        <h3 className="text-sm font-semibold">Details</h3>
        <IconButton label="Close details" onClick={onClose}><FiX aria-hidden /></IconButton>
      </div>

      <div className="min-h-0 flex-1 space-y-5 overflow-y-auto p-4">
        <div className="flex flex-col items-center gap-2 text-center">
          <ChatAvatar name={title} seed={isGroup ? conversation.id : ordered.find((p) => p.employeeId !== myEmployeeId)?.employeeId} group={isGroup} size="lg" />
          <p className="text-base font-semibold">{title}</p>
          <p className="text-xs text-muted">{isGroup ? `Group · ${count} members` : "Direct message"}</p>
        </div>

        {error && <p role="alert" className="rounded-lg border border-asquare-destructive/40 p-2 text-xs text-asquare-destructive">{error}</p>}

        <section aria-label="Members">
          <div className="mb-2 flex items-center justify-between">
            <h4 className="text-xs font-semibold uppercase tracking-wide text-muted">{isGroup ? "Members" : "People"}</h4>
            {canManage && (
              <button type="button" onClick={() => setAdding((v) => !v)} className="inline-flex items-center gap-1 text-xs font-semibold text-asquare-primary hover:underline">
                <FiUserPlus aria-hidden /> {adding ? "Done" : "Add"}
              </button>
            )}
          </div>

          {adding && canManage && (
            <div className="mb-3">
              <StaffPicker
                autoFocus
                actionLabel="Add"
                excludeIds={conversation.participants.map((p) => p.employeeId)}
                onPick={(person) => void run(`add:${person.employeeId}`, () => actions.addMember(conversation.id, person.employeeId))}
              />
              {busy?.startsWith("add:") && <p className="mt-2 flex items-center gap-2 text-xs text-muted"><Spinner /> Adding…</p>}
            </div>
          )}

          <ul className="space-y-1">
            {ordered.map((member) => {
              const isMe = member.employeeId === myEmployeeId;
              const canRemove = canManage && !isMe && member.membershipRole !== "Owner";
              const canPromote = isGroup && isOwner && !isMe && member.membershipRole !== "Owner";
              const confirming = pending && "member" in pending && pending.member.employeeId === member.employeeId ? pending : null;
              return (
                <li key={member.employeeId} data-testid="chat-member" data-employee-id={member.employeeId} className="rounded-lg px-2 py-2 hover:bg-asquare-muted/50">
                  <div className="flex items-center gap-3">
                    <ChatAvatar name={member.displayName} seed={member.employeeId} size="sm" />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-medium">{member.displayName}{isMe && <span className="ml-1 text-xs font-normal text-muted">(you)</span>}</span>
                    </span>
                    {isGroup && <RoleBadge role={member.membershipRole} />}
                  </div>
                  {(canPromote || canRemove) && !confirming && (
                    <div className="mt-1.5 flex flex-wrap gap-x-3 gap-y-1 pl-11 text-[11px] font-semibold">
                      {canPromote && member.membershipRole === "Member" && (
                        <button type="button" disabled={busy !== null} className="text-asquare-primary hover:underline" onClick={() => void run(`role:${member.employeeId}`, () => actions.setRole(conversation.id, member.employeeId, "Administrator"))}>
                          {busy === `role:${member.employeeId}` ? "…" : "Make admin"}
                        </button>
                      )}
                      {canPromote && member.membershipRole === "Administrator" && (
                        <button type="button" disabled={busy !== null} className="text-asquare-primary hover:underline" onClick={() => void run(`role:${member.employeeId}`, () => actions.setRole(conversation.id, member.employeeId, "Member"))}>
                          {busy === `role:${member.employeeId}` ? "…" : "Remove admin"}
                        </button>
                      )}
                      {canPromote && (
                        <button type="button" disabled={busy !== null} className="text-asquare-primary hover:underline" onClick={() => setPending({ kind: "transfer", member })}>
                          Make owner
                        </button>
                      )}
                      {canRemove && (
                        <button
                          type="button"
                          disabled={busy !== null || atMinimum}
                          title={atMinimum ? "A group needs at least two members." : undefined}
                          className="text-asquare-destructive hover:underline disabled:opacity-40 disabled:no-underline"
                          onClick={() => setPending({ kind: "remove", member })}
                        >
                          Remove
                        </button>
                      )}
                    </div>
                  )}
                  {confirming && (
                    <div className="mt-2 space-y-2 rounded-lg bg-asquare-muted p-2 pl-3 text-xs" role="alertdialog" aria-label="Confirm">
                      <p>
                        {confirming.kind === "transfer"
                          ? `Make ${member.displayName} the owner? You become an administrator and can no longer change roles.`
                          : `Remove ${member.displayName} from the group? They lose access to the conversation.`}
                      </p>
                      <div className="flex gap-3 font-semibold">
                        <button
                          type="button"
                          disabled={busy !== null}
                          className={confirming.kind === "remove" ? "text-asquare-destructive" : "text-asquare-primary"}
                          onClick={() =>
                            void run(`${confirming.kind}:${member.employeeId}`, () =>
                              confirming.kind === "transfer"
                                ? actions.transferOwnership(conversation.id, member.employeeId)
                                : actions.removeMember(conversation.id, member.employeeId),
                            )
                          }
                        >
                          {busy ? "…" : confirming.kind === "transfer" ? "Transfer ownership" : "Remove"}
                        </button>
                        <button type="button" className="text-muted" onClick={() => setPending(null)}>Cancel</button>
                      </div>
                    </div>
                  )}
                </li>
              );
            })}
          </ul>
        </section>

        <section aria-label="Actions" className="space-y-2 border-t border-asquare-border pt-4">
          <button
            type="button"
            className={`${secondaryButtonClass} w-full justify-start`}
            disabled={busy !== null}
            onClick={() => void run("archive", () => actions.setArchived(conversation.id, !conversation.isArchived))}
          >
            <FiArchive aria-hidden /> {conversation.isArchived ? "Unarchive conversation" : "Archive conversation"}
          </button>
          <p className="px-1 text-[11px] text-subtle">Archiving hides it from your list only. A new message brings it back.</p>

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
              {isOwner && <p className="px-1 text-[11px] text-subtle">You are the owner: make someone else the owner before leaving.</p>}
              {!isOwner && atMinimum && <p className="px-1 text-[11px] text-subtle">A group needs at least two members, so you cannot leave this one.</p>}
            </>
          )}
          {pending?.kind === "leave" && (
            <div className="space-y-2 rounded-lg bg-asquare-muted p-3 text-xs" role="alertdialog" aria-label="Confirm leave">
              <p>Leave this group? You will stop receiving its messages.</p>
              <div className="flex gap-3 font-semibold">
                <button type="button" className="text-asquare-destructive" disabled={busy !== null} onClick={() => void run("leave", () => actions.leave(conversation.id))}>
                  {busy === "leave" ? "…" : "Leave"}
                </button>
                <button type="button" className="text-muted" onClick={() => setPending(null)}>Cancel</button>
              </div>
            </div>
          )}
        </section>
      </div>
    </aside>
  );
}

const rank = (p: ChatConversationParticipant) => (p.membershipRole === "Owner" ? 0 : p.membershipRole === "Administrator" ? 1 : 2);
