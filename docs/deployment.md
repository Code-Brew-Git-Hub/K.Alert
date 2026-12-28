# Развёртывание backend на одном хосте

Нужны Docker с Linux-контейнерами и Compose v2 с поддержкой scale и --wait.
На Windows используйте PowerShell и Git for Windows, на Linux нужны Bash и OpenSSL 3.
Запускайте команды из deploy. Храните каталог развёртывания на защищённом диске без общей синхронизации.

## Первый запуск

Выполните `./scripts/setup.ps1` на Windows или `bash scripts/setup.sh` на Linux.
Повторный запуск сохраняет созданные ключи и .env. Впишите токен бота одной строкой
в secrets/telegram_bot_token (UTF-8 без BOM), задайте BOT_USERNAME без @ и FRONTEND_URL в .env.
Не коммитьте эти файлы. Пустой токен останавливает запуск API.
Для проверки с фиктивным токеном до настройки бота используйте PowerShell 7
и `./scripts/smoke.ps1` с локальными сертификатами. Тест использует отдельный случайный проект,
порт 18081 и удаляет только его контейнеры и тома.

```sh
docker compose config -q
docker compose up -d --build --wait
docker compose ps -a
docker compose logs --tail 50 api worker
curl --cacert certificates/ca.crt https://localhost:8081/health/ready
```

Сначала стартует PostgreSQL 17. Контейнер migrator запускает API с --migrate,
применяет EF Core миграции и завершается с кодом 0. Затем стартуют API и два Worker.
При ошибке проверьте `docker compose logs migrator`. Перед обновлением сделайте резервную
копию БД. Для остановки используйте `docker compose down` без -v. Тома pgdata и keys
переживут пересоздание контейнеров. Не меняйте пароль в файле без изменения пароля роли
уже инициализированной БД. Сохраняйте резервные копии ключей Data Protection и БД отдельно.

## Сеть и TLS

По умолчанию опубликован только 127.0.0.1:8081. Порт 8443 служит для запросов
Worker к https://api:8443 с Bearer-ключом. Доступ к контроллерам определяется локальным
портом соединения, а не заголовком Host. /health/ready проверяет доступность таблицы
deliveries на обоих портах. /health/live доступен на публичном порту.
Worker и API выходят в интернет через разные сети. PostgreSQL доступен только API и migrator.
Не подключайте посторонние контейнеры к сетям проекта.

Локальные сертификаты действуют год. Для публичного HTTPS замените public.crt
(PEM с цепочкой) и public.key (PEM без пароля) парой для вашего домена,
задайте PUBLIC_BIND, PUBLIC_PORT и FRONTEND_URL. Для Telegram настройте webhook
на /api/v1/webhooks/telegram с секретом из secrets/telegram_webhook_secret.
Для обновления внутреннего сертификата сохраните старую пару api.crt и api.key
в защищённом месте вне каталога, затем снова запустите setup с исходным CA.
Закрытый ca.key никогда не монтируется, храните его офлайн.
Compose монтирует секреты как файлы. На Linux доступ ограничен каталогами режима 700,
на Windows ограничьте ACL учётной записью оператора. Файлы и том keys не зашифрованы
самим Compose. Для production используйте защищённое хранилище и отдельную роль БД
с минимальными правами для API вместо общей роли первоначального развёртывания.

## Хеширование паролей

API использует ASP.NET Core Identity. Значение `PasswordHashing:IterationCount` в `appsettings.json` задаёт число итераций PBKDF2 для новых паролей. По умолчанию используется 220 000 итераций. Если передать API переменную окружения `PasswordHashing__IterationCount` со значением ниже 220 000, запуск API завершится ошибкой.

## Управление нагрузкой

```sh
docker compose up -d --no-deps --scale worker=5 worker
docker compose logs -f worker
```

Для постоянного изменения задайте WORKERS в .env. MAX_CONCURRENCY задаёт от 1 до 10
одновременных доставок на процесс, по умолчанию 3. Общий предел равен произведению.
Учитывайте лимиты Telegram и возможность повторной отправки после сбоя.
LEASE_DURATION должен покрывать MinimumLeaseRemaining и ClaimRequestTimeout
(по умолчанию 90 и 15 секунд). EMPTY_POLL_DELAY задаёт паузу при пустой очереди.
Остальные параметры DeliveryWorkerOptions можно передать в worker.environment
как DeliveryWorker__TelegramSendTimeout и аналогичные переменные .NET.
Worker отмечает успешный опрос в /tmp/heartbeat. Если он не обновляется 6 минут,
проверка начинает выдавать ошибки. Для более длинных интервалов измените healthcheck.
Статус unhealthy сам по себе не перезапускает контейнер. На остановку выделено 105 секунд.

Для смены ServiceKey скопируйте delivery_service_key в previous_service_key,
замените delivery_service_key случайными 32 байтами в Base64Url без padding,
пересоздайте сначала API, потом Worker через `docker compose up -d --no-deps --force-recreate --wait api`
и аналогичную команду для worker. После проверки очистите previous_service_key
до пустого файла и пересоздайте API. Не удаляйте файл. При компрометации ключа
исключите период совместного действия ключей.
