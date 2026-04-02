# Scrumbly

Scrumbly is a small **Scrum-oriented** web app for **story backlogs**, **team membership**, **Planning Poker** (real-time estimates via SignalR), and optional **per-team rules** for what developers may edit.  
The UI defaults to **English**; **Italian** is available from the language menu.

---

## Features

- **Workspaces & teams** — organize teams; Scrum Masters manage members and (optionally) deck settings and developer permissions.
- **Stories** — backlog, status, assignee, estimates after poker closes.
- **Planning Poker** — open sessions, vote, reveal, set final estimate.
- **Developer permissions** (per team) — self-assign stories; optional edit rights for title, description, status (configured by the Scrum Master in the **Deck** tab).

---

## Tech stack

| Layer | Technology |
|--------|------------|
| Frontend | Angular 16, PrimeNG, ngx-translate (`en` / `it`) |
| Backend | ASP.NET Core 9, minimal APIs, JWT, SignalR |
| Data | SQLite (EF Core), ASP.NET Core Identity |

---

## Repository layout (high level)

```
Scrumbly.Api/           — Web host, DI, startup (migrations + seeders)
Scrumbly.Infrastructure/ — EF Core `AppDbContext`, SQLite
Scrumbly.Modules.*/     — Identity, Workspaces, Teams, Stories, Planning Poker
Scrumbly.Web/           — Angular SPA
docker/                 — Dockerfiles for API and nginx (frontend)
docker-compose.yml      — Full stack (API + nginx + volume for SQLite)
```

---

## Prerequisites

- **[.NET 9 SDK](https://dotnet.microsoft.com/download)**
- **Node.js 20+** and npm (for local Angular dev)
- **Docker Desktop** (or Docker Engine + Compose v2) — *only if* you use the Docker workflow below

---

## Run locally (development)

### 1. API

```bash
cd Scrumbly.Api
dotnet run
```

By default the API listens on **http://localhost:5102** (see `Properties/launchSettings.json`).  
On startup it applies EF migrations, seeds a default **admin** user (if missing), and ensures a **demo workspace/team** with that user as **Scrum Master** (if they have no SM membership yet).

### 2. Web

```bash
cd Scrumbly.Web
npm ci
npx ng serve
```

The dev server (typically **http://localhost:4200**) uses `proxy.conf.json` to forward `/api` and `/hubs` to the API (e.g. port **5102** — align with your API URL if you changed it).

### 3. Sign in (demo defaults)

If you did not set `ADMIN_USERNAME` / `ADMIN_PASSWORD`, the first-run admin user is:

| Field | Value |
|--------|--------|
| Username | `admin` |
| Password | `passwordTestAdmin123` |

Override via environment variables or configuration (see below). **Change these in any shared or production deployment.**

---

## Run with Docker

This builds the **Angular** app (production), serves it with **nginx**, and runs the **.NET API** behind the same origin so the browser calls `/api` and `/hubs` without CORS issues. SQLite is stored in a **named volume**.

### Quick start

From the repository root (folder that contains `docker-compose.yml`):

```bash
docker compose up --build
```

Then open **http://localhost:8080** in your browser (unless you changed the host port).

- **UI** — nginx on port **80** inside the `web` container, published to the host as **8080** by default.
- **API** — Kestrel on **8080** inside the `api` container (not published directly; nginx proxies to it).
- **Database** — file `/data/app.db` in the `scrumbly-sqlite` volume.

### Optional: `.env`

Copy `.env.example` to `.env` and adjust:

| Variable | Purpose |
|----------|---------|
| `SCRUMBLY_HTTP_PORT` | Host port for the web UI (default `8080`) |
| `JWT_KEY` | Symmetric key for JWT signing (set a long secret in real deployments) |

Example:

```bash
copy .env.example .env   # Windows
# cp .env.example .env   # macOS / Linux
```

### Useful commands

| Goal | Command |
|------|---------|
| Run in background | `docker compose up --build -d` |
| Follow logs | `docker compose logs -f` |
| Stop | `docker compose down` |
| Stop and **delete** SQLite data | `docker compose down -v` |

### Notes

- The API container sets `DOTNET_RUNNING_IN_CONTAINER`; HTTPS redirection is skipped so HTTP behind nginx works as expected.
- Swagger is available in **Development** when you hit the API directly; with the default compose file only the **web** port is published, so use local `dotnet run` if you need Swagger on the host.

---

## Configuration (overview)

| Key / env | Description |
|-----------|-------------|
| `ConnectionStrings:Default` | SQLite connection string (default `Data Source=app.db` locally; under Docker: `Data Source=/data/app.db`) |
| `Jwt:Key` / `Jwt__Key` | JWT signing key (**required**; use a strong secret in production) |
| `Jwt:Issuer`, `Jwt:Audience` | JWT metadata |
| `ADMIN_USERNAME`, `ADMIN_PASSWORD` | Seed admin user (defaults: `admin` / `passwordTestAdmin123` if unset) |

---

## Security

- Replace **demo credentials** and **JWT keys** before any public or production use.
- Restrict CORS and origins if you deploy behind a specific domain.

---

## License

Add a `LICENSE` file in the repository if you want to specify terms (e.g. MIT).
