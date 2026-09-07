export const UNDERLINE_BUTTON_CLASS = {
  wrapper: "group inline-flex flex-col items-center justify-center",
  label:
    "inline-flex items-center justify-center gap-2 bg-transparent px-5 py-2.5 cursor-pointer transition-all duration-200 hover:-translate-y-0.5 active:translate-y-0 active:scale-[0.98] focus-visible:outline-none",
  labelDisabled: "disabled:pointer-events-none disabled:opacity-60",
  underline:
    "h-0.5 w-2 bg-current transition-all duration-300 ease-out group-hover:w-full group-focus-within:w-full",
} as const;
