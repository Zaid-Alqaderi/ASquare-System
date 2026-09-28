import assert from "node:assert/strict";
import { test } from "node:test";
import {
  parseChatConversation,
  parseChatMessage,
  parseUnreadChanged,
} from "./chat.parse";

const CONV = "11111111-1111-4111-8111-111111111111";
const ME = "00000000-0000-4000-8000-00000000000a";
const BOB = "00000000-0000-4000-8000-00000000000b";
const ORIGINAL = "33333333-3333-4333-8333-333333333333";

const message = (over: Record<string, unknown> = {}) => ({
  id: "44444444-4444-4444-8444-444444444444",
  conversationId: CONV,
  sequence: 7,
  sender: { employeeId: ME, isValid: true },
  senderDisplayName: "Me",
  body: "a reply",
  createdAt: "2026-09-26T10:00:00Z",
  editedAt: null,
  deletedAt: null,
  rowVersion: "55555555-5555-4555-8555-555555555555",
  attachmentIds: [],
  attachments: [],
  reactions: [],
  ...over,
});

const conversation = (over: Record<string, unknown> = {}) => ({
  id: CONV,
  type: "Group",
  title: "Team",
  membershipRole: "Member",
  lastReadSequence: 4,
  latestSequence: 7,
  unreadCount: 3,
  lastMessage: null,
  participants: [],
  isArchived: false,
  ...over,
});

test("a message that is not a reply has no quote, including from a server without reply support", () => {
  assert.equal(parseChatMessage(message()).replyTo, null);
  assert.equal(parseChatMessage(message({ replyTo: null })).replyTo, null);
});

test("a reply carries its resolved quote", () => {
  const parsed = parseChatMessage(
    message({
      replyTo: {
        messageId: ORIGINAL,
        sender: { employeeId: BOB, isValid: true },
        senderDisplayName: "Bob",
        bodyPreview: "the original",
        hasAttachments: true,
        isDeleted: false,
      },
    }),
  );
  assert.deepEqual(parsed.replyTo, {
    messageId: ORIGINAL,
    senderEmployeeId: BOB,
    senderDisplayName: "Bob",
    bodyPreview: "the original",
    hasAttachments: true,
    isDeleted: false,
    isRedacted: false,
  });
});

test("a deleted original has no body, and a redacted stub has no sender at all", () => {
  const deleted = parseChatMessage(
    message({
      replyTo: {
        messageId: ORIGINAL,
        sender: { employeeId: BOB },
        senderDisplayName: "Bob",
        bodyPreview: null,
        hasAttachments: false,
        isDeleted: true,
      },
    }),
  ).replyTo;
  assert.equal(deleted?.isDeleted, true);
  assert.equal(deleted?.bodyPreview, null);

  const stub = parseChatMessage(
    message({
      replyTo: {
        messageId: ORIGINAL,
        sender: null,
        senderDisplayName: null,
        bodyPreview: null,
        hasAttachments: false,
        isDeleted: false,
        isRedacted: true,
      },
    }),
  ).replyTo;
  assert.equal(stub?.isRedacted, true);
  assert.equal(stub?.senderEmployeeId, null);
  assert.equal(stub?.senderDisplayName, null);
});

test("a quote without a message id is rejected rather than shown half-parsed", () => {
  assert.throws(() =>
    parseChatMessage(message({ replyTo: { sender: null, isRedacted: true } })),
  );
});

test("the conversation unread flags are read as sent", () => {
  const parsed = parseChatConversation(
    conversation({ unreadCount: 0, isMarkedUnread: true, isUnread: true }),
  );
  assert.equal(parsed.isMarkedUnread, true);
  assert.equal(parsed.isUnread, true);
  assert.equal(parsed.unreadCount, 0);
});

test("a server without the flags reads as not flagged, and unread follows the message count", () => {
  const some = parseChatConversation(conversation({ unreadCount: 3 }));
  assert.equal(some.isMarkedUnread, false);
  assert.equal(some.isUnread, true);
  const none = parseChatConversation(conversation({ unreadCount: 0 }));
  assert.equal(none.isUnread, false);
});

test("the chatUnread push parses, and a malformed one is rejected", () => {
  assert.deepEqual(
    parseUnreadChanged({
      conversationId: CONV,
      employeeId: ME,
      isMarkedUnread: true,
      occurredAt: "2026-09-26T10:00:00Z",
    }),
    {
      conversationId: CONV,
      employeeId: ME,
      isMarkedUnread: true,
    },
  );
  assert.throws(() =>
    parseUnreadChanged({ conversationId: CONV, employeeId: ME }),
  );
});

test("pin fields: absent means not pinned, present is parsed", () => {
  const plain = parseChatMessage(message());
  assert.equal(plain.pinnedAt, null);
  assert.equal(plain.pinnedByEmployeeId, null);

  const pinned = parseChatMessage(
    message({ pinnedAt: "2026-09-26T11:00:00Z", pinnedByEmployeeId: ME }),
  );
  assert.equal(pinned.pinnedAt, "2026-09-26T11:00:00Z");
  assert.equal(pinned.pinnedByEmployeeId, ME);
});

test("conversation settings are additive: absent means none, present is parsed", () => {
  const plain = parseChatConversation(conversation());
  assert.equal(plain.description, null);
  assert.equal(plain.pictureUpdatedAt, null);
  assert.equal(plain.isMuted, false);
  assert.ok(
    plain.participants.every(
      (p) => p.nickname === null && p.lastDeliveredSequence === 0,
    ),
  );

  const rich = parseChatConversation(
    conversation({
      description: "Ship it.",
      pictureUpdatedAt: "2026-09-26T10:00:00Z",
      isMuted: true,
      participants: [
        {
          employeeId: ME,
          displayName: "Me",
          membershipRole: "Owner",
          lastReadSequence: 1,
          lastDeliveredSequence: 4,
          nickname: "Abd",
        },
      ],
    }),
  );
  assert.equal(rich.description, "Ship it.");
  assert.equal(rich.pictureUpdatedAt, "2026-09-26T10:00:00Z");
  assert.equal(rich.isMuted, true);
  assert.equal(rich.participants[0].nickname, "Abd");
  assert.equal(rich.participants[0].lastDeliveredSequence, 4);
});

test("reactions: old names become emoji and merge with the same emoji; any emoji is accepted", () => {
  const parsed = parseChatMessage(
    message({
      reactions: [
        { reaction: "like", count: 1, employeeIds: [ME] },
        { reaction: "👍", count: 2, employeeIds: [ME, BOB] },
        { reaction: "🔥", count: 1, employeeIds: [BOB] },
        { reaction: "👨‍👩‍👧‍👦", count: 1, employeeIds: [ME] },
      ],
    }),
  );
  assert.deepEqual(
    parsed.reactions.map((r) => [r.reaction, r.count]),
    [
      ["👍", 2],
      ["🔥", 1],
      ["👨‍👩‍👧‍👦", 1],
    ],
  );
});

test("participants: a deactivated account is flagged, and the flag defaults to false", () => {
  const parsed = parseChatConversation(
    conversation({
      participants: [
        {
          employeeId: ME,
          displayName: "Me",
          membershipRole: "Owner",
          lastReadSequence: 0,
        },
      ],
    }),
  );
  assert.deepEqual(
    parsed.participants.map((p) => p.isDeactivated),
    [false, true],
  );
});

test("mentionedEmployeeIds: absent means none, present is parsed", () => {
  const plain = parseChatMessage(message());
  assert.deepEqual(plain.mentionedEmployeeIds, []);

  const mentioned = parseChatMessage(
    message({ mentionedEmployeeIds: [ME, BOB] }),
  );
  assert.deepEqual(mentioned.mentionedEmployeeIds, [ME, BOB]);
});
