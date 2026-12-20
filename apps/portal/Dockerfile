# syntax=docker/dockerfile:1.7
FROM node:22-alpine
WORKDIR /app
COPY apps/portal/package.json apps/portal/package-lock.json ./
RUN --mount=type=cache,target=/root/.npm npm ci
COPY apps/portal/ ./
RUN chown node:node /app/node_modules
USER node
EXPOSE 5500
CMD ["npm", "run", "dev"]
