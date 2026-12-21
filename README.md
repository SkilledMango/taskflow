# TaskFlow

A fullstack task manager: register, sign in, and manage your own tasks on a
three-column board (To do / In progress / Done) with priorities, due dates and
filters. Every user's tasks are private — the API scopes all data to the
authenticated user.

Built as a portfolio project by **Or Shua**, Practical Software Engineer
(Ruppin Technological Center, 2024–2026), to demonstrate a complete,
tested fullstack application in my main stack.

## Tech stack

| Layer    | Technology |
|----------|------------|
| Backend  | ASP.NET Core 8 Web API, C# |
| Data     | Entity Framework Core, SQLite (swappable to SQL Server) |
| Auth     | JWT bearer tokens, PBKDF2 password hashing (`PasswordHasher`) |
| Frontend | React 19, TypeScript, Vite |
| Tests    | xUnit — service unit tests + `WebApplicationFactory` integration tests |
| CI       | GitHub Actions (backend build + test, frontend build) |

## Architecture

```mermaid
graph LR
    UI[React + TypeScript<br/>Vite] -->|HTTPS + JWT| API[ASP.NET Core API]
    API --> SVC[TaskService<br/>ownership-scoped logic]
    SVC --> DB[(SQLite via EF Core)]
    API --> AUTH[AuthController<br/>register / login]
    AUTH --> DB
```

Design choices worth noting:

- **Ownership is enforced in the service layer**, not just the controller.
  Every query filters by the caller's user id, and another user's task
  returns `404` (not `403`) so the API never reveals that it exists.
- **DTOs are separate from entities**, with data-annotation validation.
  Enums travel as strings (`"InProgress"`, `"High"`) in JSON and are stored
  as strings in the database.
- **Passwords are never stored in plain text** — PBKDF2 via ASP.NET Core's
  `PasswordHasher`. Login returns the same error for unknown email and wrong
  password.
- **SQLite by default** so the project runs anywhere with zero setup.
  Swapping to SQL Server is a one-line provider change in `Program.cs` plus a
  connection string.

## Running it

Prerequisites: .NET 8 SDK, Node 20+.

### Backend (http://localhost:5000, Swagger at `/swagger`)

```bash
cd backend/TaskFlow.Api
dotnet run
```

The SQLite database (`taskflow.db`) is created automatically on first run.

### Frontend (http://localhost:5173)

```bash
cd frontend
npm install
npm run dev
```

Vite proxies `/api` calls to the backend, so no CORS setup is needed in
development (the API also allows the Vite origin directly).

### Tests

```bash
cd backend
dotnet test
```

15 tests: 8 unit tests over `TaskService` (ownership scoping, filtering,
cross-user isolation) and 7 integration tests over the real HTTP pipeline
(register → login → create → list → update → delete, 401/404/409/400 cases).

### Docker (optional)

```bash
docker compose up --build
```

Frontend on http://localhost:5173, API on http://localhost:5000.

## API

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| POST | `/api/auth/register` | — | Create account, returns JWT (201; 409 if email taken) |
| POST | `/api/auth/login` | — | Sign in, returns JWT (401 on bad credentials) |
| GET | `/api/tasks` | Bearer | List own tasks; optional `?status=` and `?priority=` filters |
| GET | `/api/tasks/{id}` | Bearer | Get one own task (404 if not yours) |
| POST | `/api/tasks` | Bearer | Create task (201) |
| PUT | `/api/tasks/{id}` | Bearer | Replace task fields |
| DELETE | `/api/tasks/{id}` | Bearer | Delete task (204) |

Task fields: `title` (required, ≤200 chars), `description` (optional),
`status` (`Todo`/`InProgress`/`Done`), `priority` (`Low`/`Medium`/`High`),
`dueDate` (optional), plus server-set `id`, `createdAt`, `updatedAt`.

## Project structure

```
taskflow/
├── backend/
│   ├── TaskFlow.Api/
│   │   ├── Controllers/   AuthController, TasksController
│   │   ├── Services/      TaskService, TokenService
│   │   ├── Data/          AppDbContext (EF Core)
│   │   ├── Models/        User, TaskItem
│   │   └── Dtos/          Request/response contracts
│   └── TaskFlow.Tests/    xUnit unit + integration tests
├── frontend/
│   └── src/
│       ├── api.ts         Typed API client (JWT handling)
│       ├── pages/         AuthPage, TasksPage
│       └── components/    TaskForm, TaskCard
└── .github/workflows/     CI
```

## Scope notes

This is a portfolio project, built to production habits at small scale:
real auth, real validation, real tests, CI. Deliberate shortcuts, stated
plainly: schema is created with `EnsureCreated` instead of EF migrations,
the dev JWT signing key lives in `appsettings.json` (replace it via
environment variables anywhere real), and there is no email verification or
password-reset flow. No production users — the value here is the code and
the test suite.

## License

MIT — see [LICENSE](LICENSE).
