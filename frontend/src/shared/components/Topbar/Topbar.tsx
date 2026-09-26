"use client";

import { MdMenu } from "react-icons/md";
import { AccountMenu } from "./AccountMenu";
import { DarkThemeButton } from "./DarkThemeButton";
import { NotificationButton } from "./NotificationButton";
import type { SearchItem } from "@/shared/types";
import { SearchBar } from "./SearchBar";

interface TopbarProps {
  onClick: () => void;
  searchCatalog: SearchItem[];
}

export function Topbar({ onClick, searchCatalog }: TopbarProps) {
  return (
    <header className="sticky top-0 z-20 border-b border-asquare-border bg-asquare-surface-elevated/90 shadow-card backdrop-blur-xl">
      <div
        aria-hidden
        className="h-0.5 w-full bg-linear-to-r from-asquare-primary-800 via-asquare-accent to-asquare-primary-300"
      />
      <div className="flex h-16 items-center gap-3 px-4 md:gap-4 md:px-6 lg:px-8">
        <button
          type="button"
          onClick={onClick}
          className={`relative inline-flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-xl border border-asquare-border bg-asquare-muted text-muted transition-colors duration-200 hover:border-asquare-border-strong hover:bg-asquare-input hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring disabled:cursor-wait disabled:opacity-60 md:hidden`}
          aria-label="Open navigation"
        >
          <MdMenu className="size-5" aria-hidden />
        </button>

        <SearchBar catalog={searchCatalog} />

        <div className="ml-auto flex items-center gap-2">
          <DarkThemeButton />
          <NotificationButton />
          <div className="mx-1 hidden h-6 w-px bg-asquare-border sm:block" />
          <AccountMenu />
        </div>
      </div>
    </header>
  );
}
