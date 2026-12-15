# How to Run

## 1. Prerequisites

| Tool       | Version                                             | Check              |
| ---------- | --------------------------------------------------- | ------------------ |
| .NET SDK   | 10.0, any version (tested on 10.0.100 and 10.0.405) | `dotnet --version` |
| PostgreSQL | 14 or newer (tested on 14.25 and 18.4)              | `psql --version`   |
| Node.js    | 22.22 or newer (tested on 22.24, 24 and 26)         | `node --version`   |
| npm        | 10 or newer                                         | `npm --version`    |
| Git        | any recent version                                  | `git --version`    |

Optional: Postman (API collection), pgAdmin (database browser), Google Chrome (end-to-end tests). Download links are in
the [README](../README.md#prerequisites-and-versions).

The commands are for the terminal on macOS or Linux, or Git Bash on Windows. `psql` is often not found on Windows although
PostgreSQL is installed; that is fine, because the app does not use it.

To only try the app, Docker is enough and none of the tools above are needed: see
[11. Run with Docker](#11-run-with-docker).

## 2. Get the code

```bash
git clone https://github.com/shaunmortal/RST_DevSprint_AyushKumar.git
cd RST_DevSprint_AyushKumar
```

If Git says `Repository not found`, sign in with a GitHub account that has access to the repository, or use
**Code > Download ZIP** on GitHub.

## 3. Database

Only a running PostgreSQL server and a user that can create databases are needed. **The API creates the `invigilo`
database, applies the EF Core migrations and inserts demo data on its first start** (Development environment).

To create the database yourself instead (optional):

```bash
psql -U postgres -c "CREATE DATABASE invigilo;"
```

To apply migrations manually (optional):

```bash
dotnet tool restore                       # installs the pinned dotnet-ef tool
cd backend
dotnet ef database update
```

## 4. Configure the backend

Copy the template and fill in your own values (the file is git-ignored):

```bash
cp backend/.env.example backend/.env
```

| Variable                     | Required | Example / notes                                                                                  |
| ---------------------------- | -------- | ------------------------------------------------------------------------------------------------ |
| `DATABASE_CONNECTION_STRING` | Yes      | `Host=localhost;Port=5432;Database=invigilo;Username=postgres;Password=<your-postgres-password>` |
| `JWT_SECRET`                 | Yes      | At least 32 random characters, e.g. the output of `openssl rand -base64 48`                      |
| `API_PORT`                   | No       | Default `5080`                                                                                   |
| `FRONTEND_ORIGIN`            | No       | Default `http://localhost:5173` (CORS)                                                           |
| `ANTHROPIC_API_KEY`          | No       | Turns on the optional AI webcam review (see the README); leave it empty to keep it off           |
| `RecordingRetention__Days`   | No       | Default `30`: days after an exam until its webcam recordings are deleted; `0` keeps them         |
| `RateLimits__LoginPerMinute` | No       | Default `10` logins per IP; the other limits: [Rate limits](API-DOCUMENTATION.md#rate-limits)    |

Real environment variables always win over the `.env` file. Instead of a `.env` file you can also use .NET user secrets:

```bash
cd backend
dotnet user-secrets set DATABASE_CONNECTION_STRING "Host=localhost;Port=5432;Database=invigilo;Username=postgres;Password=<your-postgres-password>"
dotnet user-secrets set JWT_SECRET "$(openssl rand -base64 48)"
```

## 5. Run the backend

```bash
cd backend
dotnet run --launch-profile http
```

- API: `http://localhost:5080/api`
- Swagger UI: `http://localhost:5080/swagger`
- Health: `http://localhost:5080/health/ready` returns `"status": "Healthy"` once the database is reachable
  (`/health/live` only checks that the process runs).
- On the first start you will see the migrations being applied and the demo data being created. One red `fail` line about
  the database `invigilo` before that is normal: the API looks for the database and then creates it.
- It is ready when the terminal shows `Now listening on: http://localhost:5080`. Leave this terminal open.

## 6. Configure and run the frontend

```bash
cd frontend
cp .env.example .env          # REACT_APP_API_URL=http://localhost:5080, REACT_APP_ENV=development
npm ci
npm run dev
```

| Variable              | Required | Example / notes                                                                                                  |
| --------------------- | -------- | ---------------------------------------------------------------------------------------------------------------- |
| `REACT_APP_API_URL`   | No       | Default `http://localhost:5080` (no trailing slash)                                                              |
| `REACT_APP_ENV`       | No       | `development` shows the demo-account buttons on the login page                                                   |
| `REACT_APP_TIME_ZONE` | No       | IANA name such as `Asia/Kolkata`; times are shown and entered in this zone. Empty or invalid: the browser's zone |

Vite reads these when `npm run dev` or `npm run build` starts, so restart it after a change.

Open `http://localhost:5173` and log in with a demo account:

| Role     | Email                    | Password       |
| -------- | ------------------------ | -------------- |
| Admin    | `admin@invigilo.test`    | `Admin@123`    |
| Examiner | `examiner@invigilo.test` | `Examiner@123` |
| Student  | `student1@invigilo.test` | `Student@123`  |
| Student  | `student2@invigilo.test` | `Student@123`  |

These are demo-only accounts created by `backend/Data/DbSeeder.cs` for local development.

Demo data: the student group _BCA Semester 5_ with both students, subjects _Computer Science_ and _Mathematics_, 15
questions and four exams, all assigned to both students:

| Exam                      | State                                   | What it shows                                                                                                                         |
| ------------------------- | --------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| C# and Web Basics Quiz    | Active now, 30 minutes, **no webcam**   | The whole student flow on any laptop, even one without a camera                                                                       |
| Aptitude Quiz with Webcam | Active now, 15 minutes, webcam required | Camera recording, and the clips in the examiner's live monitor                                                                        |
| Mathematics Unit Test     | Starts tomorrow                         | A student cannot start before the scheduled time (`403`)                                                                              |
| Data Structures Mock Test | Ended an hour ago, results published    | `student1` was auto-submitted at the deadline and scored 5/10 (passed); `student2` never started, and starting now is refused (`403`) |

The demo data is written only into an empty database (no users yet), so restarting the API never duplicates it. Exam
times are set from the moment of that first start (the active exams stay open for 7 days); to get fresh times, see
[Reset the demo data](#9-reset-the-demo-data).

## 7. Quality checks (same as CI)

```bash
# Backend: build with analyzers (0 warnings), formatting, unit and integration tests
cd backend && dotnet build --warnaserror && dotnet format --verify-no-changes
cd ../tests/Invigilo.Api.Tests && dotnet test
cd ../../benchmarks/Invigilo.LoadTest && dotnet build --warnaserror && dotnet format --verify-no-changes

# Frontend: lint, formatting, unit tests, production build
cd ../../frontend && npm run lint && npm run format:check && npm test && npm run build
```

### Integration tests

`tests/Invigilo.Api.Tests/Integration` runs the real API in memory against PostgreSQL and calls it over HTTP. The
tests need a PostgreSQL server and a user that can create databases, given in `TEST_DATABASE_CONNECTION_STRING` (the
database name in it does not matter). Without that variable they are reported as skipped and only the unit tests run.

```bash
export TEST_DATABASE_CONNECTION_STRING='Host=localhost;Port=5432;Username=postgres;Password=<your-postgres-password>'
# or reuse the connection string saved in user secrets (step 4), without printing it:
export TEST_DATABASE_CONNECTION_STRING="$(cd backend && dotnet user-secrets list | sed -n 's/^DATABASE_CONNECTION_STRING = //p')"

cd tests/Invigilo.Api.Tests && dotnet test
```

Each run creates a new database named `invigilo_it_<random>`, applies the migrations, seeds the demo users and drops
the database when the run ends. Your `invigilo` database is never used. A test clock replaces the server clock, so
the timed scenarios (an exam open from 10:00 to 11:00) run in seconds; the auto-submit test waits for one tick of the
5-second background service. CI runs the same tests against a `postgres:18` service container.

### End-to-end tests

`frontend/e2e` uses the whole app in the installed Google Chrome with Playwright: sign-in and page access, a quiz from
the first answer to the published marks, an answer given while offline, the activity an examiner sees, and a new exam
that reaches its student. These tests run on your computer, not in CI.

The run starts its own API on port 5134 and its own web app on port 5234; it does not use the ports or the database of
steps 5 and 6. It needs PostgreSQL, the packages of step 6 (`npm ci`) and a connection string in
`E2E_DATABASE_CONNECTION_STRING`. **Every run first drops that database**, then the API creates it again with the demo
data. To protect your data, the run refuses to start unless the database name ends with `_e2e`.

Stop the API of step 5 first if it runs from the same folder: the run builds the API again into the same output folder,
and Windows cannot replace files that are in use.

```bash
export E2E_DATABASE_CONNECTION_STRING='Host=localhost;Port=5432;Database=invigilo_e2e;Username=postgres;Password=<your-postgres-password>'
# or reuse the connection string saved in user secrets (step 4) with another database name, without printing it:
export E2E_DATABASE_CONNECTION_STRING="$(cd backend && dotnet user-secrets list | sed -n 's/^DATABASE_CONNECTION_STRING = //p' | sed -E 's/Database=[^;]*/Database=invigilo_e2e/')"

cd frontend
npm run test:e2e                    # every test, without a visible browser window
npm run test:e2e -- exam.spec.js    # one file
```

The tests run one at a time and are never retried. For a failed test, `npx playwright show-trace <path>` opens the
recorded steps; the output names the file, in the git-ignored `frontend/test-results`. If the API does not start, for
example because of a build error, `DEBUG=pw:webserver npm run test:e2e` shows its output. The database stays after a
run; remove it with `dropdb -h localhost -U postgres invigilo_e2e`.

## 8. Postman

Import `docs/postman/Invigilo.postman_collection.json`. The collection uses the variables `baseUrl`
(`http://localhost:5080/api`) and `healthUrl` (`http://localhost:5080/health`) and stores the tokens from the login
requests automatically. Run the folders in order; they include the negative cases (no token, wrong role, invalid input,
starting an exam before its start or after its end, submitting a finalized attempt). The after-the-end check signs in
as `student2` and uses the ended exam from the demo data.

## 9. Reset the demo data

```bash
cd backend
dotnet ef database drop -f
dotnet run --launch-profile http     # recreates the schema and the demo data
```

## 10. Load test (optional)

`benchmarks/Invigilo.LoadTest` runs a whole exam for many students at once and prints latency tables. It creates
accounts and exams, so run it only against a throwaway database: the setup, the exact commands and the measured results
are in [BENCHMARKS.md](BENCHMARKS.md).

## 11. Run with Docker

A **local demo setup, not a production deployment**: one command builds and starts PostgreSQL 18, the API and the web
app. Only Docker with Compose v2 is needed (Docker Desktop, or Colima on macOS), and it must be running: `docker info`
shows no error. In the repository root:

```bash
printf 'POSTGRES_PASSWORD=%s\nJWT_SECRET=%s\n' "$(openssl rand -hex 24)" "$(openssl rand -hex 24)" > .env
docker compose up --build --wait
```

The first line writes two random secrets to `.env` in the repository root, which is git-ignored. On Windows, run it in
Git Bash, or use this line in PowerShell instead:

```powershell
"POSTGRES_PASSWORD=$((New-Guid).ToString('N'))", "JWT_SECRET=$((New-Guid).ToString('N'))" | Set-Content .env
```

`docker-compose.yml` has no
default for either value: Compose stops with `required variable ... is missing a value` until both are set.

| Service    | Address                 | Image                                                                                     |
| ---------- | ----------------------- | ----------------------------------------------------------------------------------------- |
| `web`      | `http://localhost:3000` | `frontend/Dockerfile`: the Vite build served by unprivileged nginx, with an SPA fallback  |
| `api`      | `http://localhost:8080` | `backend/Dockerfile`: ASP.NET Core runtime, non-root `app` user; Swagger UI at `/swagger` |
| `postgres` | not published           | `postgres:18-alpine`; the data lives in the `invigilo_postgres-data` volume               |

- `--wait` returns once everything is up: Compose starts the API after `pg_isready` succeeds and the web app after the
  API's `GET /health/ready` returns `200`. The API image's own `HEALTHCHECK` probes `/health/live`.
- The API runs with `ASPNETCORE_ENVIRONMENT=Development`, so on its first start it applies the migrations and creates
  the demo accounts from section 6, and it serves Swagger UI. The login page lists the demo accounts.
- Both ports are bound to `127.0.0.1`, so other computers on the network cannot reach the demo. If 8080 or 3000 is
  taken, set `DOCKER_API_PORT` or `DOCKER_WEB_PORT` in `.env` and run `docker compose up --build --wait` again (the
  web image has the API address built in).
- The optional [AI webcam review](../README.md#ai-webcam-review-optional) is off unless `.env` also has
  `ANTHROPIC_API_KEY=<your key>`: Compose passes it to the API container and leaves it empty otherwise.
- Postman: set `baseUrl` to `http://localhost:8080/api` and `healthUrl` to `http://localhost:8080/health`.

```bash
docker compose ps                                           # status and health of the three containers
docker compose logs -f api                                  # API log, one line per request
docker compose exec postgres psql -U postgres invigilo    # SQL shell
docker compose down                                         # stop and remove the containers; the data stays
docker compose down -v                                      # also delete the database: fresh demo data next time
```

When the API container starts, ASP.NET Core logs two `DataProtection` warnings about keys that are not persisted
outside the container. They are expected: the API signs its JWTs with `JWT_SECRET` and sets no cookies, so nothing
depends on those keys.

## Troubleshooting

| Problem                                                                                 | Fix                                                                                                                                              |
| --------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------ |
| `DATABASE_CONNECTION_STRING is not set` on start                                        | Create `backend/.env` (step 4) or set the user secret.                                                                                           |
| `JWT_SECRET must be set and at least 32 characters long`                                | Use a longer secret, e.g. `openssl rand -base64 48`.                                                                                             |
| `role "postgres" does not exist`                                                        | Set `Username=` in the connection string to your PostgreSQL user (Homebrew: your macOS account name).                                            |
| `password authentication failed for user "postgres"`                                    | Wrong password in the connection string. Test it with `psql -U postgres -h localhost`.                                                           |
| `Format of the initialization string does not conform`                                  | The password contains `;` or starts with a quote. Put it in single quotes in the connection string: `Password='my;password'`.                    |
| `Connection refused` on port 5432                                                       | PostgreSQL is not running. Start the service (pgAdmin, `brew services start postgresql`, or the Windows service).                                |
| `A compatible .NET SDK was not found`                                                   | Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Other versions can stay installed.                                 |
| `Repository not found` on `git clone`                                                   | The repository is private: sign in to GitHub with an account that has access to it.                                                              |
| `npm.ps1 cannot be loaded because running scripts is disabled`                          | Windows PowerShell: type `npm.cmd` instead of `npm`, or use Git Bash.                                                                            |
| `Port 5173 is already in use`                                                           | Another project's web server is running. Stop it, then run `npm run dev` again: the API accepts only this address.                               |
| `Failed to bind to address http://127.0.0.1:5080`                                       | Another program uses the port. Stop it, or set another `API_PORT` in `backend/.env` and the same port in `REACT_APP_API_URL` in `frontend/.env`. |
| Address already in use on 5000                                                          | macOS AirPlay Receiver uses port 5000; the API uses 5080 by default. Change `API_PORT` if 5080 is also taken.                                    |
| Browser shows "Cannot reach the server"                                                 | Start the API and check `REACT_APP_API_URL` in `frontend/.env`; restart `npm run dev` after changing it.                                         |
| CORS error in the browser console                                                       | `FRONTEND_ORIGIN` must match the address of the React app exactly (scheme, host and port).                                                       |
| `429 Too Many Requests` on login                                                        | More than 10 logins per minute from one IP. Wait a minute, or raise `RateLimits__LoginPerMinute`.                                                |
| Logged out right after a deactivation or new role or password                           | Expected: tokens are re-checked against the database on every request.                                                                           |
| `dotnet ef` not found                                                                   | Run `dotnet tool restore` in the repository root.                                                                                                |
| `ANTHROPIC_API_KEY is not set` on start                                                 | Set `ANTHROPIC_API_KEY` in `backend/.env`, or remove the `AiProctoring__Enabled` setting.                                                        |
| `The Anthropic API rejected the API key` in the log                                     | Check `ANTHROPIC_API_KEY`, then restart the API: the AI review pauses until a restart. Exams are not affected.                                   |
| "Face check unavailable" on a camera exam                                               | Allow `storage.googleapis.com`: the face and phone models could not download. The exam still works.                                              |
| System check: camera or microphone "permission denied"                                  | Allow both for the site (the icon left of the address bar, or the browser's site settings), then reload the page.                                |
| macOS: the browser is never allowed the camera or microphone                            | System Settings > Privacy & Security > Camera (and Microphone): turn the browser on, then restart the browser.                                   |
| System check: no camera or no microphone found                                          | Connect the device, or choose it in the browser's site settings. A camera exam cannot start without both.                                        |
| System check: the camera or microphone is in use                                        | Close other apps or tabs that use it (video calls, a second exam tab), then reload the page.                                                     |
| Camera and microphone never start on another computer                                   | Browsers allow them only on `https://` or `http://localhost`: serve the app over HTTPS.                                                          |
| Integration tests are reported as skipped                                               | Set `TEST_DATABASE_CONNECTION_STRING` (step 7, Integration tests).                                                                               |
| An `invigilo_it_...` database was left behind                                           | A test run was stopped before its cleanup. Drop it, e.g. `dropdb -h localhost -U postgres <name>`.                                               |
| A user reports an error                                                                 | Search the API log for the `traceId` from the error body: that line shows the path, status code and user id.                                     |
| Docker: `required variable ... is missing a value`                                      | Create `.env` in the repository root with both secrets (section 11).                                                                             |
| Docker: `Cannot connect to the Docker daemon`, or the pipe `docker_engine` is not found | Docker is not running. Start Docker Desktop (or `colima start`) and wait until it is ready.                                                      |
| Docker: `unexpected character ... in variable name`                                     | PowerShell's `>` saved `.env` as UTF-16. Delete the file and use the PowerShell line of section 11.                                              |
| Docker: `dependency failed to start`                                                    | `docker compose logs api` shows why the API stopped, e.g. a `JWT_SECRET` shorter than 32 characters.                                             |
| Docker: `password authentication failed` in the API log                                 | The volume keeps the first password: run `docker compose down -v` (deletes the data) and start again.                                            |
| Docker: `port is already allocated` or `Ports are not available`                        | Set `DOCKER_API_PORT` or `DOCKER_WEB_PORT` in `.env`, then run `docker compose up --build --wait`.                                               |
| Docker: the web app cannot reach the API                                                | Open `http://localhost:3000`, not `127.0.0.1`: the API allows only that origin (CORS).                                                           |
