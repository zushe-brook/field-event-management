# Field Event Management System

Home assignment for a Level D software developer / team lead position.
The full requirements are in [docs/assignment.md](docs/assignment.md) (Hebrew), transcribed from the original [docs/assignment.docx](docs/assignment.docx).

Status: repository set up. No code yet.

## Stack

- Backend and Agent: .NET (ASP.NET Core, Worker Service)
- Frontend: Angular
- Database: SQL Server, run locally in Docker

## How to run

To be written once the projects exist.

## Decisions

This section records the project decisions made while building the solution, with the reasoning behind each.

| Date | Decision | Reasoning |
| --- | --- | --- |
| 2026-12-07 | Repository name: `field-event-management` | Descriptive English name that matches the system name in the assignment. |
| 2026-12-07 | Repository is **private** on GitHub | The assignment is the company's hiring test. Publishing it would expose the test and the solution to future candidates. Reviewers will be added as collaborators, or the repo will be made public at submission if asked. |
| 2026-12-07 | Keep the original .docx in `docs/` and add a Markdown transcription | The .docx is the source of truth; Markdown can be diffed, searched and linked to in git and read by tools. English filenames avoid Hebrew filename issues in git and terminals. |
| 2026-12-07 | Documentation in English and Hebrew | Code and documentation in English as is standard; a Hebrew summary for the Hebrew-speaking reviewers. |
| 2026-12-07 | Backend and Agent in **.NET** rather than Python | The candidate's choice: first-class SQL Server support (EF Core and Microsoft's own driver), and the platform is designed for exactly this kind of system, with SignalR for real time, the Worker Service template for the Agent and built-in authentication and dependency injection. Python was the more familiar language, but the position calls for .NET; static typing also lets the Agent and the server share one contracts project checked by the compiler. |
| 2026-12-07 | SQL Server runs locally in **Docker** | SQL Server has no native macOS build. The official SQL Server 2022 image in Docker Desktop lets reviewers start the whole system with one command. Rejected: Azure SQL (needs accounts for reviewers), SQLite (the assignment names SQL Server). |
| 2026-12-07 | Agent: a standalone .NET Worker Service with a local **outbox**, forwarding to the server over **HTTPS REST** behind an `IEventForwarder` interface | Each incoming event is written to a local SQLite outbox before the source gets its acknowledgment, so nothing is lost while the server is down. A background loop forwards it with an idempotency key (the server ignores duplicates) and exponential backoff; a 4xx response moves it to a dead-letter list. Rejected: **RabbitMQ**, whose strengths (competing consumers, fan-out routing, replicated queues, high throughput) this low-volume system does not need, while it adds infrastructure that can itself fail, still needs the Agent for authentication and validation, and still needs a local buffer when unreachable; **gRPC**, whose speed gain is irrelevant at this volume and which is harder to test by hand; ingestion **inside the server**, which loses events when the server is down and is not a standalone service. Path to scale: a second `IEventForwarder` implementation that publishes to RabbitMQ, with the outbox, authentication and mapping unchanged. |
| 2026-12-07 | Sources report in **one uniform JSON format**, through an `ISourceAdapter` interface that has a single generic implementation | Connecting a source that speaks the format is configuration only. A source outside our control (a legacy system, a sensor with a fixed protocol) is connected by adding one adapter class, without touching the core. Rejected: an adapter per source type now (code nobody needs yet); uniform format only (no answer for sources that cannot change). |
| 2026-12-07 | Sources authenticate to the Agent with an **HMAC-SHA256 signature** per source | Each source has an ID and a secret. It signs the timestamp and body; the Agent recomputes the signature with its copy of the secret and compares in constant time, rejects old timestamps and ignores event IDs it has already seen. The secret never travels, and forgery, tampering and replay are all blocked. It is also efficient: microseconds of CPU, no extra network round trip, no extra infrastructure and little code, so it fits simple sensors. Rejected: a plain **API key** (whoever obtains it can send anything in the source's name), **mTLS** (issuing and rotating certificates for every sensor), **OAuth2 client credentials** (extra token round trips and an identity server that becomes a new point of failure for reporting). Authentication runs through the source adapter, so a source that needs another method gets its own adapter. |
| 2026-12-07 | Users authenticate against the backend itself (**ASP.NET Core Identity**) with a short-lived **JWT** and a revocable refresh token | Security with minimal application-side code: passwords are stored only as hashes by a proven framework component rather than custom code; the access token lives about 15 minutes, so a stolen token expires quickly, and the refresh token is stored server-side so a user can be cut off within minutes; the role claim lets the server enforce dispatcher and technician permissions on every API call and on the real-time connection; the token is sent in a header the client adds, so cross-site request forgery does not apply. Minimalism: no extra service to run, one standard middleware validates every request, and the rest of the code only checks for a valid token with the right role, so replacing the issuer with the organization's identity provider (Entra ID, Keycloak) in production is configuration, not code. Rejected: an external identity server now (another component for reviewers to run); classic session cookies (more setup for the real-time connection and CSRF protection needed). |
| 2026-12-07 | Notifications in three layers: **SignalR** when connected, **Web Push** when the browser is closed, and an escalation channel behind `INotificationChannel` | The server knows a user is connected while they hold an open SignalR connection; otherwise it sends Web Push to each subscription stored for that user (one row per device in the database). Web Push is a browser standard: no external provider or cost, end-to-end encrypted, VAPID keys prove the sender, and clicking the notification opens the relevant screen. SignalR and Web Push are implemented for the dispatcher in the end-to-end flow. The technician interface is an installable PWA so pushes reach the phone in the field. **Future:** an email channel (and possibly SMS) implementing `INotificationChannel`, for escalation when an assigned event is not acknowledged within a few minutes; it exists now as an interface and stub only. Rejected: Firebase Cloud Messaging (adds a Google dependency with no gain for a web-only system); email or SMS as the main channel (not immediate, cannot open the right screen, SMS costs per message). |

## AI tools used

- Claude Code (Anthropic). It is used as a sparring partner: it proposes options with their trade-offs and asks questions, and each decision above is made by the candidate. Details of what was checked, changed or rejected will be added as the work goes on.

---

## תקציר בעברית

מטלת בית למשרת מפתח תוכנה רמה ד: מערכת לניהול אירועי שטח בזמן אמת (Agent, שרת מרכזי, ממשק Angular, SQL Server). ההנחיות המלאות נמצאות ב-[docs/assignment.md](docs/assignment.md).

ההחלטות בפרויקט, כולל הנימוקים, מתועדות בטבלה "Decisions" למעלה ויתעדכנו לאורך העבודה. עד כה: רפוזיטורי פרטי, שמירת קובץ ההנחיות המקורי לצד עותק Markdown, צד שרת ו-Agent ב-.NET, ו-SQL Server שרץ ב-Docker. ה-Agent שומר כל אירוע בתור מקומי (outbox) ומעביר אותו לשרת ב-HTTPS, מקורות מדווחים בפורמט אחיד וחותמים על כל הודעה (HMAC), משתמשים נכנסים עם טוקן קצר מועד (JWT), והתראות מגיעות בזמן אמת (SignalR) או בדחיפה מהדפדפן (Web Push). התראה במייל מתוכננת כהרחבה עתידית.
