# Сервис управления напоминаниями

## Аналитика проекта

- [Обзор проекта](docs/01-project-overview.md)
- [Требования к первой версии](docs/02-requirements.md)
- [Архитектура](docs/03-architecture.md)
- [Модель данных](docs/04-data-model.md)
- [Контракты API](docs/05-api-contracts.md)

## Служебное API и фоновые задачи

Для служебных запросов DeliveryWorker нужен HTTPS и заголовок `Authorization: Bearer <ключ>`.
На API задайте `DeliveryWorker__ServiceKey`, а при ротации добавьте старый ключ в
`DeliveryWorker__PreviousServiceKey`. Оба значения передаются через секретную конфигурацию.

API проверяет наступившие сроки каждые 5 секунд и запускает очистку раз в сутки.
Интервалы можно переопределить через `BackgroundTasks__SchedulingInterval`,
`BackgroundTasks__CleanupInterval` и `BackgroundTasks__CleanupRetryInterval`.
Срок захвата задаётся через `DeliveryWorker__LeaseDuration`, интервалы повторов —
через `DeliveryWorker__RetryIntervals__0`, `DeliveryWorker__RetryIntervals__1` и далее.
Все значения интервалов задаются в формате .NET TimeSpan, например `00:05:00`.

## Запуск DeliveryWorker

Перед запуском задайте `DeliveryWorker__ApiBaseAddress` с HTTPS-адресом API,
`DeliveryWorker__ServiceKey` с текущим служебным ключом API и `Telegram__BotToken`
с токеном бота K.Alert. Ключ и токен передаются через секретную конфигурацию окружения.

```sh
dotnet run --project backend/src/ReminderService.DeliveryWorker
```

По умолчанию `DeliveryWorker__MaxConcurrency` равен 1. Тайм-ауты и интервалы
читаются из секции `DeliveryWorker` в формате .NET TimeSpan. После сетевого сбоя
или ответа 5xx при передаче результата Worker повторяет запрос через 5 секунд
(`DeliveryWorker__ResultRetryDelay`), после 401 — через 30 секунд
(`DeliveryWorker__UnauthorizedRetryDelay`).

Worker рассчитывает остаток захвата по заголовку `Date` ответа API на `claim`.
Если используется обратный прокси, сохраните исходный `Date` от API.
При отсутствии заголовка в непустой выдаче Worker пропускает отправку.
После истечения захвата API сможет выдать задания снова.

## Docker Compose

[Запуск API, PostgreSQL и DeliveryWorker](docs/deployment.md)

## Проверки backend

Из корня репозитория с установленным SDK .NET 10:

```sh
dotnet test backend/ReminderService.sln --configuration Release
```

GitHub Actions проверяет пробелы и окончания строк в C#, собирает решение
и запускает NUnit-тесты для pull request и пушей в `main`, `develop` и
`dev/backend`. Имя проверки — **Backend checks**.

## Форматирование

В Rider выберите профиль `Built-in: Full Cleanup` в Reformat and Cleanup.
Хук pre-push и Backend CI проверяют результат тем же профилем через JetBrains CLI.
Версия CLI закреплена в `dotnet-tools.json`. Для проверки из корня репозитория выполните

```sh
dotnet tool restore
dotnet tool run jb -- cleanupcode backend/ReminderService.sln --profile="Built-in: Full Cleanup"
git diff
```

Команда изменяет файлы. Проверьте изменения и включите их в коммит.
Чтобы подключить хук, один раз после клонирования выполните

```sh
git config --local core.hooksPath .githooks
```
