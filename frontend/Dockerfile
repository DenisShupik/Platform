FROM node:26.13.1-bookworm-slim AS base
WORKDIR /app

FROM base AS pnpm
ENV PNPM_HOME=/pnpm
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN npm install --global "$(node -p 'require("./package.json").packageManager')"

FROM pnpm AS prod-deps
RUN --mount=type=cache,id=pnpm,target=/pnpm/store pnpm install --prod --frozen-lockfile --ignore-scripts

FROM pnpm AS build
ENV PUBLIC_KEYCLOAK_URL=https://forum-node.ru/auth
ENV PUBLIC_KEYCLOAK_REALM=forum
ENV PUBLIC_KEYCLOAK_CLIENT_ID=forum-user
ENV PUBLIC_AVATAR_URL=https://forum-node.ru/files/avatars
ENV PUBLIC_CSR_API_URL=https://forum-node.ru
ENV PUBLIC_APP_NAME=FORUM
COPY . .
RUN --mount=type=cache,id=pnpm,target=/pnpm/store pnpm install --frozen-lockfile
RUN pnpm run build

FROM base AS runtime
ENV NODE_ENV=production
ENV PUBLIC_SSR_API_URL=http://api-gateway:8000
COPY --from=pnpm /app/package.json ./
COPY --from=prod-deps /app/node_modules ./node_modules
COPY --from=build /app/build ./build

CMD ["node", "build"]
