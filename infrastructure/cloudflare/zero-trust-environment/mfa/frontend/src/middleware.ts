import { NextResponse, type NextRequest } from "next/server";
import {
  INTERNAL_API_URL,
  MAIN_FRONTEND_URL,
  SESSION_ME_PATH,
} from "@/features/mfa/config";

const IDENTITY_ACCESS_COOKIE = "identity_access";
const SESSION_CHECK_TIMEOUT_MS = 3000;

// No MFA page (challenge, enrollment, home) may open for a visitor who already holds a valid session: they are
// redirected to the app before anything renders. Fails open when the Host cannot be reached; SessionGate repeats the
// check in the browser for setups where this origin never sees the session cookie.
export async function middleware(request: NextRequest) {
  const accessToken = request.cookies.get(IDENTITY_ACCESS_COOKIE)?.value;
  if (!accessToken) {
    return NextResponse.next();
  }

  try {
    const response = await fetch(
      `${INTERNAL_API_URL.replace(/\/$/, "")}${SESSION_ME_PATH}`,
      {
        method: "GET",
        headers: {
          Accept: "application/json",
          Cookie: `${IDENTITY_ACCESS_COOKIE}=${encodeURIComponent(accessToken)}`,
        },
        cache: "no-store",
        signal: AbortSignal.timeout(SESSION_CHECK_TIMEOUT_MS),
      },
    );

    if (response.status === 200) {
      return NextResponse.redirect(MAIN_FRONTEND_URL);
    }
  } catch {
    // Fall through: an unverifiable session is treated as no session.
  }

  return NextResponse.next();
}

export const config = {
  // Pages only: skip Next internals and static files.
  matcher: ["/((?!_next/|api/|.*\\..*).*)"],
};
