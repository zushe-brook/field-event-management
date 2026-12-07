# Field Event Management System: Architecture

## תקציר

מערכת לניהול אירועי שטח בזמן אמת, משלושה רכיבים:

- **סוכן (Agent):** שירות `.NET` עצמאי שמקבל אירועים ממקורות חיצוניים, מאמת כל מקור בחתימה, שומר כל אירוע בתור מקומי ומעביר אותו לשרת. כשהשרת לא זמין, האירועים ממתינים בתור ולא הולכים לאיבוד.
- **שרת מרכזי:** `ASP.NET Core` עם `SQL Server`. הוא מנהל את מחזור החיים של כל אירוע במכונת מצבים שמוגדרת בקוד, אוכף הרשאות לפי תפקיד, ושולח עדכונים.
- **ממשק משתמש:** `Angular`, עם מסכים נפרדים לסדרן ולטכנאי.

**התראות:** משתמש מחובר מקבל עדכון מיידי בחיבור זמן אמת (`SignalR`). משתמש שהדפדפן שלו סגור מקבל התראת דחיפה מהדפדפן (`Web Push`). ערוץ מייל להסלמה מתוכנן להמשך.

**ההחלטות המרכזיות והנימוקים להן** מפורטים בסעיף 10, כולל החלופות שנשקלו ונדחו.

---

## 1. Scope

This document covers the whole system at design level. One flow is implemented end to end:

1. An external source sends an event to the Agent.
2. The Agent forwards it to the central server.
3. The server saves it in the database.
4. The dispatcher is notified in real time.

Everything else exists as a skeleton: layers, interfaces and stubs, without full business logic. The code is kept to the minimum the assignment requires:

| Area | Implemented | Skeleton only |
| --- | --- | --- |
| Agent | HMAC check, outbox, forwarding with retries | Adapters other than the generic JSON one |
| Server | Event intake with idempotency, the full state machine with unit tests, dispatcher login with a JWT | Assignment, transfer, claims, settings, presence and comments: interfaces, stub implementations and API endpoints that answer `501 Not Implemented` |
| Notifications | SignalR to dispatchers | Web Push, refresh tokens, the escalation channel |
| Client | Login and the dispatcher's live event list | The technician area |

Each event carries a small amount of data (title, short description, source, location). The system moves short messages in real time; it does not process files or large volumes.

## 2. System overview

```mermaid
flowchart LR
    subgraph Sources["External sources"]
        S1[Sensor]
        S2[External system]
        S3[Manual report]
    end

    subgraph AgentHost["Agent (.NET Worker Service)"]
        IN[HTTPS ingress<br/>source adapters + HMAC check]
        OB[(Outbox<br/>SQLite)]
        FW[Forwarder<br/>IEventForwarder]
        IN --> OB --> FW
    end

    subgraph Server["Central server (ASP.NET Core)"]
        API[REST API]
        HUB[SignalR hub]
        APP[Application layer]
        DOM[Domain<br/>state machine]
        PUSH[Web Push sender]
        API --> APP
        HUB --> APP
        APP --> DOM
        APP --> PUSH
    end

    DB[(SQL Server)]
    PS[Browser push services]

    subgraph Clients["Angular client"]
        D[Dispatcher UI]
        T[Technician UI<br/>installable PWA]
    end

    S1 & S2 & S3 -- "HTTPS + HMAC" --> IN
    FW -- "HTTPS REST<br/>idempotency key" --> API
    APP --> DB
    D & T -- "HTTPS + JWT" --> API
    HUB -- "WSS: live updates" --> D & T
    PUSH -- "encrypted push" --> PS --> D & T
```

| Boundary | Protocol | Authentication |
| --- | --- | --- |
| Source to Agent | HTTPS | HMAC-SHA256 signature per source |
| Agent to server | HTTPS REST | HMAC-SHA256 signature with the Agent's ID and secret (section 10.13) |
| Browser to server | HTTPS, WSS (SignalR) | Short-lived JWT with a role claim |
| Server to browser, offline | Web Push through the browser vendor's push service | VAPID signature; payload end-to-end encrypted |
| Server to database | TDS with `Encrypt=True` | SQL login from the server's secret store |

## 3. Components

### 3.1 Agent

A standalone .NET Worker Service that runs continuously. It is the only component that external sources talk to.

**Responsibilities:**

- Expose an HTTPS endpoint (`POST /events`) to sources.
- Authenticate each source and reject unknown, unsigned, stale or replayed requests.
- Validate and map each request to the internal event model.
- Store each event durably before acknowledging the source.
- Forward stored events to the server until the server confirms them.

**What it does not do:** business logic, state transitions or user notifications. Those belong to the server.

### 3.2 Central server

An ASP.NET Core application in four layers. Each layer depends only on the ones below it.

| Layer | Project | Responsibility |
| --- | --- | --- |
| API | `FieldEvents.Api` | HTTP endpoints, the SignalR hub, authentication, role policies |
| Application | `FieldEvents.Application` | Use cases: load, call the domain, save, notify |
| Domain | `FieldEvents.Domain` | Entities, the state machine, business rules; no framework dependencies |
| Infrastructure | `FieldEvents.Infrastructure` | EF Core and SQL Server, Web Push, presence tracking, settings |

A shared `FieldEvents.Contracts` project holds the event contract used by both the Agent and the server, so a mismatch fails at compile time.

### 3.3 Angular client

One Angular application with two lazy-loaded areas, one for the dispatcher and one for the technician, each behind a role guard. Login, the HTTP interceptor, the SignalR connection and push handling are shared (section 10.14).

- **Dispatcher:** all active events, technicians with their connection status and assigned events, assignment, transfer, priority, closing, claim approvals, settings.
- **Technician:** only the events assigned to them, status changes, comments, claiming unassigned events.

The technician screens are an installable PWA, so push notifications reach the technician's phone in the field. The client hides actions the user may not perform, but every rule is enforced on the server.

## 4. The Agent in detail

### 4.1 Receiving events

```mermaid
sequenceDiagram
    participant S as Source
    participant A as Agent ingress
    participant O as Outbox (SQLite)

    S->>A: POST /events<br/>X-Source-Id, X-Timestamp, X-Signature, body
    A->>A: Find the source's secret by ID
    A->>A: Recompute HMAC over timestamp + body, compare in constant time
    A->>A: Reject if the timestamp is older than 5 minutes
    A->>A: Adapter validates and maps to the internal model
    A->>O: Insert (unique on source + source event ID)
    alt New event
        O-->>A: Stored
        A-->>S: 202 Accepted
    else Already received
        O-->>A: Duplicate
        A-->>S: 202 Accepted (no second copy)
    end
```

The source receives `202 Accepted` only after the event is on disk. A source that gets no answer resends, and the duplicate check absorbs the resend.

### 4.2 Source adapters and connecting a new source

All sources report in one uniform JSON format, through the `ISourceAdapter` interface:

```csharp
public interface ISourceAdapter
{
    AuthResult Authenticate(IngressRequest request);
    MapResult Map(string body);
}
```

Today there is one implementation, `GenericJsonAdapter`, which uses HMAC.

- **A new source that speaks the format:** add an entry to the Agent's configuration (ID, name, type, the key name of its secret). The configuration reloads on change, so no restart is needed.
- **A source outside our control** (a legacy system, a sensor with a fixed protocol, a different authentication method): add one adapter class. The outbox, forwarding and the server are unchanged.

### 4.3 Forwarding to the server

A background loop reads pending outbox rows and posts each one to the server:

| Server response | Agent action |
| --- | --- |
| `2xx` | Mark the row as sent |
| `5xx`, timeout, no connection | Keep the row; retry with exponential backoff (1 s, 2 s, 4 s, up to 5 min) |
| `4xx` | Move the row to the dead-letter state for inspection; retrying cannot help |

Each forward is signed with the Agent's own ID and secret, the same HMAC scheme the sources use (section 10.13). Each event carries an idempotency key, a GUID the Agent assigns when the event enters the outbox. The server stores it under a unique index, so a retry after a lost response is acknowledged without a second insert.

Sent rows are kept, so the duplicate check also covers late resends. Deleting old sent rows is left for later. Pending rows are forwarded strictly in order of arrival: if the oldest one must wait for a retry, the ones behind it wait too.

Transport sits behind `IEventForwarder`. Today's implementation is HTTPS REST.

### 4.4 Why this design

| Option | Verdict |
| --- | --- |
| **Worker Service + local outbox + HTTPS (chosen)** | No extra infrastructure, nothing lost while the server is down, sources need only HTTP, and the code is small and easy to explain |
| RabbitMQ as the entry point | Strong at competing consumers, fan-out and high throughput, none of which this low-volume system needs. It adds infrastructure that can itself fail, still needs an Agent for authentication and mapping, and still needs a local buffer when unreachable |
| gRPC between Agent and server | Faster per message, but the gain is irrelevant at this volume, and it is harder to test by hand |
| Ingestion inside the server | Loses events when the server is down, and is not a standalone service |

**Path to scale:** a second `IEventForwarder` that publishes to RabbitMQ, when several consumers, fan-out or volume beyond one server are needed. The outbox, authentication and mapping stay as they are.

## 5. Event state machine

### 5.1 States

| State | Meaning |
| --- | --- |
| `New` | Received from the Agent, not assigned |
| `Assigned` | Assigned to a technician who has not yet acknowledged it |
| `Acknowledged` | The technician has confirmed they are taking it |
| `InProgress` | The technician is working on it |
| `WaitingForInfo` | Blocked by an outside party: information, a part, the customer |
| `Paused` | Stopped by an internal choice: end of shift, a more urgent event, the dispatcher's instruction |
| `Resolved` | The technician has finished |
| `Closed` | Closed by the dispatcher; final |
| `Cancelled` | Cancelled by the dispatcher; final |

Why these states:

- **`Acknowledged`** shows the dispatcher that the technician actually saw the event, and makes escalation possible when an event stays `Assigned` too long.
- **`WaitingForInfo` and `Paused` are kept apart** so the dispatcher knows whether to chase an outside party or the technician.
- **Closing takes two steps:** the technician marks `Resolved`, and the dispatcher closes. This gives a check that the work is really done.
- **Priority is a field, not a state.** Its changes are recorded in the history.

### 5.2 Transitions

```mermaid
stateDiagram-v2
    [*] --> New : event received
    New --> Assigned : dispatcher assigns / claim approved
    Assigned --> Acknowledged : technician
    Acknowledged --> InProgress : technician
    InProgress --> WaitingForInfo : technician
    WaitingForInfo --> InProgress : technician
    InProgress --> Paused : technician or dispatcher
    Paused --> InProgress : technician
    InProgress --> Resolved : technician
    Resolved --> InProgress : dispatcher reopens
    Resolved --> Closed : dispatcher

    Acknowledged --> Assigned : dispatcher transfers
    InProgress --> Assigned : dispatcher transfers
    WaitingForInfo --> Assigned : dispatcher transfers
    Paused --> Assigned : dispatcher transfers

    Closed --> [*]
    Cancelled --> [*]
```

Rules not drawn, to keep the diagram readable:

- **Transfer:** the dispatcher may move any active event to another technician (`Assigned` to `Assigned` included). Both technicians are notified, and the new one must acknowledge.
- **Close and cancel:** the dispatcher may close or cancel directly from any active state.
- **Technician actions:** only the technician the event is assigned to may perform them. The role alone is not enough.
- **Final states:** `Closed` and `Cancelled` have no exits.
- **Anything else** is rejected with `InvalidTransitionException`.

### 5.3 Implementation

The allowed transitions are a table in C# in the Domain layer: each `(from, to)` pair maps to the roles allowed to perform it. `FieldEvent.ChangeStatus(to, user, note)` checks the table and the assignment, appends a history row and changes the status, or throws.

The database stores only the current status and the history. The UI asks the server which transitions are allowed for this user on this event and shows only those buttons.

Unit tests cover every allowed transition, every forbidden pair of states, role and assignment checks, and the final states.

Rejected: transitions in a database table (flexibility this fixed process does not need, at the cost of testability and review); the `Stateless` library (guards and hierarchical states we do not need).

### 5.4 Claiming unassigned events

A technician may claim a `New` event. What happens next depends on the `ClaimMode` setting, which the dispatcher changes from the UI, for example before going off shift:

| Mode | Behaviour |
| --- | --- |
| `RequiresApproval` (default) | A `ClaimRequest` is created; the event stays `New` until the dispatcher approves (then `Assigned`) or rejects |
| `FirstComeFirstServed` | The event is assigned to the first technician who claims it |

Each mode is an `IClaimPolicy` implementation. In first-come mode, the `RowVersion` column (optimistic concurrency) lets only one of two simultaneous claims win; the other is told the event was taken.

## 6. Data model

```mermaid
erDiagram
    Users ||--o{ Events : "assigned to"
    Events ||--o{ EventHistory : has
    Events ||--o{ EventComments : has
    Events ||--o{ ClaimRequests : has
    Users ||--o{ EventHistory : "changed by"
    Users ||--o{ EventComments : writes
    Users ||--o{ ClaimRequests : requests
    Users ||--o{ PushSubscriptions : has
    Users ||--o{ RefreshTokens : has
    Users ||--o{ SettingChanges : makes

    Events {
        guid Id PK
        guid IdempotencyKey UK
        string SourceId
        string SourceType
        string Title
        string Description
        decimal Latitude
        decimal Longitude
        string LocationText
        string Priority
        string Status
        guid AssignedTechnicianId FK
        datetime OccurredAt
        datetime ReceivedAt
        datetime CreatedAt
        datetime UpdatedAt
        rowversion RowVersion
    }
    EventHistory {
        guid Id PK
        guid EventId FK
        string Type
        string ToStatus
        json Details
        guid ChangedByUserId FK
        datetime ChangedAt
        string Note
    }
    EventComments {
        guid Id PK
        guid EventId FK
        guid AuthorUserId FK
        string Text
        datetime CreatedAt
    }
    ClaimRequests {
        guid Id PK
        guid EventId FK
        guid TechnicianId FK
        string Status
        datetime RequestedAt
        guid DecidedByUserId FK
        datetime DecidedAt
    }
    PushSubscriptions {
        guid Id PK
        guid UserId FK
        string Endpoint UK
        string P256dh
        string Auth
        string UserAgent
        datetime CreatedAt
        datetime LastUsedAt
    }
    RefreshTokens {
        guid Id PK
        guid UserId FK
        string TokenHash
        datetime ExpiresAt
        datetime RevokedAt
    }
    Users {
        guid Id PK
        string UserName
        string PasswordHash
        string DisplayName
        string Role
        datetime LastSeenAt
        bool IsActive
    }
    SystemSettings {
        string Key PK
        string Value
        guid UpdatedByUserId FK
        datetime UpdatedAt
    }
    SettingChanges {
        guid Id PK
        string Key
        string OldValue
        string NewValue
        guid ChangedByUserId FK
        datetime ChangedAt
    }
```

`Users` is simplified: in practice it is the ASP.NET Identity tables, with roles in `Roles` and `UserRoles`.

**The Agent's local database (SQLite):**

```text
OutboxMessages  Id (= IdempotencyKey), SourceId, SourceEventId, Payload (JSON),
                ReceivedAt, Status (Pending / Sent / DeadLetter),
                Attempts, NextAttemptAt, LastError
                unique (SourceId, SourceEventId)
```

**Notes:**

- **Identifiers:** time-ordered GUIDs (version 7). The Agent creates each event's idempotency key before the server sees it, the server creates the event's ID in its use case without a round trip to the database, and IDs in URLs cannot be guessed. Trade-off: SQL Server sorts GUIDs by different bytes than the ones version 7 orders by, so new rows do not land strictly at the end of the clustered index. At this volume the fragmentation is negligible; EF Core's SQL Server sequential GUIDs would remove it if needed. Rejected: integer identity columns, which only the database can assign and which are guessable.
- **Duplicates are stopped at two levels:** the outbox is unique on (source, source event ID), and `Events.IdempotencyKey` is unique on the server (section 4).
- **Comments are not history:** technician comments are messages, not changes to the event, so they have their own table.
- **No deletion:** events are never deleted, and users are deactivated, not deleted.
- **History is a hybrid** of fixed columns and a JSON `Details` column; see section 10.9.
- **Connection status** is not a table: it is kept in server memory (section 7.2), with `Users.LastSeenAt` persisted.
- **Sources** are not a table: they are defined in the Agent's configuration, because the Agent owns their authentication.

## 7. Real-time communication and notifications

### 7.1 The two modes

| | Connected (browser open) | Not connected (browser closed) |
| --- | --- | --- |
| Channel | SignalR over WebSockets | Web Push |
| Delivery | Immediate, no page refresh | Through the browser vendor's push service to the device |
| What the user sees | The UI updates in place | An operating system notification; clicking opens the relevant screen |
| Requires | An open SignalR connection with a valid JWT | A push subscription stored for the user and device |

The two modes are kept separate on purpose. SignalR is a live connection that exists only while the page is open; Web Push is a stored subscription that works without any page. The application layer sends through one `INotificationService`, which decides per recipient which channel to use.

### 7.2 How the server knows each user's mode

`IPresenceTracker` counts each user's open SignalR connections. On connect the count goes up, and on disconnect it goes down. A user with at least one connection is connected; otherwise they are not.

- Each change is pushed to dispatchers, so the technician board is live.
- `Users.LastSeenAt` is updated on disconnect.
- The count lives in server memory, because it changes constantly and need not survive a restart: after a restart, browsers reconnect.

**Path to scale:** with several server instances, each one sees only its own connections. The tracker then moves to Redis (one key per connection, with a short expiry each instance refreshes, so a crashed instance's entries expire), and SignalR gets a Redis backplane. Both are new implementations behind existing interfaces.

### 7.3 Switching between modes

For each notification and recipient:

1. If the recipient is connected, send through SignalR.
2. Otherwise, send Web Push to every subscription stored for that user.

Events that the assignment requires "even when the browser is closed" (a new event for dispatchers, an assignment for a technician) are sent as Web Push to every device that is not currently connected. A user with the page open on a laptop and closed on a phone therefore gets the live update on the laptop and a push on the phone.

### 7.4 How push subscriptions are stored

1. When the user allows notifications, the Angular service worker (`SwPush`) subscribes with the server's public VAPID key.
2. The browser returns an endpoint URL and encryption keys.
3. The client sends them to `POST /api/push-subscriptions`, and the server stores one `PushSubscriptions` row per user and device.
4. To notify, the server encrypts the payload with the subscription's keys and posts it to the endpoint, signed with the private VAPID key (the `WebPush` .NET library).
5. A `404` or `410` from the push service means the subscription has expired, and the row is deleted.

The payload carries the URL of the relevant screen, and the service worker's click handler opens it.

### 7.5 End-to-end flow (implemented; the Web Push branch is designed, not implemented)

```mermaid
sequenceDiagram
    participant S as Source
    participant A as Agent
    participant API as Server API
    participant DB as SQL Server
    participant N as Notification service
    participant D as Dispatcher browser

    S->>A: POST /events (signed)
    A->>A: Verify, map, store in outbox
    A-->>S: 202 Accepted
    A->>API: POST /api/events (idempotency key)
    API->>DB: Insert event + history row (one transaction)
    DB-->>API: Committed
    API-->>A: 201 Created
    A->>A: Mark outbox row as sent
    API->>N: EventCreated
    alt Dispatcher connected
        N->>D: SignalR "EventCreated"
        D->>D: Event appears in the list
    else Dispatcher not connected
        N->>D: Web Push via push service
        D->>D: Notification, click opens the event
    end
```

Notifications are sent after the transaction commits. If sending fails, the event is still saved, and the dispatcher sees it the next time the list loads (see section 9).

### 7.6 Escalation channel (future)

`INotificationChannel` is the extension point for more channels. An email channel (and possibly SMS) is planned for escalation when an assigned event is not acknowledged within a few minutes. It exists now as an interface and a stub only.

## 8. Security and authentication

### 8.1 Users

- **Identity provider:** the server itself, with ASP.NET Core Identity. Passwords are stored only as hashes, by the framework.
- **Access token:** a JWT valid for about 15 minutes, carrying the user ID and role.
- **Refresh token:** stored server-side as a hash and revocable, so a user can be cut off within minutes.
- **Sending:** the client's HTTP interceptor adds the token to every API call. SignalR sends it when the connection opens.
- **Storage in the client:** the access token is kept in memory only, never in `localStorage`, so a script injected into the page cannot read it later. In this assignment, without refresh tokens, a page reload means signing in again; with refresh tokens, the refresh token would live in an `HttpOnly` cookie and restore the session.
- **Production:** replacing the issuer with the organization's identity provider (Entra ID, Keycloak) is configuration, because the rest of the code only checks for a valid token with the right role.

### 8.2 Authorization

Enforced on the server, never only in the client:

- Role policies (`Dispatcher`, `Technician`) on every endpoint and hub method.
- Data filtering: a technician's queries return only events assigned to them. The filter is applied in the application layer, not by the client.
- Domain checks: the state machine verifies both the role and, for technician actions, that the technician is the one assigned.
- SignalR groups: dispatchers join the `dispatchers` group, and each technician joins only their own group, so a technician never receives other technicians' events.

### 8.3 Sources and the Agent

Each source has an ID and a secret, kept in the Agent's secret store. The source signs `timestamp + "." + body` with HMAC-SHA256. The Agent recomputes the signature, compares it in constant time, rejects timestamps older than five minutes, and ignores event IDs it has already seen.

The secret never travels, so forgery, tampering and replay are all blocked. A source that needs another method gets its own adapter.

The Agent authenticates to the server the same way, with its own ID and secret. The signing and verification code lives in the shared `FieldEvents.Contracts` project, so both boundaries use one implementation (section 10.13).

### 8.4 Encryption on every channel

| Channel | Encryption |
| --- | --- |
| Source to Agent | HTTPS (TLS 1.2+) |
| Agent to server | HTTPS |
| Browser to server | HTTPS and WSS |
| Push notifications | Payload encrypted end to end with the subscription's keys |
| Server to SQL Server | `Encrypt=True` on the connection |

In development, .NET development certificates are used. Secrets (the JWT signing key, the VAPID private key, source secrets, connection strings) are kept out of git, in user secrets or environment variables.

## 9. Behaviour when a component is unavailable

| Unavailable | What happens | Data lost? |
| --- | --- | --- |
| Central server | The Agent keeps accepting events into its outbox and retries with backoff. When the server returns, the backlog is delivered in order of arrival, and those events are marked as delayed (section 10.15). Users cannot work until it returns | No |
| SQL Server | The server answers the Agent with `503`; the Agent keeps the events and retries. User requests fail with a clear error | No |
| Agent | Sources cannot deliver; each source is responsible for retrying (the duplicate check makes retries safe). Production would run the Agent as a supervised service that restarts automatically | Only if a source does not retry |
| The Agent's disk | Events not yet forwarded are lost. Mitigation: a persistent, backed-up volume, or two Agents | Possibly the pending ones |
| A browser's SignalR connection | The client reconnects automatically, then reloads its event list, because SignalR does not replay messages missed while disconnected. Meanwhile the user counts as disconnected and gets Web Push | No |
| A browser push service | That push is not delivered. The data is in the database, and the user sees it when the page next opens | No, but the alert is missed |
| Notification after commit | The event is saved; the live alert is missed. The client's reload on reconnect, and the list on next load, show it | No |

## 10. Key decisions and trade-offs

Each decision lists the main alternatives considered and why they were rejected. The short log in the [README](../README.md#decisions) links here.

### 10.1 .NET for the server and the Agent

First-class SQL Server support (EF Core and Microsoft's own driver), and the platform is built for exactly this kind of system: SignalR for real time, the Worker Service template for the Agent, and built-in authentication and dependency injection. Static typing lets the Agent and the server share one contracts project checked by the compiler.

**Rejected:** Python with FastAPI. It was the more familiar language, but real time, the SQL Server driver and background workers need more assembly by hand, and the position calls for .NET.

### 10.2 The Agent: outbox and HTTPS

See section 4.4.

### 10.3 One uniform source format, with an adapter interface

Connecting a source that speaks the format is configuration only, and a source outside our control is one new class.

**Rejected:** an adapter per source type now (code nobody needs yet); a uniform format only (no answer for sources that cannot change).

### 10.4 HMAC for source authentication

Strong protection against forgery, tampering and replay, at the lowest cost: microseconds of CPU, no extra network round trip, no extra infrastructure and little code, so it fits simple sensors.

**Rejected:**

- A plain API key: whoever obtains it can send anything in the source's name.
- mTLS: issuing and rotating certificates for every sensor.
- OAuth2 client credentials: extra token round trips, and an identity server that becomes a new point of failure for reporting.

### 10.5 The server as identity provider, with a short JWT and a refresh token

Security with minimal application code: proven password hashing, short-lived tokens, revocable refresh tokens, role-based enforcement everywhere, and no CSRF exposure because the token is not sent automatically. No extra service to run, and the issuer can be replaced by configuration.

**Rejected:** an external identity server now (another component for reviewers to run); classic session cookies (more setup for SignalR, and CSRF protection needed).

### 10.6 SignalR and Web Push, with escalation later

These are the two modes the assignment requires. Web Push is a browser standard: no provider account, no cost, end-to-end encryption, and clicking opens the right screen.

**Rejected:**

- Firebase Cloud Messaging: it uses the same browser push underneath, and adds a Google dependency with no gain for a web-only system.
- Email or SMS as the main channel: not immediate, cannot open the right screen, and SMS costs per message.

### 10.7 State machine in code, with two-step closing

See section 5.

### 10.8 Configurable claim policy in the database

The dispatcher can change the policy without a redeploy. Only dispatchers may change settings, and every change is recorded.

**Rejected:** `appsettings.json`, which needs a restart.

### 10.9 Hybrid history table: maintainability versus efficiency

`EventHistory` has fixed columns (`EventId`, `Type`, `ChangedByUserId`, `ChangedAt`, `ToStatus`, `Note`) plus a JSON `Details` column for type-specific data.

| | Columns only | JSON only | Hybrid (chosen) |
| --- | --- | --- | --- |
| Adding a change type | A schema migration | Code only | Code only |
| Empty columns | Many | None | Few |
| Foreign keys enforced | Yes | No | For the fixed columns |
| Filtering on a field | Fast, indexed | Slow, through JSON functions | Fast on the fixed columns |
| Shape over time | Enforced by the database | Old rows keep old shapes | Old shapes only in `Details` |

**Efficiency:** columns for everything is the fastest and safest for queries, with indexes, foreign keys and a schema the database enforces. The hybrid keeps that for what every row has and for what is filtered and sorted on, including `ToStatus`, which time-in-state and escalation queries need.

**Maintainability:** JSON for everything is the easiest to extend. The hybrid keeps that for the details: new change types (reassignment, priority, location, and future ones) need code only, not a schema change.

**Costs accepted:**

- IDs inside the JSON are not foreign keys. History is written only by the Domain layer, which has already validated them, and users are never deleted.
- Old rows may keep older detail shapes. Each detail type is a C# class serialized in one place and read tolerantly.

On SQL Server 2022 the column is `nvarchar(max)` with an `ISJSON` check. A detail field that becomes a frequent filter can be promoted to an indexed computed column.

### 10.10 Presence in memory

See section 7.2.

**Rejected for now:** a connections table, which means many writes and leaves stale rows after a crash.

### 10.11 Sources in the Agent's configuration

The Agent owns source authentication, so it owns the source list. The configuration reloads on change (`IOptionsMonitor`), so adding a source needs no restart.

**Rejected:** a server-side sources table the Agent pulls from. It would give one place to manage many Agents, but secrets would travel over the network, and the Agent would depend on the server to start.

### 10.12 SQL Server in Docker

SQL Server has no macOS build, and the official image lets reviewers start everything with one command.

**Rejected:** Azure SQL (needs accounts for reviewers); SQLite (the assignment names SQL Server).

### 10.13 The Agent authenticates to the server with HMAC

The Agent signs each forward with its own ID and secret, in the same scheme as the sources.

**The strongest alternative, mTLS, and its advantages:**

- Authentication happens in the TLS handshake, before any application code runs, so an unauthenticated request never reaches the endpoint.
- The server holds no shared secret, only the certificate authority's certificate, so a breach of the server does not let an attacker impersonate the Agent.
- Certificates expire and can be revoked centrally, and mTLS is the standard between services in zero-trust networks.
- With only a few Agents, managing their certificates is a small burden, unlike certificates for every sensor.

**Why HMAC still wins here:**

- **One mechanism:** the same scheme and the same code protect both boundaries, source to Agent and Agent to server. There is less to build, test and explain.
- **It survives proxies:** mTLS ends where TLS ends. Behind a reverse proxy or load balancer, the application sees only a forwarded header, unless the proxy is configured carefully. An HMAC signature travels with the message and is checked by the application itself.
- **Reviewers can run it:** mTLS needs a certificate authority, issued certificates, Kestrel configuration and trust inside Docker, and its failures are opaque handshake errors.
- **The upgrade path is open:** mTLS can be added in production as an extra layer, in the proxy or Kestrel configuration, without changing code.

### 10.14 One Angular application with role-based areas

**The alternative, two separate applications, and its advantages:**

- Complete isolation: the technician's phone never downloads dispatcher code, and a bug in one application cannot break the other.
- Each application can be released on its own schedule, by its own team.
- Each can have its own installable-app settings: the technician's for a phone in the field, the dispatcher's for a desktop.

**Why one application still wins here:**

- **Lazy loading gives most of the isolation:** each area is downloaded only when its user enters it, so the technician's phone loads the shared core and the technician area only.
- **Shared code is written once:** login, the HTTP interceptor, the SignalR connection, push subscriptions and the service worker.
- **One project to build and run:** one build, one container, one place to configure. That suits the size of this team and this assignment.
- **Security does not depend on the split:** in both options the browser-side separation is convenience, not protection. The server enforces every rule, and a technician who opens a dispatcher URL gets no data.
- **The split stays possible:** if separate teams appear, the areas can move into separate applications that share an Angular library.

### 10.15 Delayed events are marked

The dispatcher's lists sort by priority and then by the source's time (`OccurredAt`), oldest first among unassigned events. An event whose server time (`CreatedAt`) is later than the Agent's receipt time (`ReceivedAt`) by more than a threshold (default one minute, stored in the settings table) is shown with a "delayed by N minutes" label, in the list and in its notification. The delay is computed from existing columns; nothing new is stored.

**The alternative, sorting by source time with no label, and its advantages:**

- Simpler: no threshold setting, no extra UI and no dependency on synchronized clocks.
- The order is still correct, so delayed events still appear in the right place.

**Why marking still wins:**

- **It prevents a real mistake:** without the label, an event that waited half an hour in the outbox looks old, and the dispatcher may assume someone already handled it, when it may be urgent.
- **It costs little:** one subtraction of existing columns, one setting and one label.
- **It makes failure visible:** resilience includes telling users that something went wrong and was recovered, not only recovering silently.
- **The clock risk is contained:** the delay is measured between the Agent's and the server's clocks, which we control and synchronize with NTP, not the source's clock, and the one-minute threshold absorbs small differences.

**Known limit:** a delay before the Agent (the Agent was down and the source resent later) is not measured, because only the source's clock could show it, and that clock is not trusted.

## 11. Bonus: technician offline mode

Design only; not implemented. The idea mirrors the Agent: a local queue of actions, sent when the connection returns.

### 11.1 What is stored on the device, and how

| Data | Why | Where |
| --- | --- | --- |
| The application files | So the app opens without a network | Service worker cache |
| The technician's assigned events, with their history and comments | So the technician can see and work on them | IndexedDB |
| A queue of actions performed offline | To send when the connection returns | IndexedDB |
| The time of the last successful sync | To ask the server only for what changed since | IndexedDB |

IndexedDB is a real database in the browser, with tables and indexes. It survives closing the browser and holds far more than `localStorage`, which stores only strings, has little space and blocks the page on every read and write.

**Signing in without a network:** the 15-minute access token does not block offline work, because actions go into the queue instead of being sent. When the connection returns, the app first uses the refresh token. If that has expired too (after days offline), the technician signs in again, and the queue is kept and sent after sign-in.

### 11.2 Which actions are allowed offline

- **Allowed:** status changes and comments, only on events already assigned to the technician.
- **Not allowed:** claiming an unassigned event, because only the server can decide who gets it.

The UI shows that the app is offline and marks each queued action as "waiting to sync".

### 11.3 Synchronization

Offline actions are stored as **commands**, not as snapshots of state:

```text
{ id: "c-17", eventId: "e-42", type: "ChangeStatus",
  expectedStatus: "Acknowledged", to: "InProgress",
  performedAt: "2026-12-07T10:12:00Z", performedBy: "tech-7" }
```

When the connection returns:

1. The commands are sent to the server one at a time, in the order they were performed.
2. The server runs each one through the normal state machine, with the same role and assignment checks.
3. Each command has a client-generated ID, used as an idempotency key, so a command sent twice runs once.
4. Once the queue is empty, the client asks for everything that changed since the last sync and updates its local copy.

The history records both times: when the action was performed in the field (`performedAt`) and when it reached the server. The dispatcher sees that work started at 10:12, even if the server heard about it at 11:00.

**Why commands and not state:** a snapshot ("this is the event now") does not say what changed, so a dispatcher's change could be silently overwritten. A command states what the technician meant to do, so the server can check whether it still makes sense.

Push notifications sent while the phone was offline are held by the browser's push service, within the TTL the server sets, and delivered when it reconnects.

### 11.4 Conflicts

Each command carries the status the technician saw when performing it. The server applies a domain rule:

- **The transition is still valid from the current status:** the command runs.
- **It is not:** the command is rejected and recorded as a conflict, and both the technician and the dispatcher are notified.

| On the server | Offline, by the technician | Result |
| --- | --- | --- |
| The dispatcher changed the priority | Started work | No conflict: different fields, both changes kept |
| The dispatcher transferred the event to another technician | Started work | Rejected; the technician is told the event was transferred |
| The dispatcher cancelled the event | Resolved it | Rejected, but the work was really done: the comments are kept and the dispatcher is alerted to decide whether to reopen |
| Nothing | Added a comment | Comments are append-only and never conflict |

**Alternatives considered:**

- **Last write wins, by timestamp:** simple, but it depends on the phone's clock and silently discards changes.
- **The server always wins:** safe, but it throws away the technician's work even when there was no real conflict.
- **Manual resolution of every conflict:** precise, but it loads the dispatcher with decisions the rules can make.

**Why the domain rule:** the state machine already knows which transitions make sense, so most offline work goes through untouched. Only true conflicts reach people, and nothing is discarded silently.

### 11.5 What would change in the system

| Part | Change |
| --- | --- |
| Angular client | IndexedDB storage, an offline command queue, a sync service, offline and pending indicators |
| Service worker | Caches the application files; replays the queue when the connection returns (Background Sync where supported, otherwise on reconnect or app start) |
| Server API | An endpoint that accepts a batch of commands and returns per-command results; an endpoint for changes since a given time |
| Domain | Commands carry the expected status; history stores `performedAt` alongside the server time |
| Data model | A table of processed command IDs for idempotency; conflict records |
| Dispatcher UI | A list of sync conflicts to review |

## 12. Open questions

None at the moment.
