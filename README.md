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
