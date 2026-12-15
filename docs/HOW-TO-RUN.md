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
- On first start you will see the migration being applied and the demo data being created.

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

| Role     | Email                      | Password       |
| -------- | -------------------------- | -------------- |
| Admin    | `admin@examsphere.test`    | `Admin@123`    |
| Examiner | `examiner@examsphere.test` | `Examiner@123` |
| Student  | `student1@examsphere.test` | `Student@123`  |
| Student  | `student2@examsphere.test` | `Student@123`  |

These are demo-only accounts created by `backend/Data/DbSeeder.cs` for local development.

Demo data: subjects _Computer Science_ and _Mathematics_, 8 questions, an exam that is **active now** ("C# and Web Basics
Quiz", 30 minutes) and one that **starts tomorrow** ("Mathematics Unit Test"), both assigned to both students.

## 7. Quality checks (same as CI)

```bash
# Backend: build with analyzers (0 warnings), formatting, unit tests
cd backend && dotnet build --warnaserror && dotnet format --verify-no-changes
cd ../tests/ExamSphere.Api.Tests && dotnet test

# Frontend: lint, formatting, unit tests, production build
cd ../../frontend && npm run lint && npm run format:check && npm test && npm run build
```

## 8. Postman

Import `docs/postman/ExamSphere.postman_collection.json`. The collection uses the variable `baseUrl`
(`http://localhost:5080/api`) and stores the tokens from the login requests automatically. Run the folders in order;
they include the negative cases (no token, wrong role, invalid input, starting an exam before its start or after its
end, submitting a finalized attempt). The after-the-end check signs in as `student2` and uses the ended exam from the
demo data.

## 9. Reset the demo data

```bash
cd backend
dotnet ef database drop -f
dotnet run --launch-profile http     # recreates the schema and the demo data
```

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
| `429 Too Many Requests` on login                              | More than 10 logins per minute from one IP. Wait a minute.                                                        |
| Logged out right after a user was deactivated or changed role | Expected: tokens are re-checked against the database on every request.                                            |
| `dotnet ef` not found                                         | Run `dotnet tool restore` in the repository root.                                                                 |
