# ФизBuild

## Сборка

```bash
dotnet build src/Gateway
dotnet build src/Store
dotnet build src/Analyze
```

## Запуск

Каждую команду запустить в отдельном терминале

```bash
dotnet run --project src/Gateway
dotnet run --project src/Store
dotnet run --project src/Analyze
```

## Проверка здоровья

```bash
# Общий статус через Gateway
curl -i http://127.0.0.1:10000/health

# Каждый бизнес-сервис напрямую
curl -i http://127.0.0.1:10001/health
curl -i http://127.0.0.1:10002/health
```

Gateway по умолчанию ждёт ответ каждого сервиса до 2 секунд. Таймауты можно задать отдельно:

```bash
dotnet run --project src/Gateway -- \
  --Services:Store:TimeoutSeconds 3 \
  --Services:Analyze:TimeoutSeconds 4
```

## Запуск на других сокетах


```bash
dotnet run --project src/Store --no-launch-profile -- --urls http://127.0.0.1:11001
dotnet run --project src/Analyze --no-launch-profile -- --urls http://127.0.0.1:11002
```

Gateway по-прежнему слушает порт `10000`. Нужно указать новые адреса Store и Analyze в [src/Gateway/appsettings.json](src/Gateway/appsettings.json), в полях `Services:Store:BaseUrl` и `Services:Analyze:BaseUrl`, или переопределить их при запуске:

```bash
dotnet run --project src/Gateway -- \
  --Services:Store:BaseUrl http://127.0.0.1:11001 \
  --Services:Analyze:BaseUrl http://127.0.0.1:11002
```

Проверка:

```bash
curl -i http://127.0.0.1:10000/health
```

## Store

Store принимает файлы сдач, хранит их с метаданными и отдаёт по `submissionId`.

### API

Базовый адрес - `http://127.0.0.1:10001`.

- **`GET /health`** - проверяет, что Store отвечает. Возвращает `200 OK` и JSON `{"service":"Store","status":"ok"}`.

- **`POST /submissions`** - сохраняет сдачу.
  - Тело запроса имеет формат `multipart/form-data` и содержит три поля:
    - `studentId` - идентификатор студента, от 1 до 128 символов.
    - `assignmentId` - идентификатор задания, от 1 до 128 символов.
    - `file` - один файл с именем до 255 символов.
  - Store считает SHA-256 по байтам файла. Для повтора должны совпасть четыре значения: `studentId`, `assignmentId`, имя файла и SHA-256.
  - `201 Created` - сохранена новая сдача. JSON содержит `submissionId` (номер сдачи) и `artifactUrl` (путь для скачивания).
  - `200 OK` - файл с тем же именем и хешем уже сохранён для этого студента по этому заданию. JSON содержит прежние `submissionId` и `artifactUrl`.
  - `400 Bad Request` - форма повреждена, обязательное поле отсутствует или передано неверно.
  - `413 Payload Too Large` - файл или всё тело запроса превышает свой лимит.
  - `415 Unsupported Media Type` - сервер не получил корректный `Content-Type: multipart/form-data`.
  - `500 Internal Server Error` - возможен при необработанном сбое, например при ошибке базы во время записи.

- **`GET /submissions?assignmentId=lab-2`** - выдаёт сдачи по заданию. В URL требуется один непустой `assignmentId` длиной до 128 символов.
  - `200 OK` - массив объектов с полями `submissionId`, `studentId`, `assignmentId`, `fileName` и `submittedAt`. Байты файлов скачиваются отдельным запросом. Если сдач нет, массив пустой (`[]`).
  - `400 Bad Request` - параметр пропущен, пуст, указан несколько раз или некорректен.

- **`GET /submissions/{submissionId}/artifact`** - скачивает файл по номеру сдачи. Пример пути: `/submissions/1/artifact`.
  - `200 OK` - байты файла с типом `application/octet-stream` и именем для скачивания.
  - `404 Not Found` - сдача с таким номером не найдена.

- **`GET /assignments`** - возвращает `200 OK` и JSON-массив уникальных идентификаторов заданий, по которым есть сдачи. Если сдач ещё нет, вернётся `[]`.

### Загрузка и скачивание файла

Пример создания файла и отправки в Store:

```bash
demo_dir=$(mktemp -d)
printf 'Hello from PhysBuild\n' > "$demo_dir/work.txt"
curl -i http://127.0.0.1:10001/submissions \
  -F 'studentId=masha' \
  -F 'assignmentId=lab-2' \
  -F "file=@$demo_dir/work.txt"
```

Пример тела ответа:

```json
{"submissionId":1,"artifactUrl":"/submissions/1/artifact"}
```

При повторе того же запроса Store возвращает `200 OK` с тем же телом ответа. Если первый ответ потерялся, повтор позволяет получить номер сохранённой сдачи. Для скачивания используется путь `artifactUrl` из ответа:

```bash
curl http://127.0.0.1:10001/submissions/1/artifact -o "$demo_dir/downloaded.txt"
cmp "$demo_dir/work.txt" "$demo_dir/downloaded.txt"
curl 'http://127.0.0.1:10001/submissions?assignmentId=lab-2'
curl http://127.0.0.1:10001/assignments
```

### База данных

На порту `10001` нужно запустить **один** экземпляр Store с выбранной базой. SQLite и DuckDB работают внутри процесса Store. PostgreSQL запускается отдельным процессом. Store создаёт таблицу сдач при старте.

#### SQLite и DuckDB

SQLite используется по умолчанию. Выбрать базу и путь к файлу можно явно:

```bash
dotnet run --project src/Store -- --Store:Provider Sqlite --Store:DatabasePathOrConnection store.db
dotnet run --project src/Store -- --Store:Provider DuckDb --Store:DatabasePathOrConnection store.duckdb
```

Относительные пути отсчитываются от `src/Store`. Если опустить путь, SQLite использует `store.db`, а DuckDB - `store.duckdb`.

#### PostgreSQL

Пример для Linux с подключением по TCP к `127.0.0.1:55432` без пароля. Команды выполняются из-под обычного пользователя.

```bash
pg_install=/path/to/postgresql/install
pg_local=$(mktemp -d)

"$pg_install/bin/initdb" -D "$pg_local/data" --auth=trust
"$pg_install/bin/pg_ctl" -D "$pg_local/data" -l "$pg_local/postgres.log" \
  -o "-h 127.0.0.1 -p 55432" start
"$pg_install/bin/createdb" -h 127.0.0.1 -p 55432 physbuild

dotnet run --project src/Store -- --Store:Provider Postgres \
  --Store:DatabasePathOrConnection "Host=127.0.0.1;Port=55432;Database=physbuild;Username=$(id -un)"
```

### Лимиты загрузки

Store по умолчанию принимает файл до 5120 КиБ и тело запроса до 6144 КиБ. Значения из `src/Store/appsettings.json` можно переопределить:

```bash
dotnet run --project src/Store -- --Store:MaxFileSizeKiB 2048 --Store:MaxRequestBodySizeKiB 3072
```

## Analyze

Analyze проверяет файлы из Store и хранит один отчёт на сдачу.

### API

Базовый адрес - `http://127.0.0.1:10002`. В путях ниже `submissionId` - числовой номер сдачи, который возвращает Store.

- **`GET /health`** - проверяет, что Analyze отвечает. Возвращает `200 OK` и JSON `{"service":"Analyze","status":"ok"}`.

- **`POST /reports/{submissionId}`** - запускает проверку. Номер сдачи передаётся в пути, тело запроса пустое.
  - `200 OK` - возвращает сохранённый отчёт. Если отчёта ещё нет, Analyze скачивает файл через `GET /submissions/{submissionId}/artifact` в Store, проверяет его и сохраняет результат.
  - `404 Not Found` - Store не нашёл сдачу с таким номером.
  - `503 Service Unavailable` - Analyze не смог скачать файл, например Store недоступен или истёк таймаут.

- **`GET /reports/{submissionId}`** - читает отчёт из базы Analyze.
  - `200 OK` - возвращает сохранённый отчёт.
  - `404 Not Found` - для этой сдачи ещё нет отчёта.

При необработанной ошибке сервера, например при сбое базы отчётов, возможен `500 Internal Server Error`.

### Проверка файла и формат отчёта

Файл с расширением `.zip` проходит проверку, если архив открывается и содержит хотя бы один файл ненулевого размера. Для остальных файлов достаточно одного байта. Код из сдачи не запускается.

Пример отчёта для непустого файла:

```json
{
  "submissionId": 1,
  "success": true,
  "details": "The file is not empty.",
  "status": "passed"
}
```

`success` и `status` показывают результат проверки, а `details` объясняет его. Если файл не прошёл проверку, API всё равно возвращает `200 OK` с отчётом, в котором `success: false` и `status: "failed"`.

### Пример запросов для сдачи №1

```bash
curl -X POST http://127.0.0.1:10002/reports/1
curl http://127.0.0.1:10002/reports/1
```

### Подключение к Store

По умолчанию Analyze скачивает файлы из Store на `http://127.0.0.1:10001` и ждёт до 5 секунд. Адрес задаётся в `Analyze:StoreBaseUrl`, время ожидания - в `Analyze:StoreTimeoutSeconds`.

```bash
dotnet run --project src/Analyze -- --Analyze:StoreTimeoutSeconds 10
```

### База отчётов

Команды запускаются из корня репозитория по одной. По умолчанию Analyze использует SQLite с файлом `src/Analyze/reports.db`.

```bash
dotnet run --project src/Analyze
dotnet run --project src/Analyze -- --Analyze:Provider DuckDb --Analyze:DatabasePathOrConnection reports.duckdb
dotnet run --project src/Analyze -- --Analyze:Provider Postgres \
  --Analyze:DatabasePathOrConnection "Host=127.0.0.1;Port=55432;Database=physbuild_reports;Username=$(id -un)"
```

Относительные пути SQLite и DuckDB отсчитываются от `src/Analyze`. Для примера с PostgreSQL подходит локальный сервер, запущенный в разделе Store. База отчётов создаётся командой `"$pg_install/bin/createdb" -h 127.0.0.1 -p 55432 physbuild_reports`.
