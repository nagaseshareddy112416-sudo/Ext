# Reproduce API Reference (v1)

Base URL: `/api/v1` (Swagger UI available at `/swagger` in Development).
All tenant-scoped endpoints require `Authorization: Bearer <JWT>` and optionally `X-Organization-Id: <UUID>`.

## Endpoint Groups
- **Auth (`/api/v1/auth`)**: `POST /register`, `POST /login`, `POST /refresh`, `POST /logout`, `POST /verify-email`, `POST /forgot-password`, `POST /reset-password`, `GET /me`, `PUT /profile`, `GET /sessions`, `DELETE /sessions/{id}`
- **Organizations & Members (`/api/v1/organizations`)**: `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `GET /{id}/members`, `POST /{id}/invitations`, `GET /{id}/invitations`, `PUT /{id}/members/{memberId}`
- **Projects, Environments & Teams**: `/api/v1/projects`, `/api/v1/environments`, `/api/v1/teams`
- **Sessions (`/api/v1/sessions`)**: `GET /`, `GET /{id}`, `POST /`, `POST /{id}/events`, `POST /{id}/screenshots`, `POST /{id}/complete`, `POST /{id}/generate-bug`
- **Bugs (`/api/v1/bugs`)**: `GET /`, `GET /{id}`, `POST /`, `PUT /{id}/status`, `PUT /{id}/assign`, `POST /{id}/comments`
- **Developer Replay**: `POST /api/v1/bugs/{bugId}/replay`, `GET /api/v1/replays/{id}`
- **Breaker Engine**: `GET /api/v1/tests/presets`, `GET/POST /api/v1/test-suites`, `GET/POST /api/v1/test-runs`, `GET /api/v1/test-runs/{id}`, `GET /api/v1/test-runs/{id}/export`
- **Analytics & Notifications**: `GET /api/v1/analytics/dashboard`, `GET /api/v1/analytics/export-csv`, `GET /api/v1/notifications`, `PUT /api/v1/notifications/{id}/read`, `PUT /api/v1/notifications/read-all`
- **Audit & Health**: `GET /api/v1/audit`, `GET /health`, SignalR Hub `/hubs/notifications`
