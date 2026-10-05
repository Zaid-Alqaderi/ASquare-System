# Production image — multi-stage Next.js build, runs `next start`.
# Build context: this project directory (frontend/).
#   docker build -f docker/Dockerfile \
#     --build-arg NEXT_PUBLIC_INTERNAL_API_URL=https://api.a-square.org \
#     --build-arg NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL=https://human-identity.a-square.org/login \
#     .

FROM node:20-alpine AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:20-alpine AS build
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY . .

ARG NEXT_PUBLIC_INTERNAL_API_URL=https://api.a-square.org
ARG NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL=https://human-identity.a-square.org/login
ENV NEXT_PUBLIC_INTERNAL_API_URL=$NEXT_PUBLIC_INTERNAL_API_URL
ENV NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL=$NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL
ENV NEXT_TELEMETRY_DISABLED=1

RUN npm run build

FROM node:20-alpine AS final
WORKDIR /app
ENV NODE_ENV=production
ENV NEXT_TELEMETRY_DISABLED=1
ENV PORT=3002
ENV HOSTNAME=0.0.0.0

# output: "standalone" (next.config.mjs) traces the server's actual dependency graph into
# .next/standalone, so the final image ships a pruned node_modules instead of the full tree.
# .next/static and public/ are not included in that output and must be copied in separately.
COPY --from=build /app/public ./public
COPY --from=build /app/.next/standalone ./
COPY --from=build /app/.next/static ./.next/static

EXPOSE 3002
USER node
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
	CMD wget --quiet --tries=1 --spider http://127.0.0.1:3002/api/health || exit 1
CMD ["node", "server.js"]
