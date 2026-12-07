# Field Event Management System

Home assignment for a Level D software developer / team lead position.
The full requirements are in [docs/assignment.md](docs/assignment.md) (Hebrew), transcribed from the original [docs/assignment.docx](docs/assignment.docx).

Status: the end-to-end flow is implemented and tested (source → Agent → server → dispatcher screen in real time). The rest of the design is in the [architecture document](docs/architecture.md), with interfaces, stubs and `501` endpoints where the code stops.

## Stack

- Backend and Agent: .NET (ASP.NET Core, Worker Service)
- Frontend: Angular
- Database: SQL Server, run locally in Docker

## How to run

Requirements: Docker Desktop, the .NET 10 SDK and Node.js 22.

1. Copy the secrets template and set every value (`.env` is ignored by git):

   ```bash
   cp .env.example .env
   ```

2. Start SQL Server (Docker), the API (`http://localhost:5063`) and the Agent (`http://localhost:5080`):

   ```bash
   scripts/run-dev.sh
   ```

3. In a second terminal, start the Angular client and open <http://localhost:4200>. Sign in as `dispatcher` with `DISPATCHER_PASSWORD` from `.env`.

   ```bash
   cd client && npm install && npm start
   ```

4. In a third terminal, send a signed event as a field source would. It appears on the dispatcher's screen without a reload; click it to see its history.

   ```bash
   scripts/send-event.sh "Pump pressure low" High
   ```

   To see the outbox at work, stop the API, send an event (the Agent still answers `202`), then start the API again: the event arrives on its own.

Tests:

```bash
dotnet test
```

```bash
cd client && npx ng test --watch=false
```

The integration tests start their own SQL Server with Testcontainers. If Docker's socket is not at `/var/run/docker.sock` (Docker Desktop on macOS without the default socket), set `DOCKER_HOST=unix://$HOME/.docker/run/docker.sock` first.

## Decisions

A short log of the project decisions. The full reasoning, with the alternatives considered and rejected, is in [docs/architecture.md](docs/architecture.md).

| Date | Decision | Reasoning |
| --- | --- | --- |
| 2026-12-07 | Repository name: `field-event-management` | Descriptive English name that matches the system name in the assignment. |
| 2026-12-07 | Repository is **private** on GitHub | The assignment is the company's hiring test; publishing it would expose the test and the solution to future candidates. Reviewers will be added as collaborators, or the repo made public at submission if asked. |
| 2026-12-07 | Original .docx kept in `docs/`, with a Markdown transcription | The .docx is the source of truth; Markdown can be diffed, searched and linked to. English filenames avoid Hebrew filename issues. |
| 2026-12-07 | Documentation in English, with Hebrew summaries | English as is standard for code; Hebrew summaries for the Hebrew-speaking reviewers. Full reasoning lives in the architecture document, and this table links to it. |
| 2026-12-07 | Server and Agent in **.NET** | [Architecture 10.1](docs/architecture.md#101-net-for-the-server-and-the-agent) |
| 2026-12-07 | Agent: Worker Service with a local **outbox**, forwarding over **HTTPS REST** behind `IEventForwarder` | [Architecture 4.4](docs/architecture.md#44-why-this-design) |
| 2026-12-07 | Sources use **one uniform JSON format** through `ISourceAdapter` | [Architecture 10.3](docs/architecture.md#103-one-uniform-source-format-with-an-adapter-interface) |
| 2026-12-07 | Sources authenticate with an **HMAC-SHA256 signature** | [Architecture 10.4](docs/architecture.md#104-hmac-for-source-authentication) |
| 2026-12-07 | Users authenticate against the server (**ASP.NET Core Identity**) with a short **JWT** and a refresh token | [Architecture 10.5](docs/architecture.md#105-the-server-as-identity-provider-with-a-short-jwt-and-a-refresh-token) |
| 2026-12-07 | Notifications: **SignalR** when connected, **Web Push** when not, email escalation in the future | [Architecture 10.6](docs/architecture.md#106-signalr-and-web-push-with-escalation-later) |
| 2026-12-07 | Nine event states, two-step closing, transitions coded in the Domain layer | [Architecture 5](docs/architecture.md#5-event-state-machine) |
| 2026-12-07 | Configurable claim policy, set by the dispatcher in a settings table | [Architecture 5.4](docs/architecture.md#54-claiming-unassigned-events) |
| 2026-12-07 | Data model, time-ordered GUIDs, duplicates stopped at two levels | [Architecture 6](docs/architecture.md#6-data-model) |
| 2026-12-07 | Hybrid history table (columns plus JSON details) | [Architecture 10.9](docs/architecture.md#109-hybrid-history-table-maintainability-versus-efficiency) |
| 2026-12-07 | Connection status in server memory behind `IPresenceTracker` | [Architecture 7.2](docs/architecture.md#72-how-the-server-knows-each-users-mode) |
| 2026-12-07 | Sources defined in the Agent's configuration | [Architecture 10.11](docs/architecture.md#1011-sources-in-the-agents-configuration) |
| 2026-12-07 | SQL Server runs locally in **Docker** | [Architecture 10.12](docs/architecture.md#1012-sql-server-in-docker) |
| 2026-12-07 | The Agent authenticates to the server with **HMAC**, like the sources | [Architecture 10.13](docs/architecture.md#1013-the-agent-authenticates-to-the-server-with-hmac) |
| 2026-12-07 | **One Angular application** with lazy-loaded dispatcher and technician areas | [Architecture 10.14](docs/architecture.md#1014-one-angular-application-with-role-based-areas) |
| 2026-12-07 | Events delivered late are **marked as delayed** | [Architecture 10.15](docs/architecture.md#1015-delayed-events-are-marked) |
| 2026-12-07 | Bonus, technician offline mode (design only): IndexedDB, an offline command queue, conflicts settled by the state machine's rules | [Architecture 11](docs/architecture.md#11-bonus-technician-offline-mode) |
| 2026-12-07 | **Minimal code:** only what the assignment requires is implemented; the rest stays as interfaces and stubs | Less code to review and to defend, every line has a reason. Implemented: the end-to-end flow (Agent with HMAC and outbox, event intake, SignalR to the dispatcher, dispatcher login with a JWT) and the full state machine with tests. Skeleton only: Web Push, refresh tokens and every other feature, as interfaces, stubs and `501` endpoints ([Architecture 1](docs/architecture.md#1-scope)). Example: returning an assigned event to the queue (`Assigned` to `New`) was designed, then removed because the assignment does not ask for it. |
| 2026-12-07 | Development by **TDD**: a failing test first, then the code that makes it pass, then refactoring | Every behaviour, the state machine above all, is backed by a test written before it, so the tests document the rules and protect against illegal transitions. |
| 2026-12-07 | **.NET 10** (LTS), installed with Microsoft's official script into the home folder | Long-term support until 2028 and the version libraries target; the script needs no admin rights. Rejected: .NET 11 (short-term support, libraries may lag). |
| 2026-12-07 | Tests with **xUnit** | The most common framework in modern .NET and the one Microsoft uses; parameterized tests make checking every pair of states simple. Rejected: NUnit, MSTest (both capable, less common in new projects). |
| 2026-12-07 | Database tests run against a **real SQL Server in Docker** (Testcontainers) | Tests exercise what production uses, including the unique index that stops duplicates and real transactions. Rejected: EF Core's in-memory provider, which Microsoft advises against for testing because it enforces neither unique indexes nor transactions. |
| 2026-12-07 | The schema is created with EF Core's **EnsureCreated** at startup, not with migrations | Keeps the assignment small: no migration files to generate and review, and the reviewers start the system with one command. Trade-off: EnsureCreated cannot evolve an existing database, so a real deployment would switch to EF Core migrations before the first schema change. |
| 2026-12-07 | The client keeps the access token **in memory only** | A script injected into the page cannot read it from storage. Trade-off: a reload means signing in again, until refresh tokens are implemented ([Architecture 8.1](docs/architecture.md#81-users)). |
| 2026-12-07 | The client calls the API through the Angular dev server's **proxy** | The browser sees one origin, so no CORS configuration is needed in the API. In production a reverse proxy plays the same role. |
| 2026-12-07 | Local run: **SQL Server alone in Docker Compose**; the API and the Agent run with `dotnet run` from a script | One small Compose file, and the .NET projects run as developers debug them. Secrets come from a `.env` file that git ignores, passed as environment variables, never written to `appsettings`. Rejected for now: containers for the API and Agent (Dockerfiles to maintain, slower edit cycle). |

## AI tools used

- **Claude Code** (Anthropic) was used as a sparring partner and pair programmer. It proposed options with their trade-offs and asked questions; each decision in the table above was made by the candidate.
- **How it was checked:** every behaviour was written test first (TDD, with separate red and green commits in the history), the database tests run against a real SQL Server, and the full flow was run by hand in a browser, including the API being down while an event was sent.
- **What was changed or rejected:** the AI's first proposals were trimmed to the assignment's scope (for example, returning an assigned event to the queue was removed); package versions it picked that targeted .NET 11 were pinned back to .NET 10; a singleton holding an `HttpClient` (a captive dependency) was caught and fixed; the database setup was moved into a hosted service after the integration tests showed it never ran.

---

## תקציר בעברית

מטלת בית למשרת מפתח תוכנה רמה ד: מערכת לניהול אירועי שטח בזמן אמת (Agent, שרת מרכזי, ממשק Angular, SQL Server). ההנחיות המלאות נמצאות ב-[docs/assignment.md](docs/assignment.md).

מסמך הארכיטקטורה, עם כל ההחלטות, הנימוקים והחלופות שנדחו, נמצא ב-[docs/architecture.md](docs/architecture.md). בראשו יש תקציר בעברית. הטבלה "Decisions" למעלה היא רשימה קצרה של ההחלטות, עם קישור לסעיף המתאים במסמך.
