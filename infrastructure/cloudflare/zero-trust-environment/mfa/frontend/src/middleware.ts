import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

export function middleware(request: NextRequest) {
  console.log("mfa frontend request", {
    method: request.method,
    href: request.nextUrl.href,
    origin: request.headers.get("origin"),
    accept: request.headers.get("accept"),
    hasAuthorization: request.headers.has("authorization"),
  });
  return NextResponse.next();
}
