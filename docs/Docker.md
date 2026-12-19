# Запуск сервера «СпейсВорк» в Docker

Окна программы запускаются в Windows через проект WinForms. Для этого Docker не нужен. В контейнере работает сервер API со своей базой SQLite. Данные в нём и в локальной базе Windows хранятся отдельно.

## Запуск в PowerShell

Откройте папку «Учебная практика», запустите Docker Desktop в режиме Linux и подготовьте файл настроек.

```powershell
if (-not (Test-Path -LiteralPath '.env')) {
    Copy-Item -LiteralPath '.env.example' -Destination '.env'
}
```

Для входа администратором задайте в `.env` свой `SPACEWORK_ADMIN_PASSWORD` длиной от 8 до 256 символов. При запуске сервер создаст пользователя `admin@spacework.local`, если администратора ещё нет. Смена значения в файле не меняет пароль существующей записи. Если оставить поле пустым, можно регистрировать клиентов. Файл `.env` не добавляйте в Git.

```powershell
docker compose config --quiet
docker compose up -d --build
docker compose ps
Invoke-RestMethod http://127.0.0.1:5048/health
```

После запуска сервер возвращает `status = ok`. Запросы можно проверить в [Swagger](http://127.0.0.1:5048/swagger). Если порт 5048 уже занят локальным API, смените `SPACEWORK_PORT` в `.env` и используйте новый порт в ссылках.

## Проверка сохранения данных

1. Зарегистрируйте клиента в Swagger через `POST /api/auth/register`.
2. Пересоздайте контейнер командой `docker compose up -d --force-recreate`.
3. После запуска войдите с теми же данными через `POST /api/auth/login`. В ответе должен быть токен.

База `/app/data/spacework.db` находится в томе `spacework_data`. Команда `docker compose down` остановит сервер и сохранит этот том.

## Что проверено на учебном ПК

Проверка конфигурации Compose прошла. Сервер собран для Linux x64. Отдельно в Windows проверен запуск опубликованного API. Ответили `/health` и Swagger, регистрация вернула 201, после перезапуска вход вернул 200, в каталоге было 8 мест.

Запустить контейнер на этом ПК не удалось. При пробном запуске Compose движок Docker Desktop вернул ошибку 500 на запрос `/_ping`. WSL сообщил, что запуск WSL 2 недоступен. Повторить диагностику можно в PowerShell.

```powershell
wsl --status
Get-CimInstance Win32_OptionalFeature -Filter "Name='VirtualMachinePlatform'" |
    Select-Object Name, InstallState
docker desktop status
docker version
```

Виртуализация процессора включена, но у компонента Windows «Платформа виртуальной машины» значение `InstallState = 2` ([компонент выключен](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-optionalfeature)). Для работы WSL 2 нужно включить этот компонент с правами администратора и перезагрузить ПК по [инструкции Microsoft](https://learn.microsoft.com/en-us/windows/wsl/troubleshooting). Настройки Windows при проверке не менялись.

В `.github/workflows/ci.yml` подготовлена проверка в GitHub Actions. На Windows она собирает решение и проверяет покрытие строк `SpaceWork.Core` тестами от 70 %. На Ubuntu собирает Docker-образ и проверяет вход после пересоздания контейнера. До публикации проекта эти задания в GitHub не запускались.
