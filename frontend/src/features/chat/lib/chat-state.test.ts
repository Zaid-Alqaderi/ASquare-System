import assert from "node:assert/strict";
import { test } from "node:test";
import type {
  ChatConversation,
  ChatMessage,
} from "../../../shared/lib/api/types/chat.types";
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

const conversation = (
  over: Partial<ChatConversation> = {},
): ChatConversation => ({
  id: CONV,
  type: "Group",
  title: "Team",
  membershipRole: "Member",
  lastReadSequence: 0,
  latestSequence: 0,
  unreadCount: 0,
  lastMessage: null,
  participants: [
    {
      employeeId: ME,
      displayName: "Me",
      membershipRole: "Member",
      lastReadSequence: 0,
      lastDeliveredSequence: 0,
      nickname: null,
      isDeactivated: false,
    },
    {
      employeeId: BOB,
      displayName: "Bob Builder",
      membershipRole: "Owner",
      lastReadSequence: 0,
      lastDeliveredSequence: 0,
      nickname: null,
      isDeactivated: false,
    },
    {
      employeeId: CAROL,
      displayName: "Carol",
      membershipRole: "Member",
      lastReadSequence: 0,
      lastDeliveredSequence: 0,
      nickname: null,
      isDeactivated: false,
    },
  ],
  isArchived: false,
  isMarkedUnread: false,
  isUnread: false,
  description: null,
  pictureUpdatedAt: null,
  isMuted: false,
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
    reactions: [],
    replyTo: null,
    pinnedAt: null,
    pinnedByEmployeeId: null,
    mentionedEmployeeIds: [],
    ...over,
  };
};

const withConversation = (
  over: Partial<ChatConversation> = {},
  selected = false,
  loaded = true,
): ChatState => ({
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
  replyTo: null,
  mentionedEmployeeIds: [],
  createdAt: new Date().toISOString(),
  status: "sending",
  error: null,
  retryable: true,
  ...over,
});

test("a live message from someone else in a closed conversation counts as unread and updates the preview", () => {
  const incoming = message({ sequence: 5 });
  const next = chatReducer(
    withConversation({ latestSequence: 4, isArchived: true }),
    {
      type: "messageUpsert",
      message: incoming,
      fromEvent: true,
      myEmployeeId: ME,
    },
  );
  const c = next.conversations[CONV];
  assert.equal(c.unreadCount, 1);
  assert.equal(c.latestSequence, 5);
  assert.equal(c.lastMessage?.id, incoming.id);
  assert.equal(
    c.isArchived,
    false,
    "a new message unarchives the conversation",
  );
  assert.equal(next.threads[CONV].messages.length, 1);
});

test("a live message in the open conversation does not add to unread", () => {
  const next = chatReducer(withConversation({}, true), {
    type: "messageUpsert",
    message: message({ sequence: 1 }),
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 0);
});

test("my own messages never count as unread", () => {
  const next = chatReducer(withConversation(), {
    type: "messageUpsert",
    message: message({ senderEmployeeId: ME, sequence: 1 }),
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 0);
});

test("the same live event delivered twice is applied once", () => {
  const m = message({ sequence: 1 });
  let s = withConversation();
  s = chatReducer(s, {
    type: "messageUpsert",
    message: m,
    fromEvent: true,
    myEmployeeId: ME,
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: m,
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("an event for a thread that is not loaded still updates the list but does not invent history", () => {
  const next = chatReducer(withConversation({}, false, false), {
    type: "messageUpsert",
    message: message({ sequence: 1 }),
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].unreadCount, 1);
  assert.equal(next.threads[CONV], undefined);
});

test("the live copy of my own message replaces the matching pending bubble instead of duplicating it", () => {
  let s = withConversation();
  s = chatReducer(s, {
    type: "pendingAdded",
    conversationId: CONV,
    pending: pending({ body: "hello" }),
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: message({ senderEmployeeId: ME, body: "hello", sequence: 1 }),
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].pending.length, 0);
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("a confirmed send removes its pending entry and shows the server message once even if the event came first", () => {
  const m = message({ senderEmployeeId: ME, body: "hello", sequence: 1 });
  let s = withConversation();
  s = chatReducer(s, {
    type: "pendingAdded",
    conversationId: CONV,
    pending: pending(),
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: m,
    fromEvent: true,
    myEmployeeId: ME,
  }); // event first
  s = chatReducer(s, {
    type: "messageConfirmed",
    conversationId: CONV,
    clientMessageId: pending().clientMessageId,
    message: m,
    myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].pending.length, 0);
  assert.equal(s.threads[CONV].messages.length, 1);
});

test("a failed send stays visible with its error so it can be retried, then can be discarded", () => {
  let s = withConversation();
  s = chatReducer(s, {
    type: "pendingAdded",
    conversationId: CONV,
    pending: pending(),
  });
  s = chatReducer(s, {
    type: "pendingUpdated",
    conversationId: CONV,
    clientMessageId: pending().clientMessageId,
    patch: { status: "failed", error: "too fast" },
  });
  assert.equal(s.threads[CONV].pending[0].status, "failed");
  assert.equal(
    s.threads[CONV].pending[0].clientMessageId,
    pending().clientMessageId,
    "retry reuses the same client id",
  );
  s = chatReducer(s, {
    type: "pendingRemoved",
    conversationId: CONV,
    clientMessageId: pending().clientMessageId,
  });
  assert.equal(s.threads[CONV].pending.length, 0);
});

test("an edit replaces the message and a delete clears the body", () => {
  const original = message({ sequence: 1 });
  let s = chatReducer(withConversation(), {
    type: "messageUpsert",
    message: original,
    fromEvent: true,
    myEmployeeId: ME,
  });
  const unreadAfterCreate = s.conversations[CONV].unreadCount;
  assert.equal(unreadAfterCreate, 1);
  s = chatReducer(s, {
    type: "messageUpsert",
    message: {
      ...original,
      body: "edited",
      editedAt: "2026-01-01T00:00:00Z",
      rowVersion: "66666666-6666-4666-8666-666666666666",
    },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].messages[0].body, "edited");
  assert.equal(
    s.conversations[CONV].lastMessage?.body,
    "edited",
    "the preview follows an edit of the newest message",
  );
  s = chatReducer(s, {
    type: "messageUpsert",
    message: { ...original, body: null, deletedAt: "2026-01-01T00:01:00Z" },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(s.threads[CONV].messages[0].body, null);
  assert.equal(
    s.conversations[CONV].unreadCount,
    unreadAfterCreate,
    "edits and deletes do not add unread",
  );
});

test("someone else reading updates their read position, never moves it backwards, and leaves my unread alone", () => {
  let s = withConversation({ latestSequence: 5, unreadCount: 3 });
  s = chatReducer(s, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 4,
    employeeId: BOB,
    isMe: false,
  });
  assert.equal(
    s.conversations[CONV].participants.find((p) => p.employeeId === BOB)
      ?.lastReadSequence,
    4,
  );
  s = chatReducer(s, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 2,
    employeeId: BOB,
    isMe: false,
  });
  assert.equal(
    s.conversations[CONV].participants.find((p) => p.employeeId === BOB)
      ?.lastReadSequence,
    4,
    "monotonic",
  );
  assert.equal(s.conversations[CONV].unreadCount, 3);
});

test("me reading everything clears my unread count", () => {
  const s = chatReducer(
    withConversation({ latestSequence: 5, unreadCount: 3 }),
    {
      type: "readLocal",
      conversationId: CONV,
      sequence: 5,
      employeeId: ME,
      isMe: true,
    },
  );
  assert.equal(s.conversations[CONV].unreadCount, 0);
  assert.equal(s.conversations[CONV].lastReadSequence, 5);
});

test("typing shows for a person, stops on request, and expires by itself", () => {
  const now = 1_000_000;
  let s = withConversation();
  s = chatReducer(s, {
    type: "typing",
    conversationId: CONV,
    employeeId: BOB,
    displayName: "Bob Builder",
    isTyping: true,
    now,
  });
  assert.equal(Object.keys(s.typing[CONV]).length, 1);
  s = chatReducer(s, { type: "typingPrune", now: now + TYPING_TTL_MS - 1 });
  assert.equal(
    Object.keys(s.typing[CONV]).length,
    1,
    "still typing before the TTL",
  );
  s = chatReducer(s, { type: "typingPrune", now: now + TYPING_TTL_MS + 1 });
  assert.equal(
    Object.keys(s.typing[CONV]).length,
    0,
    "dropped after the TTL even without a stop event",
  );
  s = chatReducer(s, {
    type: "typing",
    conversationId: CONV,
    employeeId: CAROL,
    displayName: "Carol",
    isTyping: true,
    now,
  });
  s = chatReducer(s, {
    type: "typing",
    conversationId: CONV,
    employeeId: CAROL,
    displayName: "Carol",
    isTyping: false,
    now,
  });
  assert.equal(Object.keys(s.typing[CONV]).length, 0);
});

test("refreshing the newest window keeps older history and the 'more history' flag", () => {
  const older = [message({ sequence: 1 }), message({ sequence: 2 })];
  const newer = [message({ sequence: 3 }), message({ sequence: 4 })];
  let s = withConversation({}, true, false);
  s = chatReducer(s, {
    type: "threadLoaded",
    conversationId: CONV,
    messages: newer,
    hasMore: true,
    replace: false,
  });
  s = chatReducer(s, {
    type: "threadOlderLoaded",
    conversationId: CONV,
    messages: older,
    hasMore: false,
  });
  assert.equal(s.threads[CONV].hasMore, false);
  const edited = {
    ...newer[1],
    body: "changed while offline",
    rowVersion: "77777777-7777-4777-8777-777777777777",
  };
  s = chatReducer(s, {
    type: "threadLoaded",
    conversationId: CONV,
    messages: [newer[0], edited, message({ sequence: 5 })],
    hasMore: true,
    replace: true,
  });
  assert.deepEqual(
    s.threads[CONV].messages.map((m) => m.sequence),
    [1, 2, 3, 4, 5],
  );
  assert.equal(
    s.threads[CONV].messages.find((m) => m.sequence === 4)?.body,
    "changed while offline",
  );
  assert.equal(
    s.threads[CONV].hasMore,
    false,
    "paging older is the only thing that changes this",
  );
});

test("losing a conversation (removed from the group) deselects it and tells the user", () => {
  const s = chatReducer(withConversation({}, true), {
    type: "conversationsLoaded",
    conversations: [],
  });
  assert.equal(s.selectedId, null);
  assert.match(s.notice ?? "", /no longer/);
});

test("mergeMessages sorts by sequence and de-duplicates by id", () => {
  const a = message({ sequence: 2 });
  const b = message({ sequence: 1 });
  assert.deepEqual(
    mergeMessages([a], [b, a]).map((m) => m.sequence),
    [1, 2],
  );
});

test("conversationRemoved drops the thread and clears the selection", () => {
  const s = chatReducer(
    {
      ...withConversation({}, true),
      conversations: {
        [CONV]: conversation(),
        [OTHER_CONV]: conversation({ id: OTHER_CONV }),
      },
    },
    {
      type: "conversationRemoved",
      conversationId: CONV,
      notice: "You left the group.",
    },
  );
  assert.equal(s.selectedId, null);
  assert.equal(s.threads[CONV], undefined);
  assert.ok(s.conversations[OTHER_CONV]);
  assert.equal(s.notice, "You left the group.");
});

test("a reaction update replaces that message's reactions only, and ignores messages that are not loaded", () => {
  const a = message({ sequence: 1 });
  const b = message({ sequence: 2 });
  let s = chatReducer(withConversation(), {
    type: "messageUpsert",
    message: a,
    fromEvent: false,
    myEmployeeId: ME,
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: b,
    fromEvent: false,
    myEmployeeId: ME,
  });
  s = chatReducer(s, {
    type: "reactionsUpdated",
    conversationId: CONV,
    messageId: a.id,
    reactions: [{ reaction: "love", count: 2, employeeIds: [BOB, CAROL] }],
  });
  assert.equal(
    s.threads[CONV].messages.find((m) => m.id === a.id)?.reactions[0].count,
    2,
  );
  assert.deepEqual(
    s.threads[CONV].messages.find((m) => m.id === b.id)?.reactions,
    [],
  );
  const unknown = chatReducer(s, {
    type: "reactionsUpdated",
    conversationId: CONV,
    messageId: "99999999-9999-4999-8999-999999999999",
    reactions: [],
  });
  assert.equal(unknown, s, "no change for a message that is not in the thread");
  s = chatReducer(s, {
    type: "reactionsUpdated",
    conversationId: CONV,
    messageId: a.id,
    reactions: [],
  });
  assert.deepEqual(
    s.threads[CONV].messages.find((m) => m.id === a.id)?.reactions,
    [],
    "clearing removes them",
  );
});

test("a live message from someone else makes a closed conversation unread", () => {
  const next = chatReducer(withConversation(), {
    type: "messageUpsert",
    message: message({ sequence: 1 }),
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.equal(next.conversations[CONV].isUnread, true);
});

test("marking as unread sets the flag without touching the read cursor or the count, and clearing it goes back", () => {
  const base = withConversation({ latestSequence: 5, lastReadSequence: 5 });
  const marked = chatReducer(base, {
    type: "unreadChanged",
    conversationId: CONV,
    isMarkedUnread: true,
  });
  const c = marked.conversations[CONV];
  assert.equal(c.isMarkedUnread, true);
  assert.equal(
    c.isUnread,
    true,
    "a badge shows for a chat with nothing new but flagged",
  );
  assert.equal(
    c.unreadCount,
    0,
    "the count is still the real number of unread messages",
  );
  assert.equal(
    c.lastReadSequence,
    5,
    "the cursor (which others see as a read receipt) is not rewound",
  );
  const cleared = chatReducer(marked, {
    type: "unreadChanged",
    conversationId: CONV,
    isMarkedUnread: false,
  });
  assert.equal(cleared.conversations[CONV].isUnread, false);
});

test("clearing the flag keeps a conversation unread while it still has unread messages", () => {
  const base = withConversation({
    latestSequence: 5,
    lastReadSequence: 3,
    unreadCount: 2,
    isUnread: true,
    isMarkedUnread: true,
  });
  const cleared = chatReducer(base, {
    type: "unreadChanged",
    conversationId: CONV,
    isMarkedUnread: false,
  });
  assert.equal(cleared.conversations[CONV].isUnread, true);
});

test("an unread push for a conversation that is not known changes nothing", () => {
  const s = withConversation();
  assert.equal(
    chatReducer(s, {
      type: "unreadChanged",
      conversationId: OTHER_CONV,
      isMarkedUnread: true,
    }),
    s,
  );
});

test("my reading dismisses the unread flag: by advancing, or by re-acknowledging the current cursor", () => {
  const flagged = withConversation({
    latestSequence: 5,
    lastReadSequence: 5,
    isMarkedUnread: true,
    isUnread: true,
  });
  const reack = chatReducer(flagged, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 5,
    employeeId: ME,
    isMe: true,
  });
  assert.equal(
    reack.conversations[CONV].isMarkedUnread,
    false,
    "opening a fully read chat clears it",
  );
  assert.equal(reack.conversations[CONV].isUnread, false);

  const behind = withConversation({
    latestSequence: 5,
    lastReadSequence: 2,
    unreadCount: 3,
    isMarkedUnread: true,
    isUnread: true,
  });
  const advanced = chatReducer(behind, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 5,
    employeeId: ME,
    isMe: true,
  });
  assert.equal(advanced.conversations[CONV].isMarkedUnread, false);
  assert.equal(advanced.conversations[CONV].isUnread, false);
});

test("a stale read acknowledgement, or someone else reading, does not dismiss my unread flag", () => {
  const flagged = withConversation({
    latestSequence: 5,
    lastReadSequence: 5,
    isMarkedUnread: true,
    isUnread: true,
  });
  const stale = chatReducer(flagged, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 3,
    employeeId: ME,
    isMe: true,
  });
  assert.equal(stale.conversations[CONV].isMarkedUnread, true);
  const other = chatReducer(flagged, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 5,
    employeeId: BOB,
    isMe: false,
  });
  assert.equal(other.conversations[CONV].isMarkedUnread, true);
});

test("starting a reply is per conversation, can be cancelled, and is dropped with the conversation", () => {
  const target = message({ sequence: 1 });
  let s = chatReducer(withConversation({}, true), {
    type: "replyStarted",
    message: target,
  });
  assert.equal(s.replyingTo[CONV]?.id, target.id);
  const other = message({ sequence: 2 });
  s = chatReducer(s, { type: "replyStarted", message: other });
  assert.equal(
    s.replyingTo[CONV]?.id,
    other.id,
    "one reply target per conversation: starting another replaces it",
  );
  const cancelled = chatReducer(s, {
    type: "replyCancelled",
    conversationId: CONV,
  });
  assert.equal(cancelled.replyingTo[CONV], undefined);
  assert.equal(
    chatReducer(cancelled, { type: "replyCancelled", conversationId: CONV }),
    cancelled,
    "cancelling nothing changes nothing",
  );
  const removed = chatReducer(s, {
    type: "conversationRemoved",
    conversationId: CONV,
  });
  assert.equal(removed.replyingTo[CONV], undefined);
});

test("a pending reply keeps its quote so the bubble can show it while sending", () => {
  const replyTo = {
    messageId: "88888888-8888-4888-8888-888888888888",
    senderEmployeeId: BOB,
    senderDisplayName: "Bob Builder",
    bodyPreview: "the original",
    hasAttachments: false,
    isDeleted: false,
    isRedacted: false,
  };
  const s = chatReducer(withConversation(), {
    type: "pendingAdded",
    conversationId: CONV,
    pending: pending({ replyTo }),
  });
  assert.equal(
    s.threads[CONV].pending[0].replyTo?.messageId,
    replyTo.messageId,
  );
});

test("presence: snapshot replaces the online set and changes add or remove one person", () => {
  let state = chatReducer(
    { ...initialChatState, status: "connected" },
    { type: "presenceSnapshot", employeeIds: [BOB] },
  );
  assert.deepEqual(state.online, { [BOB]: true });

  state = chatReducer(state, {
    type: "presenceChanged",
    employeeId: CAROL,
    isOnline: true,
  });
  assert.deepEqual(Object.keys(state.online).sort(), [BOB, CAROL].sort());

  state = chatReducer(state, {
    type: "presenceChanged",
    employeeId: BOB,
    isOnline: false,
  });
  assert.deepEqual(state.online, { [CAROL]: true });

  // No-op changes keep the same state object (no needless re-render).
  assert.equal(
    chatReducer(state, {
      type: "presenceChanged",
      employeeId: BOB,
      isOnline: false,
    }),
    state,
  );
});

test("presence: nobody is shown online while my own connection is down", () => {
  const online = chatReducer(
    { ...initialChatState, status: "connected" },
    { type: "presenceSnapshot", employeeIds: [BOB] },
  );
  const dropped = chatReducer(online, {
    type: "status",
    status: "reconnecting",
  });
  assert.deepEqual(dropped.online, {});
  assert.equal(
    chatReducer(online, { type: "status", status: "connected" }).online[BOB],
    true,
  );
});

test("pin: a live pin or unpin keeps the pinned list current, newest pin first, and a delete drops it", () => {
  const a = message({ body: "first" });
  const b = message({ body: "second" });
  let s = chatReducer(withConversation(), {
    type: "pinnedLoaded",
    conversationId: CONV,
    messages: [],
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: {
      ...a,
      pinnedAt: "2026-01-01T10:00:00Z",
      pinnedByEmployeeId: BOB,
    },
    fromEvent: true,
    myEmployeeId: ME,
  });
  s = chatReducer(s, {
    type: "messageUpsert",
    message: {
      ...b,
      pinnedAt: "2026-01-01T11:00:00Z",
      pinnedByEmployeeId: BOB,
    },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.deepEqual(
    s.pinned[CONV].map((m) => m.id),
    [b.id, a.id],
  );

  s = chatReducer(s, {
    type: "messageUpsert",
    message: { ...a, pinnedAt: null, pinnedByEmployeeId: null },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.deepEqual(
    s.pinned[CONV].map((m) => m.id),
    [b.id],
  );

  s = chatReducer(s, {
    type: "messageUpsert",
    message: {
      ...b,
      body: null,
      deletedAt: "2026-01-01T12:00:00Z",
      pinnedAt: "2026-01-01T11:00:00Z",
    },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.deepEqual(s.pinned[CONV], []);
});

test("delete for me: the message leaves the thread and pinned list, and later live updates cannot bring it back", () => {
  const original = message({
    body: "secret",
    pinnedAt: "2026-01-01T10:00:00Z",
    pinnedByEmployeeId: BOB,
  });
  let s = chatReducer(withConversation(), {
    type: "threadLoaded",
    conversationId: CONV,
    messages: [original],
    hasMore: false,
    replace: true,
  });
  s = chatReducer(s, {
    type: "pinnedLoaded",
    conversationId: CONV,
    messages: [original],
  });
  s = chatReducer(s, {
    type: "messageHidden",
    conversationId: CONV,
    messageId: original.id,
  });
  assert.deepEqual(s.threads[CONV].messages, []);
  assert.deepEqual(s.pinned[CONV], []);

  s = chatReducer(s, {
    type: "messageUpsert",
    message: { ...original, body: "edited" },
    fromEvent: true,
    myEmployeeId: ME,
  });
  assert.deepEqual(s.threads[CONV].messages, []);
});

test("delivery: a peer's delivered cursor only moves forward, and reading counts as delivered", () => {
  let s = chatReducer(withConversation({ latestSequence: 5 }), {
    type: "deliveryUpdated",
    conversationId: CONV,
    employeeId: BOB,
    sequence: 3,
  });
  assert.equal(
    s.conversations[CONV].participants.find((p) => p.employeeId === BOB)
      ?.lastDeliveredSequence,
    3,
  );
  const same = chatReducer(s, {
    type: "deliveryUpdated",
    conversationId: CONV,
    employeeId: BOB,
    sequence: 2,
  });
  assert.equal(same, s);

  s = chatReducer(s, {
    type: "readLocal",
    conversationId: CONV,
    sequence: 5,
    employeeId: BOB,
    isMe: false,
  });
  const bob = s.conversations[CONV].participants.find(
    (p) => p.employeeId === BOB,
  );
  assert.equal(bob?.lastReadSequence, 5);
  assert.equal(bob?.lastDeliveredSequence, 5);
});

test("mute: toggles my flag on the conversation and ignores unknown conversations", () => {
  let s = chatReducer(withConversation(), {
    type: "mutedChanged",
    conversationId: CONV,
    muted: true,
  });
  assert.equal(s.conversations[CONV].isMuted, true);
  s = chatReducer(s, {
    type: "mutedChanged",
    conversationId: CONV,
    muted: false,
  });
  assert.equal(s.conversations[CONV].isMuted, false);
  const untouched = withConversation();
  assert.equal(
    chatReducer(untouched, {
      type: "mutedChanged",
      conversationId: "nope",
      muted: true,
    }),
    untouched,
  );
});

test("emoji data: every group has emoji, none repeat inside a group, and the total is large", async () => {
  const { EMOJI_GROUPS, EMOJI_COUNT } = await import("./emoji-data");
  assert.ok(EMOJI_COUNT > 500, `expected a big set, got ${EMOJI_COUNT}`);
  for (const group of EMOJI_GROUPS) {
    assert.ok(group.emojis.length > 0, group.name);
    assert.equal(
      new Set(group.emojis).size,
      group.emojis.length,
      `${group.name} has duplicates`,
    );
  }
});
