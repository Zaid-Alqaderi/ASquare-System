/**
 * The emoji the composer and the reaction picker offer, grouped like every chat app does. Each list is written as one
 * space-separated string and split once, which keeps this file readable. Only long-established emoji are included, so
 * they render on every current system without showing empty boxes.
 */
const list = (emojis: string) => emojis.split(/\s+/).filter(Boolean);

export interface EmojiGroup {
  name: string;
  /** Shown on the tab that jumps to the group. */
  icon: string;
  emojis: readonly string[];
}

export const EMOJI_GROUPS: readonly EmojiGroup[] = [
  {
    name: "Smileys",
    icon: "😀",
    emojis: list(`
      😀 😃 😄 😁 😆 😅 🤣 😂 🙂 🙃 😉 😊 😇 🥰 😍 🤩 😘 😗 😚 😙 🥲 😋 😛 😜 🤪 😝 🤑 🤗 🤭 🤫 🤔 🤐
      🤨 😐 😑 😶 😏 😒 🙄 😬 🤥 😌 😔 😪 🤤 😴 😷 🤒 🤕 🤢 🤮 🤧 🥵 🥶 🥴 😵 🤯 🤠 🥳 😎 🤓 🧐
      😕 😟 🙁 ☹️ 😮 😯 😲 😳 🥺 😦 😧 😨 😰 😥 😢 😭 😱 😖 😣 😞 😓 😩 😫 🥱 😤 😡 😠 🤬 😈 👿
      💀 ☠️ 💩 🤡 👹 👺 👻 👽 👾 🤖 😺 😸 😹 😻 😼 😽 🙀 😿 😾
    `),
  },
  {
    name: "Gestures & people",
    icon: "👍",
    emojis: list(`
      👍 👎 👌 🤌 🤏 ✌️ 🤞 🤟 🤘 🤙 👈 👉 👆 🖕 👇 ☝️ 👋 🤚 🖐️ ✋ 🖖 👏 🙌 👐 🤲 🤝 🙏 ✍️ 💅 🤳
      💪 🦾 🦵 🦶 👂 👃 🧠 🫀 🫁 🦷 👀 👁️ 👅 👄 🙋 🙆 🙅 🤦 🤷 🙇 💁 🙎 🙍 💆 💇 🚶 🏃 💃 🕺 👯
      👶 🧒 👦 👧 🧑 👨 👩 🧓 👴 👵 👮 🕵️ 💂 👷 🤴 👸 🧙 🧚 🧛 🧜 🧝 🦸 🦹 🎅 🤶 👼 🤰 🤱
    `),
  },
  {
    name: "Hearts & symbols",
    icon: "❤️",
    emojis: list(`
      ❤️ 🧡 💛 💚 💙 💜 🖤 🤍 🤎 💔 ❣️ 💕 💞 💓 💗 💖 💘 💝 💟 ☮️ ✝️ ☪️ 🕉️ ☸️ ✡️ ☯️ ♾️
      ✅ ☑️ ✔️ ❌ ❎ ➕ ➖ ➗ ✖️ ❓ ❔ ❕ ❗ ‼️ ⁉️ 💯 🔥 ✨ ⭐ 🌟 💫 ⚡ 💥 💢 💦 💨 🕳️ 💤 💬 💭 🗯️
      ⚠️ 🚫 ⛔ 🔞 ♻️ 🔱 ⚜️ 🔰 ✳️ ❇️ ➰ ➿ 〽️ ©️ ®️ ™️ 🆗 🆒 🆕 🆓 🆙 🔝 🔜 🔚 🔙 🔛
    `),
  },
  {
    name: "Animals & nature",
    icon: "🐶",
    emojis: list(`
      🐶 🐱 🐭 🐹 🐰 🦊 🐻 🐼 🐨 🐯 🦁 🐮 🐷 🐸 🐵 🙈 🙉 🙊 🐔 🐧 🐦 🐤 🦆 🦅 🦉 🦇 🐺 🐗 🐴 🦄
      🐝 🐛 🦋 🐌 🐞 🐜 🕷️ 🦂 🐢 🐍 🦎 🐙 🦑 🦐 🦀 🐡 🐠 🐟 🐬 🐳 🐋 🦈 🐊 🐅 🐆 🦓 🦍 🐘 🦒 🐪
      🌵 🎄 🌲 🌳 🌴 🌱 🌿 ☘️ 🍀 🍁 🍂 🍃 🌺 🌻 🌹 🌷 🌼 🌸 💐 🍄 🌾 🌍 🌙 ☀️ ⛅ ☁️ 🌧️ ⛈️ ❄️ 🌈 🌊
    `),
  },
  {
    name: "Food & drink",
    icon: "🍕",
    emojis: list(`
      🍏 🍎 🍐 🍊 🍋 🍌 🍉 🍇 🍓 🫐 🍈 🍒 🍑 🥭 🍍 🥥 🥝 🍅 🥑 🍆 🥔 🥕 🌽 🌶️ 🥒 🥬 🥦 🧄 🧅 🍞
      🥐 🥖 🥨 🧀 🥚 🍳 🥞 🧇 🥓 🥩 🍗 🍖 🌭 🍔 🍟 🍕 🥪 🌮 🌯 🥗 🍝 🍜 🍲 🍛 🍣 🍱 🥟 🍤 🍙 🍚
      🍦 🍧 🍨 🍩 🍪 🎂 🍰 🧁 🍫 🍬 🍭 🍮 🍯 ☕ 🍵 🥤 🧃 🍺 🍻 🥂 🍷 🥃 🍸 🍹 🍾 🧊 🥄 🍴 🍽️
    `),
  },
  {
    name: "Activities",
    icon: "⚽",
    emojis: list(`
      ⚽ 🏀 🏈 ⚾ 🥎 🎾 🏐 🏉 🎱 🏓 🏸 🥅 🏒 🏏 ⛳ 🏹 🎣 🥊 🥋 ⛸️ 🎿 🏂 🏋️ 🤸 ⛹️ 🏊 🚴 🧘 🏆 🥇
      🥈 🥉 🏅 🎖️ 🎗️ 🎫 🎟️ 🎪 🎭 🎨 🎬 🎤 🎧 🎼 🎹 🥁 🎷 🎺 🎸 🎻 🎲 🎯 🎳 🎮 🕹️ 🧩 ♟️ 🎉 🎊 🎈
    `),
  },
  {
    name: "Travel & places",
    icon: "✈️",
    emojis: list(`
      🚗 🚕 🚙 🚌 🚎 🏎️ 🚓 🚑 🚒 🚚 🚛 🚜 🛵 🏍️ 🚲 🛴 🚂 🚆 🚇 🚊 ✈️ 🛫 🛬 🚀 🛸 🚁 ⛵ 🚤 🛳️ ⚓
      🚦 🚧 ⛽ 🗺️ 🗽 🗼 🏰 🏯 🎡 🎢 🏖️ 🏝️ 🏔️ ⛰️ 🌋 🏕️ ⛺ 🏠 🏡 🏢 🏬 🏥 🏦 🏨 🏪 🏫 ⛪ 🕌 🕍
    `),
  },
  {
    name: "Objects",
    icon: "💡",
    emojis: list(`
      ⌚ 📱 📲 💻 ⌨️ 🖥️ 🖨️ 🖱️ 💽 💾 💿 📷 📸 📹 🎥 📞 ☎️ 📺 📻 🎙️ ⏰ ⏳ ⌛ 📡 🔋 🔌 💡 🔦 🕯️
      💵 💴 💶 💷 💰 💳 🧾 💎 ⚖️ 🔧 🔨 🛠️ ⚙️ 🔩 🧰 🧲 🔬 🔭 💊 💉 🩺 🩹 🔒 🔓 🔑 🗝️ 🚪 🛏️ 🛋️ 🚽
      📁 📂 🗂️ 📅 📆 📇 📈 📉 📊 📋 📌 📍 📎 🖇️ 📏 📐 ✂️ 🗃️ 🗄️ 🗑️ 📝 ✏️ 🖊️ 🖋️ 📓 📔 📒 📚 📖 🔖 📦 📫 📬 📮
      🎁 🛍️ 🛒 🔔 🔕 📢 📣 🎀 🧸 🪄 🔮 🧿 ⚰️
    `),
  },
  {
    name: "Flags",
    icon: "🏁",
    emojis: list(`
      🏁 🚩 🎌 🏴 🏳️ 🏳️‍🌈 🇯🇴 🇸🇦 🇦🇪 🇪🇬 🇶🇦 🇰🇼 🇧🇭 🇴🇲 🇱🇧 🇮🇶 🇵🇸 🇲🇦 🇹🇳 🇩🇿 🇹🇷 🇺🇸 🇬🇧 🇪🇺 🇫🇷 🇩🇪 🇪🇸 🇮🇹 🇨🇦 🇧🇷
      🇮🇳 🇵🇰 🇨🇳 🇯🇵 🇰🇷 🇷🇺 🇺🇦 🇦🇺
    `),
  },
];

/** How many emoji there are in total (used by tests and the picker's footer). */
export const EMOJI_COUNT = EMOJI_GROUPS.reduce(
  (sum, group) => sum + group.emojis.length,
  0,
);
