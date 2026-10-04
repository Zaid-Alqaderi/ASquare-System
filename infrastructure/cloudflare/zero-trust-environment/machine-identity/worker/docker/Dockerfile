# Production image — deploys this Worker to Cloudflare via `wrangler deploy`.
#
# This Worker ships to Cloudflare's edge, not a long-running container;
# production traffic is served by Cloudflare, not this image. This Dockerfile
# exists so the deploy step can run reproducibly (e.g. in CI/CD), matching the
# deploy command already used (`npm run deploy`) rather than introducing a new
# deployment path.
#
# Build context: this project directory (machine-identity/worker).
# Runtime secrets (never baked in): CLOUDFLARE_API_TOKEN, CLOUDFLARE_ACCOUNT_ID.
# This Worker's WORKER_SECRET_KEY is set beforehand via `wrangler secret put`,
# not through this image.
#   docker run --rm -e CLOUDFLARE_API_TOKEN=... -e CLOUDFLARE_ACCOUNT_ID=... <image>

FROM node:22-bookworm
WORKDIR /app

ENV NODE_ENV=production \
    npm_config_update_notifier=false

# wrangler is listed under devDependencies but is the deploy tool here, not a
# dev server — a full `npm ci` is required so it is present at runtime.
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN chown -R node:node /app

USER node
ENTRYPOINT ["npx", "wrangler", "deploy"]
