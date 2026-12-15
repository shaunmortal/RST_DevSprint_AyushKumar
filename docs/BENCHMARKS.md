# Benchmarks

How the API behaves when a whole class takes an exam at the same moment. Every number below comes from real runs of
the load test in [`benchmarks/ExamSphere.LoadTest`](../benchmarks/ExamSphere.LoadTest) on 15 December 2026, against
the API built from this repository and a throwaway PostgreSQL database.

## Test machine

| Item       | Value                                                                                                      |
| ---------- | ---------------------------------------------------------------------------------------------------------- |
| CPU        | Apple M1, 8 cores (4 performance, 4 efficiency)                                                            |
| Memory     | 8 GB                                                                                                       |
| OS         | macOS 27.0.1 (build 26A434)                                                                                |
| .NET       | SDK 10.0.405, ASP.NET Core 10.0.16; API and load test built in Release                                     |
| PostgreSQL | 18.4, local, default settings (`max_connections` 100, `shared_buffers` 128MB, `synchronous_commit` on)     |
| Layout     | API, PostgreSQL and the load generator on the same laptop, which also ran a desktop session and other work |

The 1-minute load average at the start of the runs was between 3 and 16, so the API never had the machine to itself.
Treat the numbers as the floor of what a dedicated server does, not as its ceiling.

## Scenario

1. **Setup (not measured).** Through the public API, the demo admin creates an examiner and N students, each with a
   random password made for the run. The examiner creates a subject, 20 questions with 4 options each, and a
   published 60-minute exam that is open now and assigned to all N students.
2. **Exam session (measured).** Each student gets their own HTTP connection, opened before the clock starts, as every
   student has their own browser. Then all N students start at the same moment with **no think time**: log in, list
   their exams (the run checks the exam is there), start the attempt, save each of the 20 answers in its own request
   (as the exam page does after each click) and submit. That is 24 requests per student.
3. **Auto-submit (measured).** Every student starts an attempt in a second exam that closes 45 seconds later, saves 3
   answers and never submits. After the close, the examiner's results list is polled every 250 ms until every attempt
   has an `AutoSubmitted` result from the background service.

API settings for the runs: `Development` environment (migrations and demo data on start), connection pool of 30
(`Maximum Pool Size=30`), request logging on (one line per request, written to a file), and the login limit raised
with `RateLimits__LoginPerMinute=100000`, because every simulated student logs in from the same IP address. All other
rate limits kept their defaults; no request was refused. A 10-student warm-up run came first and is not reported.

## How to run it

```bash
# 1. The API against a throwaway database: the connection string from user secrets with another database name.
cd backend
CS=$(dotnet user-secrets list | sed -n 's/^DATABASE_CONNECTION_STRING = //p')
BENCH_CS=$(printf '%s' "$CS" | sed 's/Database=[^;]*/Database=examsphere_bench/')
export DATABASE_CONNECTION_STRING="$BENCH_CS;Maximum Pool Size=30"
unset CS BENCH_CS
dotnet build -c Release
API_PORT=5090 ASPNETCORE_ENVIRONMENT=Development RateLimits__LoginPerMinute=100000 \
  dotnet bin/Release/net10.0/ExamSphere.Api.dll > bench-api.log

# 2. In a second terminal: the load test, as the seeded demo admin. The report is Markdown on stdout.
cd benchmarks/ExamSphere.LoadTest
export LOADTEST_BASE_URL=http://localhost:5090
export LOADTEST_ADMIN_EMAIL=admin@examsphere.test
export LOADTEST_ADMIN_PASSWORD='Admin@123'
dotnet run -c Release -- --students 500

# 3. Stop the API (Ctrl+C) and drop the throwaway database.
psql -h localhost -U postgres -d postgres -c "DROP DATABASE examsphere_bench WITH (FORCE)"
```

Options: `--students` (default 50, at most 500: the most students one exam can be assigned to) and `--questions`
(default 20), or `LOADTEST_STUDENTS` and `LOADTEST_QUESTIONS`. A run takes about a minute, most of it the 45-second
wait of the auto-submit scenario. The exit code is 0 only when every student submitted and every open attempt was
auto-submitted. Never point the load test at a database with real data: it creates accounts and exams.

## Results

### Exam session

All requests of all students, from the first login to the last submit:

| Students | Requests | Errors | Wall time |  Req/s | p50 ms | p95 ms | p99 ms | Max ms |
| -------: | -------: | -----: | --------: | -----: | -----: | -----: | -----: | -----: |
|       50 |     1200 |      0 |     0.9 s | 1271.2 |   24.6 |  139.5 |  320.6 |  426.3 |
|      200 |     4800 |      0 |     4.7 s | 1013.4 |   95.3 | 1026.3 | 2083.1 | 2420.0 |
|  500 (1) |    12000 |      0 |    14.4 s |  835.2 |  355.3 | 2369.0 | 4452.2 | 5168.0 |
|  500 (2) |    12000 |      0 |    11.6 s | 1031.9 |  249.4 | 2006.6 | 4908.7 | 5450.6 |

Every student submitted in every run, and every response was `200`. Per endpoint (Req/s is over the whole session):

**50 students**

| Endpoint                                 | Requests | Errors |  Req/s | p50 ms | p95 ms | p99 ms | Max ms |
| ---------------------------------------- | -------: | -----: | -----: | -----: | -----: | -----: | -----: |
| `POST /api/auth/login`                   |       50 |      0 |   53.0 |  213.7 |  409.1 |  426.3 |  426.3 |
| `GET /api/student/exams`                 |       50 |      0 |   53.0 |   72.9 |  162.2 |  168.4 |  168.4 |
| `POST /api/student/exams/{id}/attempt`   |       50 |      0 |   53.0 |  129.9 |  176.1 |  186.2 |  186.2 |
| `PUT /api/student/attempts/{id}/answers` |     1000 |      0 | 1059.4 |   23.7 |   38.6 |   51.3 |   82.2 |
| `POST /api/student/attempts/{id}/submit` |       50 |      0 |   53.0 |   11.1 |   34.1 |   35.7 |   35.7 |

**200 students**

| Endpoint                                 | Requests | Errors | Req/s | p50 ms | p95 ms | p99 ms | Max ms |
| ---------------------------------------- | -------: | -----: | ----: | -----: | -----: | -----: | -----: |
| `POST /api/auth/login`                   |      200 |      0 |  42.2 | 1274.1 | 2303.5 | 2403.7 | 2420.0 |
| `GET /api/student/exams`                 |      200 |      0 |  42.2 | 1206.5 | 2268.6 | 2340.4 | 2361.8 |
| `POST /api/student/exams/{id}/attempt`   |      200 |      0 |  42.2 |  157.5 |  185.3 |  194.0 |  204.4 |
| `PUT /api/student/attempts/{id}/answers` |     4000 |      0 | 844.5 |   89.4 |  148.2 |  196.5 |  237.5 |
| `POST /api/student/attempts/{id}/submit` |      200 |      0 |  42.2 |  166.4 |  185.8 |  193.6 |  204.0 |

**500 students (run 2)**

| Endpoint                                 | Requests | Errors | Req/s | p50 ms | p95 ms | p99 ms | Max ms |
| ---------------------------------------- | -------: | -----: | ----: | -----: | -----: | -----: | -----: |
| `POST /api/auth/login`                   |      500 |      0 |  43.0 | 2850.2 | 5246.0 | 5405.4 | 5450.6 |
| `GET /api/student/exams`                 |      500 |      0 |  43.0 | 2683.4 | 5178.2 | 5346.6 | 5431.6 |
| `POST /api/student/exams/{id}/attempt`   |      500 |      0 |  43.0 |  363.0 |  395.7 |  471.1 |  496.5 |
| `PUT /api/student/attempts/{id}/answers` |    10000 |      0 | 860.0 |  241.1 |  443.2 |  465.4 |  563.8 |
| `POST /api/student/attempts/{id}/submit` |      500 |      0 |  43.0 |  368.2 |  440.6 |  456.8 |  470.9 |

Run 1 at 500 students had the same shape with slower attempt starts: login p50 2405 ms, exam list p50 3099 ms,
attempt start p50 1378 ms, answer save p50 340 ms and p95 592 ms, submit p50 393 ms.

### Auto-submit after the exam closes

| Students | Open at the close | Auto-submitted | First result after the close | All results after the close |
| -------: | ----------------: | -------------: | ---------------------------: | --------------------------: |
|       50 |                50 |             50 |                        4.6 s |                       5.1 s |
|      200 |               200 |            200 |                        2.8 s |                       3.3 s |
|  500 (1) |               500 |            500 |                        3.9 s |                       4.7 s |
|  500 (2) |               500 |            500 |                        2.0 s |                       3.1 s |

### Where the CPU went

CPU time used during the whole of the 500-student run 2 (67 seconds including setup and the auto-submit wait):

| Process                       | CPU seconds |
| ----------------------------- | ----------: |
| API                           |        85.5 |
| PostgreSQL (all backends)     |        14.3 |
| Load generator (`dotnet run`) |         7.8 |

### How repeatable the numbers are

- An earlier 200-student run on the same build took 3.5 s instead of 4.7 s (p95 666 ms instead of 1026 ms); the
  4.7-second run started at a load average of 15.6.
- The two 500-student runs above differ by about 20% in wall time and by almost 4x in the attempt start p50.
- One more 500-student run with a pool of 60 connections instead of 30 was slower, not faster: 20.1 s wall time,
  login p50 4442 ms, answer save p95 1731 ms, no errors, and all attempts auto-submitted within 2.7 s.

So read single values as rough (differences under about 30% are noise here) and look at the trends.

## Reading the results

- **Nothing failed.** Up to 500 students at once, with zero think time, every request succeeded, every student
  submitted, and every abandoned attempt was graded within about 5 seconds of the close.
- **Login is the bottleneck, on purpose.** Passwords are hashed with PBKDF2 (ASP.NET Core Identity's
  `PasswordHasher`, 100,000 iterations of HMAC-SHA512), which is built to cost CPU. Creating an account, which hashes
  once, takes 60 to 75 ms (p50) at 8 in parallel. 500 logins in the same second therefore queue for the 8 cores,
  which PostgreSQL and the load generator share: login p50 2.4 to 2.9 s and max 5.0 to 5.5 s, so about 90 to 100
  logins per second on this laptop. The API used 85 CPU seconds in run 2, most of it for about 1,000 hashes (500
  accounts in the setup, 500 logins).
- **The exam list is slow only because it waits behind the logins.** It took 73 ms at p50 with 50 students. At 500,
  each student asks for it right after logging in, while other students are still being hashed.
- **After login the API is cheap.** Starting an attempt, 20 answer saves and the submit are short database
  transactions: at 500 students the answer saves ran at 700 to 860 per second with p95 under 0.6 s. Every request also
  reads the user's row, so a deactivated account is rejected at once; that is one small query per request.
- **A bigger connection pool did not help.** With 60 connections instead of 30 the run was slower, not faster.
  Together with the CPU split above, that points at CPU, shared by the API, PostgreSQL and the load generator, as the
  limit on this machine, not database connections.
- **Auto-submit keeps up.** The service looks for expired attempts every 5 seconds and grades them in batches of 100.
  The wait after the close is up to one timer period plus about one second to grade 500 attempts.
- **This is a worst case.** Real students think. 500 students answering 20 questions in 60 minutes send about 10,000
  answer saves an hour, about 3 per second, while the API handled 800 to 1,300 requests per second here. Students also
  log in over several minutes before the start, and the exam page sends answers given in quick succession together
  (it waits 0.8 s after the last click).

## What would change in production

- **Separate machines.** Run the API and PostgreSQL on their own servers. Login throughput grows with API cores, and
  the API is stateless (JWT), so more instances can run behind a load balancer. The rate limits are kept in each
  instance's memory, so with several instances each limit applies per instance.
- **Size the pools together.** Every instance has its own connection pool, and all of them must fit in PostgreSQL's
  `max_connections`. With several instances, put PgBouncer in front of PostgreSQL.
- **Keep the password hashing.** Faster logins from fewer PBKDF2 iterations would make stolen hashes easier to crack.
  Spread the logins instead: let students sign in a few minutes before the exam starts.
- **Raise the login limit for a school network.** The default of 10 logins per minute per IP address is too low for a
  lab where every student shares one public address; raise `RateLimits:LoginPerMinute` for that deployment.
- **Keep the listen queue large.** The first 200-student attempt opened every connection in the same millisecond
  from one machine, and some connections were reset while connecting (`SocketException`: invalid argument). That fits
  an overflowing listen queue, which macOS caps at 128 (`kern.ipc.somaxconn`). With each student's connection opened
  before the clock starts the error did not come back, so the load test now does that. On Linux the limit defaults to
  4096, and a reverse proxy normally holds the browsers' connections, but a self-hosted server should check it.
- **Cache the per-request user check if the database becomes the limit.** A few seconds of caching would remove one
  query per request at the cost of a deactivated account staying signed in for those seconds. It is not needed at
  these numbers.
