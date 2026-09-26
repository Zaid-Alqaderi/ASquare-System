import assert from "node:assert/strict";
import { test } from "node:test";
import type { ChatConversation, ChatMessage } from "../../../shared/lib/api/types/chat.types";
import {
  chatReducer,
  emptyThread,
  initialChatState,
  mergeMessages,
  TYPING_TTL_MS,
  type ChatState,
  type PendingMessage,
} from "./chat-state";

const ME = "00000000-0000-4000-8000-00000000000a";
const BOB = "00000000-0000-4000-8000-00000000000b";
const CAROL = "00000000-0000-4000-8000-00000000000c";
const CONV = "11111111-1111-4111-8111-111111111111";
const OTHER_CONV = "22222222-2222-4222-8222-222222222222";

const conversation = (over: Partial<ChatConversation> = {}): ChatConversation => ({
  id: CONV,
  type: "Group",
  title: "Team",
  membershipRole: "Member",
  lastReadSequence: 0,
  latestSequence: 0,
  unreadCount: 0,
  lastMessage: null,
  participants: [
    { employeeId: ME, displayName: "Me", membershipRole: "Member", lastReadSequence: 0 },
    { employeeId: BOB, displayName: "Bob Builder", membershipRole: "Owner", lastReadSequence: 0 },
    { employeeId: CAROL, displayName: "Carol", membershipRole: "Member", lastReadSequence: 0 },
  ],
  isArchived: false,
  ...over,
});

let counter = 0;
const message = (over: Partial<ChatMessage> = {}): ChatMessage => {
  counter += 1;
  return {
    id: `33333333-3333-4333-8333-${String(counter).padStart(12, "0")}`,
    conversationId: CONV,
    sequence: counter,
    senderEmployeeId: BOB,
    senderDisplayName: "Bob Builder",
    body: `message ${counter}`,
    createdAt: new Date(1_700_000_000_000 + counter * 1000).toISOString(),
    editedAt: null,
    deletedAt: null,
    rowVersion: `44444444-4444-4444-8444-${String(counter).padStart(12, "0")}`,
    attachments: [],
    ...over,
  };
};

const withConversation = (over: Partial<ChatConversation> = {}, selected = false, loaded = true): ChatState => ({
  ...initialChatState,
  conversations: { [CONV]: conversation(over) },
  conversationsLoaded: true,
  selectedId: selected ? CONV : null,
  threads: loaded ? { [CONV]: { ...emptyThread(), loaded: true } } : {},
});

const pending = (over: Partial<PendingMessage> = {}): PendingMessage => ({
  clientMessageId: "55555555-5555-4555-8555-555555555555",
  body: "hello",
  attachments: [],
  createdAt: new Date().toISOString(),
  status: "sending",
  error: null,
  retryable: true,
  ...over,
});

test("a live message from someone else in a closed conversation counts as unread and updates the preview", () => {
  const incoming = message({ sequence: 5 });
  const next = chatReducer(withConversation({ latestSequence: 4, isArchived: true }), {
    type: "messageUpsert", message: incoming, fromEvent: true, myEmployeeId: ME,
  });
  const c = next.conversations[CONV];
  assert.equal(c.unreadCount, 1);
  assert.equal(c.latestSequence, 5);
  assert.equal(c.lastMessage?.id, incoming.id);
  assert.equal(c.isArchived, false, "a new message unarchives the conversation");
  assert.equal(next.threads[CONV].messages.length, 1);
});

test("a live message in the open conversation does not add to unread", () => {
  const next = chatReducer(withConversation({}, true), {
    type: "messageUpsert", message: message({ sequence: 1 }), fromEvent: true, myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 0);
});

test("my own messages never count as unread", () => {
  const next = chatReducer(withConversation(), {
    type: "messageUpsert", message: message({ senderEmployeeId: ME, sequence: 1 }), fromEvent: true, myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 0);
});

test("the same live event delivered twice is applied once", () => {
  const m = message({ sequence: 1 });
  let s = withConversation();
  s = chatReducer(s, { type: "messageUpsert", message: m, fromEvent: true, myEmployeeId: ME });
  s = chatReducer(s, { type: "messageUpsert", message: m, fromEvent: true, myEmployeeId: ME });
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("an event for a thread that is not loaded still updates the list but does not invent history", () => {
  const next = chatReducer(withConversation({}, false, false), {
    type: "messageUpsert", message: message({ sequence: 1 }), fromEvent: true, myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 1);
  assert.equal(next.threads[CONV], undefined);
});

test("the live copy of my own message replaces the matching pending bubble instead of duplicating it", () => {
  let s = withConversation();
  s = chatReducer(s, { type: "pendingAdded", conversationId: CONV, pending: pending({ body: "hello" }) });
  s = chatReducer(s, {
    type: "messageUpsert", message: message({ senderEmployeeId: ME, body: "hello", sequence: 1 }), fromEvent: true, myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].pending.length, 0);
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("a confirmed send removes its pending entry and shows the server message once even if the event came first", () => {
  const m = message({ senderEmployeeId: ME, body: "hello", sequence: 1 });
  let s = withConversation();
  s = chatReducer(s, { type: "pendingAdded", conversationId: CONV, pending: pending() });
  s = chatReducer(s, { type: "messageUpsert", message: m, fromEvent: true, myEmployeeId: ME }); // event first
  s = chatReducer(s, { type: "messageConfirmed", conversationId: CONV, clientMessageId: pending().clientMessageId, message: m, myEmployeeId: ME });
  assert.equal(s.threads[CONV].pending.length, 0);
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("a failed send stays visible with its error so it can be retried, then can be discarded", () => {
  let s = withConversation();
  s = chatReducer(s, { type: "pendingAdded", conversationId: CONV, pending: pending() });
  s = chatReducer(s, { type: "pendingUpdated", conversationId: CONV, clientMessageId: pending().clientMessageId, patch: { status: "failed", error: "too fast" } });
  assert.equal(s.threads[CONV].pending[0].status, "failed");
  assert.equal(s.threads[CONV].pending[0].clientMessageId, pending().clientMessageId, "retry reuses the same client id");
  s = chatReducer(s, { type: "pendingRemoved", conversationId: CONV, clientMessageId: pending().clientMessageId });
  assert.equal(s.threads[CONV].pending.length, 0);
});

test("an edit replaces the message and a delete clears the body", () => {
  const original = message({ sequence: 1 });
  let s = chatReducer(withConversation(), { type: "messageUpsert", message: original, fromEvent: true, myEmployeeId: ME });
  const unreadAfterCreate = s.conversations[CONV].unreadCount;
  assert.equal(unreadAfterCreate, 1);
  s = chatReducer(s, { type: "messageUpsert", message: { ...original, body: "edited", editedAt: "2026-01-01T00:00:00Z", rowVersion: "66666666-6666-4666-8666-666666666666" }, fromEvent: true, myEmployeeId: ME });
  assert.equal(s.threads[CONV].messages[0].body, "edited");
  assert.equal(s.conversations[CONV].lastMessage?.body, "edited", "the preview follows an edit of the newest message");
  s = chatReducer(s, { type: "messageUpsert", message: { ...original, body: null, deletedAt: "2026-01-01T00:01:00Z" }, fromEvent: true, myEmployeeId: ME });
  assert.equal(s.threads[CONV].messages[0].body, null);
  assert.equal(s.conversations[CONV].unreadCount, unreadAfterCreate, "edits and deletes do not add unread");
});

test("someone else reading updates their read position, never moves it backwards, and leaves my unread alone", () => {
  let s = withConversation({ latestSequence: 5, unreadCount: 3 });
  s = chatReducer(s, { type: "readLocal", conversationId: CONV, sequence: 4, employeeId: BOB, isMe: false });
  assert.equal(s.conversations[CONV].participants.find((p) => p.employeeId === BOB)?.lastReadSequence, 4);
  s = chatReducer(s, { type: "readLocal", conversationId: CONV, sequence: 2, employeeId: BOB, isMe: false });
  assert.equal(s.conversations[CONV].participants.find((p) => p.employeeId === BOB)?.lastReadSequence, 4, "monotonic");
  assert.equal(s.conversations[CONV].unreadCount, 3);
});

test("me reading everything clears my unread count", () => {
  const s = chatReducer(withConversation({ latestSequence: 5, unreadCount: 3 }), {
    type: "readLocal", conversationId: CONV, sequence: 5, employeeId: ME, isMe: true,
  });
  assert.equal(s.conversations[CONV].unreadCount, 0);
  assert.equal(s.conversations[CONV].lastReadSequence, 5);
});

test("typing shows for a person, stops on request, and expires by itself", () => {
  const now = 1_000_000;
  let s = withConversation();
  s = chatReducer(s, { type: "typing", conversationId: CONV, employeeId: BOB, displayName: "Bob Builder", isTyping: true, now });
  assert.equal(Object.keys(s.typing[CONV]).length, 1);
  s = chatReducer(s, { type: "typingPrune", now: now + TYPING_TTL_MS - 1 });
  assert.equal(Object.keys(s.typing[CONV]).length, 1, "still typing before the TTL");
  s = chatReducer(s, { type: "typingPrune", now: now + TYPING_TTL_MS + 1 });
  assert.equal(Object.keys(s.typing[CONV]).length, 0, "dropped after the TTL even without a stop event");
  s = chatReducer(s, { type: "typing", conversationId: CONV, employeeId: CAROL, displayName: "Carol", isTyping: true, now });
  s = chatReducer(s, { type: "typing", conversationId: CONV, employeeId: CAROL, displayName: "Carol", isTyping: false, now });
  assert.equal(Object.keys(s.typing[CONV]).length, 0);
});

test("refreshing the newest window keeps older history and the 'more history' flag", () => {
  const older = [message({ sequence: 1 }), message({ sequence: 2 })];
  const newer = [message({ sequence: 3 }), message({ sequence: 4 })];
  let s = withConversation({}, true, false);
  s = chatReducer(s, { type: "threadLoaded", conversationId: CONV, messages: newer, hasMore: true, replace: false });
  s = chatReducer(s, { type: "threadOlderLoaded", conversationId: CONV, messages: older, hasMore: false });
  assert.equal(s.threads[CONV].hasMore, false);
  const edited = { ...newer[1], body: "changed while offline", rowVersion: "77777777-7777-4777-8777-777777777777" };
  s = chatReducer(s, { type: "threadLoaded", conversationId: CONV, messages: [newer[0], edited, message({ sequence: 5 })], hasMore: true, replace: true });
  assert.deepEqual(s.threads[CONV].messages.map((m) => m.sequence), [1, 2, 3, 4, 5]);
  assert.equal(s.threads[CONV].messages.find((m) => m.sequence === 4)?.body, "changed while offline");
  assert.equal(s.threads[CONV].hasMore, false, "paging older is the only thing that changes this");
});

test("losing a conversation (removed from the group) deselects it and tells the user", () => {
  const s = chatReducer(withConversation({}, true), { type: "conversationsLoaded", conversations: [] });
  assert.equal(s.selectedId, null);
  assert.match(s.notice ?? "", /no longer/);
});

test("mergeMessages sorts by sequence and de-duplicates by id", () => {
  const a = message({ sequence: 2 });
  const b = message({ sequence: 1 });
  assert.deepEqual(mergeMessages([a], [b, a]).map((m) => m.sequence), [1, 2]);
});

test("conversationRemoved drops the thread and clears the selection", () => {
  const s = chatReducer(
    { ...withConversation({}, true), conversations: { [CONV]: conversation(), [OTHER_CONV]: conversation({ id: OTHER_CONV }) } },
    { type: "conversationRemoved", conversationId: CONV, notice: "You left the group." },
  );
  assert.equal(s.selectedId, null);
  assert.equal(s.threads[CONV], undefined);
  assert.ok(s.conversations[OTHER_CONV]);
  assert.equal(s.notice, "You left the group.");
});
