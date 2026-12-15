import { randomBytes } from "node:crypto";

import { defineConfig } from "@playwright/test";

import { isDisposableDatabase } from "./e2e/database.js";

// Their own ports, so a running demo (5080 and 5173) is never touched.
const API_PORT = 5134;
const WEB_PORT = 5234;
const API_URL = `http://localhost:${API_PORT}`;
const WEB_URL = `http://localhost:${WEB_PORT}`;
const API_START_TIMEOUT_MS = 180_000; // the first run restores and builds the API

const connectionString = process.env.E2E_DATABASE_CONNECTION_STRING ?? "";
if (!isDisposableDatabase(connectionString)) {
  // The connection string holds a password, so the message does not repeat it.
  throw new Error(
    "Set E2E_DATABASE_CONNECTION_STRING to a PostgreSQL connection string whose database name ends with _e2e: every run drops that database first (see docs/HOW-TO-RUN.md).",
  );
}

export default defineConfig({
  testDir: "e2e",
  outputDir: "test-results",
  reporter: "list",
  // One database for all tests and one attempt per student and exam: one test at a time, and a
  // failure is never hidden by a second try.
  workers: 1,
  retries: 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  use: {
    baseURL: WEB_URL,
    channel: "chrome", // the installed Google Chrome
    trace: "retain-on-failure",
  },
  webServer: [
    {
      name: "API",
      // The servers start before a globalSetup would run, so the old database is dropped here. The
      // API then creates the schema and the demo data itself.
      command: [
        "dotnet tool restore",
        "dotnet build",
        "dotnet ef database drop --force --no-build",
        "dotnet run --no-build --no-launch-profile",
      ].join(" && "),
      cwd: "../backend",
      url: `${API_URL}/health/ready`,
      timeout: API_START_TIMEOUT_MS,
      env: {
        ASPNETCORE_ENVIRONMENT: "Development",
        API_PORT: String(API_PORT),
        FRONTEND_ORIGIN: WEB_URL,
        DATABASE_CONNECTION_STRING: connectionString,
        JWT_SECRET: randomBytes(48).toString("base64"),
        RateLimits__LoginPerMinute: "100", // every test signs in again from the same address
      },
    },
    {
      name: "Web",
      command: `npm run dev -- --port ${WEB_PORT}`,
      url: WEB_URL,
      env: { REACT_APP_API_URL: API_URL },
    },
  ],
});
