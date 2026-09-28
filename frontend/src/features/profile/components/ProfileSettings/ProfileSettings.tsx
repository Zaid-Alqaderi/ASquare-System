"use client";

import { Panel } from "@/shared/components/ui";
import { useThemeStore } from "@/shared/stores/theme.store";
import { PROFILE_CONTENT } from "../../content";

interface ProfileSettingsProps {
  name: string;
}

function Row({
  title,
  hint,
  children,
}: {
  title: string;
  hint: string;
  children: React.ReactNode;
}) {
  return (
    <div className="flex items-center justify-between gap-4 px-5 py-3.5">
      <div className="min-w-0">
        <p className="text-sm font-medium">{title}</p>
        <p className="mt-0.5 text-xs text-muted">{hint}</p>
      </div>
      {children}
    </div>
  );
}

function Switch({
  checked,
  onChange,
  label,
  disabled,
}: {
  checked: boolean;
  onChange?: () => void;
  label: string;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={onChange}
      className={`relative h-6 w-11 shrink-0 rounded-full transition-colors duration-200 disabled:cursor-not-allowed disabled:opacity-50 ${
        checked ? "bg-asquare-primary" : "bg-asquare-input"
      }`}
    >
      <span
        aria-hidden
        className={`absolute left-0.5 top-0.5 size-5 rounded-full bg-white shadow transition-transform duration-200 ${
          checked ? "translate-x-5" : ""
        }`}
      />
    </button>
  );
}

export default function ProfileSettings({ name }: ProfileSettingsProps) {
  const { account, appearance, notifications } = PROFILE_CONTENT.settings;
  const theme = useThemeStore((state) => state.theme);
  const hydrated = useThemeStore((state) => state.hydrated);
  const toggleTheme = useThemeStore((state) => state.toggleTheme);

  return (
    <div className="space-y-6">
      <Panel title={account.title}>
        <div className="divide-y divide-asquare-border border-t border-asquare-border">
          <Row title={account.name} hint={account.nameHint}>
            <span className="truncate text-sm font-semibold">{name}</span>
          </Row>
        </div>
      </Panel>

      <Panel title={appearance.title}>
        <div className="border-t border-asquare-border">
          <Row title={appearance.theme} hint={appearance.themeHint}>
            <Switch
              checked={theme === "dark"}
              onChange={toggleTheme}
              label={appearance.theme}
              disabled={!hydrated}
            />
          </Row>
        </div>
      </Panel>

      <Panel title={notifications.title}>
        <div className="border-t border-asquare-border">
          {/* Deliberately inert: there is no mute mechanism on the backend yet, so this must not look like it works. */}
          <Row title={notifications.chats} hint={notifications.chatsHint}>
            <Switch checked={false} label={notifications.chats} disabled />
          </Row>
        </div>
      </Panel>
    </div>
  );
}
