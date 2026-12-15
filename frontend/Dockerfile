# Build stage: install the locked packages before copying the code, so that layer is reused until they change.
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . ./
# Vite writes these into the bundle at build time (see .env.example).
ARG REACT_APP_API_URL
ARG REACT_APP_ENV
RUN npm run build

# Runtime stage: only the static files, served by nginx as a non-root user on port 8080.
FROM nginxinc/nginx-unprivileged:1.30-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
