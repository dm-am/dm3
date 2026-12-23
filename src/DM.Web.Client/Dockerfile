# Build stage
#
# Bun installs the packages and runs Vite. The image under it is Node's, so that the switch in
# bunfig.toml can put Vite back on Node with nothing changed here. The binary comes from Bun's
# own image, the alpine one, since the build image is alpine as well.
#
# Both at the exact patch, not the major: a floating tag builds the image with tools
# nobody chose. Whoever raises one raises package.json and the workflows with it, and
# FrontendToolchainShould holds them equal.
FROM oven/bun:1.5.0-alpine AS bun

FROM node:24.22.2-alpine AS build

COPY --from=bun /usr/local/bin/bun /usr/local/bin/bun

WORKDIR /app

# Copy package files
COPY package.json bun.lock bunfig.toml ./

# Install dependencies
RUN bun ci

# Copy source
COPY . .

# The API host is empty by default so the SPA calls relative URLs and nginx
# routes them; a deployment that serves the API from another origin overrides it.
ARG VITE_API_HOST=""
ENV VITE_API_HOST=$VITE_API_HOST
# build-only, not build: "build" runs the type check first, and the type check
# reads tsconfig.e2e.json, whose include is e2e/** - a directory .dockerignore
# keeps out of the context. Inside the image that config matches nothing and
# tsc stops with TS18003, so every build of this image failed. The type check
# belongs to the frontend CI job, which publish-frontend waits on, so no
# published image can carry code that never passed it. The deployment smoke
# builds this image without that gate: it declares no needs at all.
RUN bun run build-only

# Production stage
FROM nginx:1.30-alpine

# Copy built files
COPY --from=build /app/dist /usr/share/nginx/html

# Copy nginx config
COPY nginx.conf /etc/nginx/conf.d/default.conf

# Where nginx serves /assets/ from. Compose mounts the shared volume here; without one the
# directory is the container's own and the hook fills it at start, so the site works alike.
RUN mkdir -p /var/lib/dm-front/assets

# The stock entrypoint runs it before nginx and stops the start when it fails. --chmod
# because a Windows checkout carries no exec bit, and the entrypoint skips a script without one.
COPY --chmod=0755 publish-assets.sh /docker-entrypoint.d/40-publish-assets.sh

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]

# Last, because it changes every commit and would invalidate every layer below it. Unset it
# is empty.
ARG SOURCE_REVISION
LABEL org.opencontainers.image.revision="${SOURCE_REVISION}"
