// "/" is redirected to the dashboard by next.config.mjs's redirects(),
// which runs before this page would render. Do not add a redirect() call
// here — redirecting during render (instead of at the routing layer) is
// what causes the dev-mode "'Home' cannot have a negative time stamp"
// Performance API crash.
export default function Home() {
  return null;
}
