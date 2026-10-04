import { normalizeChatReaction } from "../../../shared/lib/api/types/chat.types";

/**
 * A reaction is any single emoji. Older servers and clients used six names instead; they are still understood (and shown
 * as their emoji), so an old reaction and the same emoji chosen today count as one.
 */
export const normalizeReaction = normalizeChatReaction;

/** The reactions offered first, before "more". The tooltip says what each one is. */
export const QUICK_REACTIONS: readonly { emoji: string; label: string }[] = [
  { emoji: "👍", label: "Like" },
  { emoji: "❤️", label: "Love" },
  { emoji: "😂", label: "Haha" },
  { emoji: "😮", label: "Wow" },
  { emoji: "😢", label: "Sad" },
  { emoji: "🙏", label: "Thanks" },
  { emoji: "🔥", label: "Fire" },
];

export const reactionEmoji = normalizeReaction;
export const reactionLabel = (reaction: string) => {
  const emoji = normalizeReaction(reaction);
  return QUICK_REACTIONS.find((r) => r.emoji === emoji)?.label ?? emoji;
};

/**
 * Stickers are sent as an ordinary text message whose whole body is `[[sticker:<id>]]`; the chat renders it as a large
 * sticker instead of a bubble. (No schema change: an unknown id just shows as text.)
 */
export const STICKERS: readonly { id: string; glyph: string; label: string }[] =
  [
    { id: "party", glyph: "🎉", label: "Party" },
    { id: "celebrate", glyph: "🥳", label: "Celebrate" },
    { id: "thumbsup", glyph: "👍", label: "Thumbs up" },
    { id: "heart", glyph: "❤️", label: "Heart" },
    { id: "laugh", glyph: "🤣", label: "Laughing" },
    { id: "cool", glyph: "😎", label: "Cool" },
    { id: "thinking", glyph: "🤔", label: "Thinking" },
    { id: "clap", glyph: "👏", label: "Applause" },
    { id: "fire", glyph: "🔥", label: "Fire" },
    { id: "hundred", glyph: "💯", label: "Hundred" },
    { id: "rocket", glyph: "🚀", label: "Rocket" },
    { id: "coffee", glyph: "☕", label: "Coffee" },
    { id: "cake", glyph: "🎂", label: "Cake" },
    { id: "sleepy", glyph: "😴", label: "Sleepy" },
    { id: "cry", glyph: "😭", label: "Crying" },
    { id: "facepalm", glyph: "🤦", label: "Facepalm" },
    { id: "ok", glyph: "👌", label: "OK" },
    { id: "wave", glyph: "👋", label: "Wave" },
    { id: "pray", glyph: "🙏", label: "Thank you" },
    { id: "eyes", glyph: "👀", label: "Eyes" },
    { id: "muscle", glyph: "💪", label: "Strong" },
    { id: "sparkles", glyph: "✨", label: "Sparkles" },
    { id: "trophy", glyph: "🏆", label: "Trophy" },
    { id: "bulb", glyph: "💡", label: "Idea" },
  ];

const STICKER_PATTERN = /^\[\[sticker:([a-z0-9-]{1,32})\]\]$/;

export const stickerBody = (id: string) => `[[sticker:${id}]]`;

/** The sticker a message body stands for, or null when it is ordinary text (or an id this client does not know). */
export function parseSticker(body: string | null | undefined) {
  const match = body ? STICKER_PATTERN.exec(body.trim()) : null;
  return match ? (STICKERS.find((s) => s.id === match[1]) ?? null) : null;
}

export { EMOJI_GROUPS, EMOJI_COUNT, type EmojiGroup } from "./emoji-data";
