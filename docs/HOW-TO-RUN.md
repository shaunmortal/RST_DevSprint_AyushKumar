# How to Run

## 1. Prerequisites

| Tool       | Version                        | Check              |
| ---------- | ------------------------------ | ------------------ |
| .NET SDK   | 10.0 (pinned in `global.json`) | `dotnet --version` |
| PostgreSQL | 14 or newer (tested on 18)     | `psql --version`   |
| Node.js    | 20 or newer (tested on 24+)    | `node --version`   |
| npm        | 10 or newer                    | `npm --version`    |
| Git        | any recent version             | `git --version`    |

Optional: Postman (API collection), pgAdmin (database browser).

## 2. Get the code

```bash
git clone https://github.com/shaunmortal/RST_DevSprint_AyushKumar.git
cd RST_DevSprint_AyushKumar
```

## 3. Database

Only a running PostgreSQL server and a user that can create databases are needed. **The API creates the `examsphere`
database, applies the EF Core migrations and inserts demo data on its first start** (Development environment).

To create the database yourself instead (optional):

```bash
psql -U postgres -c "CREATE DATABASE examsphere;"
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

| Variable                     | Required | Example / notes                                                                                    |
| ---------------------------- | -------- | -------------------------------------------------------------------------------------------------- |
| `DATABASE_CONNECTION_STRING` | Yes      | `Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<your-postgres-password>` |
| `JWT_SECRET`                 | Yes      | At least 32 random characters, e.g. the output of `openssl rand -base64 48`                        |
| `API_PORT`                   | No       | Default `5080`                                                                                     |
| `FRONTEND_ORIGIN`            | No       | Default `http://localhost:5173` (CORS)                                                             |
| `RateLimits__LoginPerMinute` | No       | Default `10` logins per IP; the other limits: [Rate limits](API-DOCUMENTATION.md#rate-limits)      |

Real environment variables always win over the `.env` file. Instead of a `.env` file you can also use .NET user secrets:

```bash
cd backend
dotnet user-secrets set DATABASE_CONNECTION_STRING "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<your-postgres-password>"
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
- On first start you will see the migration being applied and the demo data being created.

## 6. Configure and run the frontend

```bash
cd frontend
cp .env.example .env          # REACT_APP_API_URL=http://localhost:5080, REACT_APP_ENV=development
npm ci
npm run dev
```

Open `http://localhost:5173` and log in with a demo account:

| Role     | Email                      | Password       |
| -------- | -------------------------- | -------------- |
| Admin    | `admin@examsphere.test`    | `Admin@123`    |
| Examiner | `examiner@examsphere.test` | `Examiner@123` |
| Student  | `student1@examsphere.test` | `Student@123`  |
| Student  | `student2@examsphere.test` | `Student@123`  |

These are demo-only accounts created by `backend/Data/DbSeeder.cs` for local development.

Demo data: subjects _Computer Science_ and _Mathematics_, 15 questions and four exams, all assigned to both students:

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
cd ../tests/ExamSphere.Api.Tests && dotnet test
cd ../../benchmarks/ExamSphere.LoadTest && dotnet build --warnaserror && dotnet format --verify-no-changes

# Frontend: lint, formatting, unit tests, production build
cd ../../frontend && npm run lint && npm run format:check && npm test && npm run build
```

### Integration tests

`tests/ExamSphere.Api.Tests/Integration` runs the real API in memory against PostgreSQL and calls it over HTTP. The
tests need a PostgreSQL server and a user that can create databases, given in `TEST_DATABASE_CONNECTION_STRING` (the
database name in it does not matter). Without that variable they are reported as skipped and only the unit tests run.

```bash
export TEST_DATABASE_CONNECTION_STRING="Host=localhost;Port=5432;Username=postgres;Password=<your-postgres-password>"
# or reuse the connection string saved in user secrets (step 4), without printing it:
export TEST_DATABASE_CONNECTION_STRING="$(cd backend && dotnet user-secrets list | sed -n 's/^DATABASE_CONNECTION_STRING = //p')"

cd tests/ExamSphere.Api.Tests && dotnet test
```

Each run creates a new database named `examsphere_it_<random>`, applies the migrations, seeds the demo users and drops
the database when the run ends. Your `examsphere` database is never used. A test clock replaces the server clock, so
the timed scenarios (an exam open from 10:00 to 11:00) run in seconds; the auto-submit test waits for one tick of the
5-second background service. CI runs the same tests against a `postgres:18` service container.

## 8. Postman

Import `docs/postman/ExamSphere.postman_collection.json`. The collection uses the variables `baseUrl`
(`http://localhost:5080/api`) and `healthUrl` (`http://localhost:5080/health`) and stores the tokens from the login
requests automatically. Run the folders in order; they include the negative cases (no token, wrong role, invalid input,
starting an exam outside its window, submitting a finalized attempt).

## 9. Reset the demo data

```bash
cd backend
dotnet ef database drop -f
dotnet run --launch-profile http     # recreates the schema and the demo data
```

## 10. Load test (optional)

`benchmarks/ExamSphere.LoadTest` runs a whole exam for many students at once and prints latency tables. It creates
accounts and exams, so run it only against a throwaway database: the setup, the exact commands and the measured results
are in [BENCHMARKS.md](BENCHMARKS.md).

## Troubleshooting

| Problem                                                       | Fix                                                                                                               |
| ------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| `DATABASE_CONNECTION_STRING is not set` on start              | Create `backend/.env` (step 4) or set the user secret.                                                            |
| `JWT_SECRET must be set and at least 32 characters long`      | Use a longer secret, e.g. `openssl rand -base64 48`.                                                              |
| `password authentication failed for user "postgres"`          | Wrong password in the connection string. Test it with `psql -U postgres -h localhost`.                            |
| `Connection refused` on port 5432                             | PostgreSQL is not running. Start the service (pgAdmin, `brew services start postgresql`, or the Windows service). |
| Address already in use on 5000                                | macOS AirPlay Receiver uses port 5000; the API uses 5080 by default. Change `API_PORT` if 5080 is also taken.     |
| Browser shows "Cannot reach the server"                       | Start the API and check `REACT_APP_API_URL` in `frontend/.env`; restart `npm run dev` after changing it.          |
| CORS error in the browser console                             | `FRONTEND_ORIGIN` must match the address of the React app exactly (scheme, host and port).                        |
| `429 Too Many Requests` on login                              | More than 10 logins per minute from one IP. Wait a minute, or raise `RateLimits__LoginPerMinute`.                 |
| Logged out right after a user was deactivated or changed role | Expected: tokens are re-checked against the database on every request.                                            |
| `dotnet ef` not found                                         | Run `dotnet tool restore` in the repository root.                                                                 |
| "Face check unavailable" on a camera exam                     | Allow `storage.googleapis.com`: the face and phone models could not download. The exam still works.               |
| Integration tests are reported as skipped                     | Set `TEST_DATABASE_CONNECTION_STRING` (step 7, Integration tests).                                                |
| An `examsphere_it_...` database was left behind               | A test run was stopped before its cleanup. Drop it, e.g. `dropdb -h localhost -U postgres <name>`.                |
| A user reports an error                                       | Search the API log for the `traceId` from the error body: that line shows the path, status code and user id.      |
