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

COPY --from=build /app/package.json /app/package-lock.json ./
COPY --from=build /app/node_modules ./node_modules
COPY --from=build /app/.next ./.next
COPY --from=build /app/public ./public
COPY --from=build /app/next.config.mjs ./next.config.mjs

EXPOSE 3002
USER node
CMD ["npx", "next", "start", "-p", "3002", "-H", "0.0.0.0"]
