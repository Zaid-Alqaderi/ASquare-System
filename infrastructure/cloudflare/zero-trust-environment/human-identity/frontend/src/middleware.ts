import { NextResponse, type NextRequest } from "next/server";
import { API_PATHS } from "@/shared/lib/api/api.config";
import { getApiBaseUrl } from "@/shared/lib/api/client/api-client.helpers";

const IDENTITY_ACCESS_COOKIE = "identity_access";
const SESSION_CHECK_TIMEOUT_MS = 3000;

// The login page may not open for a visitor who already holds a valid session: they are redirected to the app before
// anything renders. The worker decides (it asks the Host) and says where to go. Fails open when the worker cannot be
// reached; useLogin repeats the check in the browser for setups where this origin never sees the session cookie.
export async function middleware(request: NextRequest) {
  const accessToken = request.cookies.get(IDENTITY_ACCESS_COOKIE)?.value;
  if (!accessToken) {
    return NextResponse.next();
  }

  try {
    const response = await fetch(`${getApiBaseUrl()}${API_PATHS.session}`, {
      method: "GET",
      headers: {
        Accept: "application/json",
        Cookie: `${IDENTITY_ACCESS_COOKIE}=${encodeURIComponent(accessToken)}`,
      },
      cache: "no-store",
      signal: AbortSignal.timeout(SESSION_CHECK_TIMEOUT_MS),
    });
    const body = (await response.json()) as {
      result?: string;
      continueUrl?: string;
    };

    if (body.result === "AUTHENTICATED" && body.continueUrl) {
      return NextResponse.redirect(body.continueUrl);
    }
  } catch {
    // Fall through: an unverifiable session is treated as no session.
  }

  return NextResponse.next();
}

export const config = {
  // The login entry points only. Activation, password reset and forgot-password stay reachable from email links.
  matcher: ["/", "/login"],
};
