# BankOne — Bulk Payment / STP Platform

A white-label bulk-payment / straight-through-processing (STP) platform: JWT + OTP auth,
role-gated workflows (Customer / RM / Admin / Super Admin / Payment Team), a bulk-payment
submit → RM-approval → settlement pipeline, configurable charge/FX calculation, and
admin/reporting tooling. Core-banking, FX, and AML integrations are pluggable providers —
this repo ships mock implementations so the whole app runs with zero external dependencies
beyond a Postgres database.

Generalized from a real bank's STP system; every bank-specific integration (a core-banking
system + ESB middleware) was replaced with the pluggable provider interfaces below so a
real bank's adapter can be dropped in later without touching the rest of the app.

## Stack

- **Backend**: ASP.NET Core 8 + Dapper + Npgsql, deployed to Railway
- **Frontend**: React 19 + Vite, deployed to Vercel
- **Database**: Postgres on Neon

## Local development

### 1. Database

Point the backend at a Neon Postgres connection string (a dev branch is recommended so
local work doesn't touch a production database). Nothing else needs installing locally —
there's no docker-compose Postgres; Neon is used from day one, for dev and prod alike.

### 2. Backend

```bash
cd backend/src/GenericBank.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=...;Port=5432;Database=neondb;Username=...;Password=...;SSL Mode=Require;Trust Server Certificate=true"
dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 32)"
dotnet run
```

On first run, the backend applies all `backend/db/migrations/*.sql` scripts automatically
(via DbUp) and seeds two dev accounts if the `users` table is empty:

- `admin` / `Admin@12345` — SUPER_ADMIN
- `customer` / `Customer@12345` — CUSTOMER (linked to a mock core-banking customer with two
  seeded accounts)

Swagger UI is served at the API root (e.g. `http://localhost:5080/`). OTPs and all other
emails are printed to the console by default (`Smtp:Provider = "Console"`) — no SMTP
account is required to test locally. Switch to `"Smtp"` and fill in `Smtp:*` (via
user-secrets, never committed) to send real email.

To register an RM or Admin user for testing the approval workflow, log in as `admin` and
call `POST /api/auth/register` (or use the frontend's `/register` page).

### 3. Frontend

```bash
cd frontend
npm install
npm run dev
```

Copy `.env.example` to `.env.development` and point `VITE_API_URL` at your local backend
(defaults to `http://localhost:5080`).

## Architecture notes

- **Pluggable providers** (`backend/src/GenericBank.Api/Services/{CoreBanking,FxRate,Aml}`):
  `ICoreBankingProvider`, `IFxRateProvider`, `IAmlProvider` are implemented by mocks today
  (seeded fake accounts, static FX rates, a country-denylist AML check that runs live on
  every submission). A real bank's adapter implements the same interfaces and is swapped in
  via `Program.cs` DI registration — no other code changes needed.
- **Bulk payment lifecycle**: submit → AML/account checks → `AWAITING_APPROVAL` job +
  `PENDING` approval → RM approves/rejects → on approval, `BulkPaymentJobProcessor` resolves
  FX, calculates charges, checks balance, and submits each row to the core-banking provider
  → job becomes `COMPLETED`/`FAILED`. `AutoRejectBackgroundService` expires unactioned
  approvals after 72h (configurable); `BulkPaymentRecoveryWorker` resumes jobs stuck mid-processing.
- **Configurable, not hardcoded**: home/reference currency, approval expiry window, and the
  payment-team notification list all live in the `system_config` table (editable via the
  SuperAdmin UI), not in `appsettings.json` or compiled constants.
- **Secrets**: nothing real is ever committed. `appsettings.Example.json` and
  `.env.example` show every key with placeholder values; real values live in
  `dotnet user-secrets` locally and in Railway/Vercel environment variables in production.

## Known simplifications (v1)

These were deliberately deferred to get a working end-to-end app quickly — see
`docs/ARCHITECTURE.md` for the full reasoning:

- Document upload/download for bulk-payment supporting docs (schema exists, upload endpoint
  not yet wired).
- IP geolocation, real BIC directory data, and email delivery all default to no-op/console
  stand-ins, swappable via config/DI.
- Security-question-based recovery and CAPTCHA (present in the original reference system)
  were not ported — OTP-based recovery covers the same need.
- `maintenance_mode` in `system_config` is stored and toggleable but not yet enforced by
  any middleware.

## Deployment

- **Backend → Railway**: builds via `backend/Dockerfile` (SDK build stage → aspnet runtime
  stage; not yet build-tested locally — no Docker available in this environment, so verify
  it builds before your first Railway deploy). Set `ConnectionStrings__Postgres`,
  `Jwt__Secret`, `Jwt__Issuer`, `Jwt__Audience`, `Bank__DisplayName`, `Bank__HomeCurrency`,
  `Bank__ReferenceCurrency`, `Cors__AllowedOrigins__0` (your Vercel domain) as Railway
  service env vars. Railway injects `$PORT`; `Program.cs` binds Kestrel to it automatically.
- **Frontend → Vercel**: `vercel.json` is already set up with an SPA rewrite fallback for
  react-router-dom. Set `VITE_API_URL` to the Railway backend's public URL, `VITE_APP_NAME`
  to your bank's display name, as Vercel project env vars.
- **Database**: use Neon's pooled connection string (`-pooler` hostname) with `sslmode=require`.
