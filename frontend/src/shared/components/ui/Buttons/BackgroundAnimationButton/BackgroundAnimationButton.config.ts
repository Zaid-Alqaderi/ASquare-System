export const FILL_ORIGIN_CLASS = {
  "top-left": "origin-top-left -top-3 -left-2 right-0 bottom-0",
  "top-right": "origin-top-right -top-3 -right-2 left-0 bottom-0",
  "bottom-left": "origin-bottom-left -bottom-3 -left-2 top-0 right-0",
  "bottom-right": "origin-bottom-right -bottom-3 -right-2 top-0 left-0",
  top: "origin-top -top-3 inset-x-0 bottom-0",
  bottom: "origin-bottom -bottom-3 inset-x-0 top-0",
  left: "origin-left -left-2 inset-y-0 right-0",
  right: "origin-right -right-2 inset-y-0 left-0",
  center: "origin-center inset-0",
} as const;

export type FillOrigin = keyof typeof FILL_ORIGIN_CLASS;

export const BACKGROUND_ANIMATION_BUTTON_CLASS = {
  root: "group relative isolate inline-flex items-center justify-center overflow-hidden transition-[transform,color] duration-300 ease-out hover:-translate-y-0.5 focus-visible:-translate-y-0.5 active:translate-y-0 active:scale-[0.98] motion-reduce:transition-none motion-reduce:hover:translate-y-0 motion-reduce:focus-visible:translate-y-0 motion-reduce:active:scale-100",
  surface: "pointer-events-none absolute inset-0 z-0 rounded-[inherit]",
  fill: "pointer-events-none absolute z-px scale-0 rounded-full transition-transform duration-450 ease-in-out group-hover:scale-120 group-focus-visible:scale-100 motion-reduce:transition-none motion-reduce:group-hover:scale-100 motion-reduce:group-focus-visible:scale-100",
  content:
    "relative z-10 inline-flex items-center justify-center gap-[inherit] transition-transform duration-300 ease-out group-hover:scale-[1.02] group-focus-visible:scale-[1.02] motion-reduce:transition-none motion-reduce:group-hover:scale-100 motion-reduce:group-focus-visible:scale-100",
} as const;
