# Production image — builds the Vinext/Cloudflare Worker bundle and deploys it.
#
# This project ships to Cloudflare Workers (vinext), not a long-running
# container: production traffic is served by Cloudflare's edge, not this
# image. This Dockerfile exists so the build + `wrangler deploy` step can run
# reproducibly (e.g. in CI/CD), matching the deploy command already used
# (`npm run deploy:vinext`) rather than introducing a new deployment path.
#
# Build context: this project directory (human-identity/frontend).
# Runtime secrets (never baked in): CLOUDFLARE_API_TOKEN, CLOUDFLARE_ACCOUNT_ID.
#   docker run --rm -e CLOUDFLARE_API_TOKEN=... -e CLOUDFLARE_ACCOUNT_ID=... <image>

FROM node:22-bookworm AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build:vinext

FROM node:22-bookworm AS final
WORKDIR /app
ENV NODE_ENV=production \
    NEXT_TELEMETRY_DISABLED=1 \
    npm_config_update_notifier=false

COPY --from=build /app /app
RUN chown -R node:node /app

USER node
ENTRYPOINT ["npm", "run", "deploy:vinext"]
