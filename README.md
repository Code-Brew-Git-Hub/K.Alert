# K.Alert

**English** · [Русский](README.ru.md) · [Backend CI](https://github.com/Code-Brew-Git-Hub/K.Alert/actions/workflows/backend-ci.yml)

K.Alert is a team reminder service with Telegram delivery. The team owns the schedule and delivery history, so reminders remain available when their original author leaves.

**Project status — in active development.**

## Team

[Code&Brew](https://github.com/Code-Brew-Git-Hub) is building K.Alert for **SKB Kontur** as part of the Project Practicum course at Ural Federal University (UrFU).

| Team member | Role | GitHub |
| --- | --- | --- |
| Dmitry Maksim | Team Lead and Backend Developer | [@trydov1k](https://github.com/trydov1k) |
| Dmitry Aksenov | Frontend Developer | [@MATFIX-coder](https://github.com/MATFIX-coder) |
| Alexander Zolotukhin | Analyst | [@Alexandr2807](https://github.com/Alexandr2807) |
| Alexey Eremin | Designer | [@Alexey-Eremin-lalala](https://github.com/Alexey-Eremin-lalala) |

## How it works

Say a team renews a certificate every year. A member creates a recurring reminder and selects the connected chats. When the reminder is due, the scheduler records the occurrence and creates one delivery job per channel. If one chat receives the message and another does not, the team can see both outcomes in the history.

- The [API](backend/src/ReminderService.Api/) manages teams, roles, channels and schedules.
- [DeliveryWorker](backend/src/ReminderService.DeliveryWorker/) claims jobs for a limited time, sends Telegram messages and reports the results to the API.
- The [infrastructure layer](backend/src/ReminderService.Infrastructure/) uses EF Core and PostgreSQL 17.

## Run the tests

Install the .NET 10 SDK and run the following command from the repository root.

```sh
dotnet test backend/ReminderService.sln --configuration Release
```

## Run the backend with Docker Compose

Use Docker with Linux containers and Compose v2 with support for `scale` and `--wait`. Run the following steps from [deploy](deploy/).

1. Run `./scripts/setup.ps1` on Windows with PowerShell and Git for Windows, or `bash scripts/setup.sh` on Linux with Bash and OpenSSL 3.
2. Place the Telegram bot token on one line in `secrets/telegram_bot_token` (UTF-8 without BOM). Set `BOT_USERNAME` without the leading @ and `FRONTEND_URL` in `.env`. Keep local secrets out of Git.
3. Start the stack and check readiness.

```sh
docker compose config -q
docker compose up -d --build --wait
docker compose ps -a
curl --cacert certificates/ca.crt https://localhost:8081/health/ready
```

The migrator applies database migrations before the API and workers start. Check `docker compose logs migrator` if startup fails. Stop with `docker compose down` to retain the database volume. See the [deployment guide](docs/deployment.md) for Telegram webhooks, local tunnels and a smoke test with a dummy token.

## Worker configuration

For a standalone worker, set `DeliveryWorker__ApiBaseAddress` to the HTTPS API address. Supply `DeliveryWorker__ServiceKey` and `Telegram__BotToken` through secret configuration. Run from the repository root.

```sh
dotnet run --project backend/src/ReminderService.DeliveryWorker
```

The worker authenticates with a bearer key. During rotation the API can accept the previous key through `DeliveryWorker__PreviousServiceKey`. Preserve the API’s original HTTP `Date` header at the reverse proxy. The worker uses it to calculate the remaining lease and skips delivery if a nonempty claim response lacks this header.

The API checks schedules every five seconds and runs cleanup daily by default. The worker processes one job at a time by default. See the [Russian configuration notes](README.ru.md#служебное-api-и-фоновые-задачи) for intervals and retry settings.

## Documentation in Russian

[Overview](docs/01-project-overview.md) · [Requirements](docs/02-requirements.md) · [Architecture](docs/03-architecture.md) · [Data model](docs/04-data-model.md) · [API contracts](docs/05-api-contracts.md) · [Formatting](README.ru.md#форматирование)
