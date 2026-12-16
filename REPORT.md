# Пояснительная записка к курсовому проекту

## «Cave Flight (FluppyBat) — браузерная многопользовательская аркада»

> **Как оформить:** вставьте ФИО, группу, преподавателя и учебное заведение на титульном листе,
> затем экспортируйте этот файл в DOCX/PDF (например, через VS Code + Markdown PDF или Pandoc).
> Диаграммы Mermaid рендерятся в VS Code, GitHub и на mermaid.live.

---

## Титульный лист

**Учебное заведение:** ______________________________

**Дисциплина:** ___________________________________

**Тема проекта:** «Cave Flight (FluppyBat) — браузерная многопользовательская аркада
с процедурными пещерами и лобби до 16 игроков»

**Выполнил(а):** __________________________________

**Группа:** _______________________________________

**Преподаватель:** ________________________________

**Год:** 2026

---

## Содержание

1. Введение
2. Информационно-аналитическая часть
3. Раздел 1. Тема проекта, описание и UML-диаграммы
4. Раздел 2. DDD-решение и предметная область
5. Раздел 3. Инфраструктура: Entity Framework Core, база данных, репозиторий
6. Раздел 4. API-служба и CRUD
7. Раздел 5. Web-интерфейс на Blazor
8. Заключение
9. Приложение А. Сетевой режим и сглаживание движения

---

## 1. Введение

**Цель проекта** — разработать веб-приложение на языке C#: браузерную аркаду с общим миром
и сетевыми лобби, а также полноценную серверную часть по схеме DDD
(web-API + Domain + Infrastructure) с REST CRUD и Blazor-интерфейсом.

**Задачи:**

1. Сформулировать тему и спроектировать структуру приложения в виде UML-диаграмм.
2. Выделить предметную область в отдельную библиотеку `Domain` без зависимостей от БД и ASP.NET.
3. Реализовать `Infrastructure`: EF Core, SQLite, `AppDbContext`, паттерн «Репозиторий».
4. Реализовать Web API с контроллерами и полным набором CRUD-операций.
5. Реализовать web-интерфейс в отдельном проекте с алиасом `.Front` на Blazor.
6. Обеспечить сетевую игру и устранить рывки в отображении соперников.
7. Подготовить отчётность по всем разделам.

**Практическая значимость.** Проект демонстрирует полный цикл разработки веб-приложения:
от предметной модели и базы данных до REST API, SPA-интерфейса и real-time взаимодействия
через SignalR.

---

## 2. Информационно-аналитическая часть

| Аналог | Что делает | Отличие нашей реализации |
|---|---|---|
| Flappy Bird | одиночная аркада с одной кнопкой | процедурные пещеры, 10 биомов, полигональные коллизии, сетевые лобби |
| Agar.io / Slither.io | массовый real-time мультиплеер | небольшой общий мир на 16 игроков, лобби с паролем и хостом, раундовая модель |
| Kahoot! | комнаты по коду, ведущий | игровой процесс в реальном времени, а не викторина; роль хоста передаётся |
| Классические .NET CRUD-примеры | таблица + формы | тот же CRUD встроен в игровое приложение и используется Blazor-панелью |

**Ключевые отличия:**

- общий процедурный мир: сервер выдаёт `seed`, клиенты строят одинаковые препятствия;
- полигональные хитбоксы, автоматически построенные по спрайту;
- лобби по коду или названию, пароль хранится только как PBKDF2-хеш;
- разделение на слои Domain / Infrastructure / API / Front по принципам чистого кода;
- отдельный Blazor-клиент управляет теми же лобби через REST API.

**Вывод по разделу.** Существующие решения либо одиночные, либо слишком массовые и не имеют
учебной архитектуры. Наш проект сочетает компактный реальный мультиплеер с полноценным
DDD-решением и CRUD-интерфейсом.

---

## 3. Раздел 1. Тема проекта, описание и UML-диаграммы

### 3.1. Описание программного продукта

Cave Flight — браузерная аркада. Игрок управляет летучей мышью, которая летит вправо сквозь
процедурные пещеры. Управление — Пробел или левая кнопка мыши. Предусмотрены:

- одиночный режим;
- сетевые лобби до 16 игроков (создание, вход по коду или названию, пароль);
- выбор сложности и биома хостом;
- таблица результатов за раунд и накопительно;
- зрительский режим после гибели;
- удержание места 60 секунд после обрыва связи.

### 3.2. Диаграмма использования (Use Case)

```mermaid
flowchart LR
    Player([Игрок])
    Host([Хост лобби])
    Admin([Администратор])

    Player --> UC1[Играть в одиночку]
    Player --> UC2[Создать лобби]
    Player --> UC3[Войти по коду]
    Player --> UC4[Войти по названию]
    Player --> UC5[Летать и набирать очки]
    Player --> UC6[Смотреть результаты]

    Host --> UC2
    Host --> UC7[Запустить раунд]
    Host --> UC8[Изменить сложность и биом]
    Host --> UC9[Передать роль хоста]

    Admin --> UC10[Просмотр списка лобби]
    Admin --> UC11[Создать/изменить/удалить лобби через Blazor]
```

### 3.3. Диаграмма деятельности (Activity)

```mermaid
flowchart TD
    A([Открыть приложение]) --> B{Есть код в ссылке?}
    B -- Да --> C[Ввести никнейм]
    B -- Нет --> D{Создать или войти?}
    D -- Создать --> E[Ввести название, пароль, ник]
    D -- Войти --> F[Ввести код/название, пароль, ник]
    C --> G[Подключиться к хабу]
    E --> G
    F --> G
    G --> H{Успешно?}
    H -- Нет --> I[Показать ошибку] --> D
    H -- Да --> J[Лобби: ожидание]
    J --> K{Вы хост?}
    K -- Да --> L[Настроить сложность и биом]
    L --> M[Нажать СТАРТ]
    K -- Нет --> N[Ждать старта]
    M --> O[Раунд: полёт, препятствия, очки]
    N --> O
    O --> P{Столкновение?}
    P -- Да --> Q[Режим зрителя]
    P -- Нет --> O
    Q --> R{Все погибли?}
    R -- Нет --> O
    R -- Да --> S[Таблица результатов]
    S --> J
```

### 3.4. Диаграмма возможностей (компонентная)

```mermaid
flowchart LR
    subgraph Client[Клиент]
        Game[HTML5 Canvas игра]
        Blazor[Blazor WASM .Front]
    end

    subgraph API[SQFLUPPY2 Web API]
        Ctrl[LobbiesController CRUD]
        Hub[GameHub SignalR]
        Registry[LobbyRegistry]
        Hasher[PBKDF2 Hasher]
    end

    subgraph Domain[SQFLUPPY2.Domain]
        Entities[Lobby / LobbyPlayer / LobbySettings]
        RepoInterface[ILobbyRepository]
    end

    subgraph Infra[SQFLUPPY2.Infrastructure]
        DbContext[AppDbContext EF Core]
        Repo[LobbyRepository]
    end

    DB[(SQLite fluppy.db)]

    Game -->|HTTP + WebSocket| Hub
    Blazor -->|REST| Ctrl
    Ctrl --> RepoInterface
    Hub --> Registry
    Registry --> Hasher
    Registry --> DbContext
    RepoInterface -.реализует.-> Repo
    Repo --> DbContext --> DB
    Ctrl --> Entities
    Domain --> Infra
```

### 3.5. Диаграмма классов (UML)

```mermaid
classDiagram
    class Lobby {
        +string Code
        +string Name
        +string NameKey
        +string? PasswordHash
        +string? PasswordSalt
        +string HostNickname
        +LobbyPhase Phase
        +int RoundNumber
        +int Seed
        +DateTimeOffset CreatedAt
        +DateTimeOffset UpdatedAt
        +List~LobbyPlayer~ Players
        +LobbySettings Settings
        +bool HasPassword
        +bool IsFull
        +int ConnectedCount
        +FindPlayer(nickname) LobbyPlayer
        +StartRound(seed)
        +RegisterDeath(player, score)
        +CheckRoundCompletion()
        +TransferHostIfNeeded()
    }

    class LobbyPlayer {
        +int Id
        +string LobbyCode
        +string Nickname
        +string? ConnectionId
        +bool IsAlive
        +int Score
        +int TotalScore
        +float X
        +float Y
        +DateTimeOffset? ReservedUntil
        +bool IsConnected
        +MarkDisconnected(now)
        +Reconnect(connectionId)
        +ResetForRound()
    }

    class LobbySettings {
        +int Id
        +string Difficulty
        +string BiomeMode
        +int BiomeIndex
        +bool IsValid()
        +Clone() LobbySettings
        +Apply(difficulty, biomeMode, biomeIndex)
    }

    class LobbyPhase {
        <<enumeration>>
        Waiting
        Playing
    }

    class ILobbyRepository {
        <<interface>>
        +GetAllAsync(ct)
        +GetByCodeAsync(code, ct)
        +GetByNameAsync(nameKey, ct)
        +AddAsync(lobby, ct)
        +UpdateAsync(lobby, ct)
        +DeleteAsync(code, ct)
    }

    Lobby "1" *-- "0..*" LobbyPlayer : игроки
    Lobby "1" *-- "1" LobbySettings : настройки
    Lobby --> LobbyPhase : фаза
    ILobbyRepository ..> Lobby : управляет
```

### 3.6. Описание классов

| Класс | Название поля | Тип данных | Примечание |
|---|---|---|---|
| `Lobby` | `Code` | `string` | первичный ключ, 6 символов |
| | `Name` | `string` | отображаемое название, 3–32 символа |
| | `NameKey` | `string` | нормализованное название, уникальный индекс |
| | `PasswordHash` | `string?` | PBKDF2-хеш, `null` если пароля нет |
| | `PasswordSalt` | `string?` | соль PBKDF2 |
| | `HostNickname` | `string` | текущий хост |
| | `Phase` | `LobbyPhase` | `Waiting` или `Playing` |
| | `RoundNumber` | `int` | номер текущего раунда |
| | `Seed` | `int` | seed процедурной генерации |
| | `CreatedAt` / `UpdatedAt` | `DateTimeOffset` | служебные метки времени |
| `LobbyPlayer` | `Id` | `int` | первичный ключ |
| | `LobbyCode` | `string` | внешний ключ на `Lobby` |
| | `Nickname` | `string` | до 16 символов |
| | `ConnectionId` | `string?` | идентификатор SignalR-соединения |
| | `IsAlive` | `bool` | жив ли игрок в раунде |
| | `Score` / `TotalScore` | `int` | очки за раунд и всего |
| | `X` / `Y` | `float` | нормализованные координаты 0..1 |
| | `ReservedUntil` | `DateTimeOffset?` | удержание места после обрыва |
| `LobbySettings` | `Id` | `int` | первичный ключ |
| | `Difficulty` | `string` | `easy` / `normal` / `hard` |
| | `BiomeMode` | `string` | `auto` / `fixed` |
| | `BiomeIndex` | `int` | 0..9, номер биома |

#### Свойства кратности

**`Lobby` → `LobbyPlayer`**

| Название | Кратность | Примечание |
|---|---|---|
| игроки лобби | `1 → 0..*` | композиция; при удалении лобби игроки удаляются каскадно |

**`Lobby` → `LobbySettings`**

| Название | Кратность | Примечание |
|---|---|---|
| настройки | `1 → 1` | композиция; настройки принадлежат только одному лобби |

**`Lobby` → `ILobbyRepository`**

| Название | Кратность | Примечание |
|---|---|---|
| доступ к хранилищу | `* → 1` | контроллер зависит от интерфейса, реализация подставляется DI |

### 3.7. Вывод по разделу

Тема раскрыта, структура спроектирована: выделены сущности, их связи и кратности, построены
диаграммы использования, деятельности, компонентная и классов. Модель покрывает одиночную игру,
сетевые лобби, роли хоста и результаты раундов.

---

## 4. Раздел 2. DDD-решение и предметная область

### 4.1. Структура решения

```
SQFLUPPY2.slnx
├── SQFLUPPY2.Domain           — библиотека классов (ядро)
├── SQFLUPPY2.Infrastructure   — библиотека классов (данные)
├── SQFLUPPY2                  — web-API + игровой клиент
├── SQFLUPPY2.Front            — Blazor WASM (алиас Front)
└── SQFLUPPY2.Tests            — xUnit
```

Правило зависимостей: `Domain` не ссылается ни на кого; `Infrastructure` ссылается на `Domain`;
`SQFLUPPY2` (API) ссылается на `Domain` и `Infrastructure`; `Front` знает только REST API.

### 4.2. Наполнение Domain

- `Entities/Lobby.cs` — корень агрегата: участники, настройки, фаза, бизнес-правила
  (`StartRound`, `RegisterDeath`, `CheckRoundCompletion`, `TransferHostIfNeeded`).
- `Entities/LobbyPlayer.cs` — участник: соединение, жизнь, очки, координаты, удержание места.
- `Entities/LobbySettings.cs` — сложность, режим и индекс биома, валидация.
- `Enums/LobbyPhase.cs` — состояние лобби.
- `Common/LobbyLimits.cs`, `Common/LobbyErrors.cs` — константы и коды ошибок.
- `Interfaces/ILobbyRepository.cs` — абстракция хранения (реализуется в Infrastructure).

### 4.3. Вывод по разделу

Предметная область изолирована от инфраструктуры и веб-фреймворка. Это позволяет тестировать
правила лобби без базы данных (что и делают xUnit-тесты) и менять хранилище, не трогая домен.

---

## 5. Раздел 3. Инфраструктура: EF Core, база данных, репозиторий

### 5.1. Выбор базы данных

Выбрана **SQLite**:

- не требует отдельного сервера и настройки — база лежит в файле `App_Data/fluppy.db`;
- полностью поддерживается EF Core и подходит для учебного проекта и локальной сети;
- транзакции и внешние ключи включены, данные переживают перезапуск;
- при необходимости легко заменить на PostgreSQL/SQL Server сменой провайдера.

### 5.2. Что такое ORM

**ORM (Object-Relational Mapping)** — слой, который сопоставляет классы C# таблицам БД, а свойства —
столбцам. EF Core:

1. строит модель по классам и конфигурации `OnModelCreating`;
2. переводит LINQ-запросы в SQL;
3. отслеживает изменения объектов (Change Tracking);
4. по `SaveChangesAsync()` формирует `INSERT/UPDATE/DELETE` и выполняет их в транзакции.

Пример из проекта:

```csharp
public async Task<IReadOnlyList<Lobby>> GetAllAsync(CancellationToken ct = default) =>
    await db.Lobbies
        .Include(l => l.Players)
        .Include(l => l.Settings)
        .AsNoTracking()
        .ToListAsync(ct);
```

### 5.3. Паттерн «Репозиторий»

Репозиторий скрывает детали EF Core за интерфейсом `ILobbyRepository`. Зачем нужен:

- контроллер не зависит от `DbContext` и не знает про SQL;
- логику хранения можно заменить или подменить в тестах;
- запросы переиспользуются и не дублируются по контроллерам;
- соблюдается принцип единственной ответственности.

Реализация — `SQFLUPPY2.Infrastructure/Repositories/LobbyRepository.cs`. Методы:
`GetAllAsync`, `GetByCodeAsync`, `GetByNameAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`.

Регистрация в DI (`Program.cs`):

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<ILobbyRepository, LobbyRepository>();
```

### 5.4. Единое хранилище: SQLite как источник истины

В приложении два потребителя данных с разными требованиями:

- **REST-контроллер** работает с лобби как с обычной записью БД;
- **SignalR-хаб** обновляет позиции игроков 20 раз в секунду.

Держать их на разных хранилищах (SQLite + JSON-файл) нельзя: данные расходятся, а после
перезапуска одно из них отстаёт. Поэтому выбрана схема **write-through cache**:

| Слой | Роль | Время жизни |
|---|---|---|
| SQLite `App_Data/fluppy.db` | единственный источник истины | постоянно |
| `LobbyRegistry` (Singleton) | горячий кэш активных сессий для рассылки | пока жив процесс |

Правила:

1. Старт приложения — `LoadCache()` читает все лобби из БД в память.
2. Любое значимое изменение (`Create`, `Join`, `Leave`, `StartRound`, `SubmitDeath`,
   `UpdateSettings`, `TransferHost`) изменяет объект в кэше и сразу пишется в БД (`SaveLobby`).
3. Позиции игроков (`PlayerState`, 20 Гц) пишутся **только в память** и попадают в БД при гибели
   игрока или старте раунда — иначе SQLite не выдержит нагрузку.
4. CRUD из Blazor пишет через репозиторий и затем вызывает `LobbyRegistry.Refresh` / `Remove`,
   чтобы кэш не остался со старыми данными.

**Техническая тонкость.** `LobbyRegistry` — Singleton, а `AppDbContext` — Scoped и не
потокобезопасен. Поэтому реестр не хранит контекст, а получает `IServiceScopeFactory` и создаёт
короткоживущий scope на каждую запись:

```csharp
public LobbyRegistry(IServiceScopeFactory scopes, ILogger<LobbyRegistry> logger)
{
    _scopes = scopes;
    _logger = logger;
    LoadCache();
}

private void SaveLobby(Lobby lobby)
{
    using IServiceScope scope = _scopes.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // ... синхронизация графа и db.SaveChanges()
}
```

### 5.5. Вывод по разделу

Инфраструктура реализована на EF Core + SQLite, модель сконфигурирована (ключи, уникальный индекс
названия, каскадное удаление), применён паттерн «Репозиторий». API не зависит от конкретной БД.

---

## 6. Раздел 4. API-служба и CRUD

### 6.1. Что такое CRUD и как он связан с БД и контроллерами

**CRUD** — четыре базовые операции: Create, Read, Update, Delete. В ASP.NET Core контроллер
принимает HTTP-запрос, валидирует данные, вызывает метод репозитория, а тот через EF Core
обращается к таблицам. Ответ возвращается в JSON.

| HTTP | CRUD | Метод контроллера | Метод репозитория | Результат |
|---|---|---|---|---|
| `GET /api/lobbies` | Read all | `GetAll` | `GetAllAsync` | `200` + список |
| `GET /api/lobbies/{code}` | Read one | `GetByCode` | `GetByCodeAsync` | `200` / `404` |
| `GET /api/lobbies/by-name/{name}` | Read one | `GetByName` | `GetByNameAsync` | `200` / `404` |
| `POST /api/lobbies` | Create | `Create` | `AddAsync` | `201` + объект |
| `PUT /api/lobbies/{code}` | Update | `Update` | `UpdateAsync` | `200` / `404` / `409` |
| `DELETE /api/lobbies/{code}` | Delete | `Delete` | `DeleteAsync` | `204` / `404` |

### 6.2. Особенности реализации

- Код комнаты генерируется из алфавита без похожих символов (`ABCDEFGHJKLMNPQRSTUVWXYZ23456789`)
  и проверяется на уникальность.
- Пароль не хранится в открытом виде: PBKDF2-SHA256, 100 000 итераций, случайная соль.
- Название нормализуется (`NameKey`), поэтому «Пещера» и «ПЕЩЕРА» считаются одинаковыми.
- Валидация длины названия, никнейма и пароля возвращает коды ошибок (`invalid_name`,
  `name_taken`, `password_too_short` и т.д.).
- CORS разрешает запросы из Blazor WASM, который запущен на другом порту.

### 6.3. Вывод по разделу

Создан web-API с контроллером, который отражает все CRUD-операции и вызывает соответствующие
методы репозитория. Реализованы валидация, коды ошибок, хеширование паролей и CORS.

---

## 7. Раздел 5. Web-интерфейс на Blazor

### 7.1. Почему Blazor

- весь клиент пишется на C#, типы общие с сервером;
- WebAssembly-версия не требует перезагрузки страницы и работает как SPA;
- компонентная модель (`@page`, `@code`) упрощает динамическую загрузку контента;
- легко вызывать REST API через `HttpClient`/`System.Net.Http.Json`;
- один стек с backend, не нужно писать отдельный JS-клиент для админки.

### 7.2. Реализация

Проект **`SQFLUPPY2.Front`** (алиас `.Front`) содержит:

- `Pages/Home.razor` — панель управления лобби;
- `Services/LobbyApiClient.cs` — типизированный клиент REST API;
- `Models/LobbyDto.cs` — DTO и формы;
- `Layout/MainLayout.razor` — общий каркас и ссылка на игру.

Каждая CRUD-операция вызывается кнопкой:

- **Read all** — «Обновить список (GET)»;
- **Read one** — «Найти по коду (GET)» и «Найти по названию (GET)»;
- **Create** — форма и кнопка «Создать лобби (POST)»;
- **Update** — выбор строки «Изменить (PUT)», форма и «Сохранить изменения (PUT)»;
- **Delete** — кнопка «Удалить (DELETE)».

**Динамическая загрузка контента.** Blazor перерисовывает только изменившиеся части DOM:
после `await Api.GetAllAsync()` список обновляется без перезагрузки страницы; `IsLoading`
показывает состояние загрузки, `StatusMessage` — результат операции.

### 7.3. Вывод по разделу

Blazor-интерфейс визуально реализует все методы контроллера, обеспечивает динамическую загрузку
данных и не требует ручного управления DOM.

---

## 8. Заключение

В ходе работы:

1. Сформулирована тема и построены UML-диаграммы (использования, деятельности, компонентная,
   классов) с описанием полей, типов, примечаний и кратностей.
2. Создано DDD-решение: `Domain`, `Infrastructure`, web-API и `.Front`.
3. Подключены EF Core и SQLite, настроен `AppDbContext`, реализован паттерн «Репозиторий».
4. Разработан REST API с полным CRUD и валидацией.
5. Разработан Blazor-интерфейс, вызывающий все методы API.
6. Реализован сетевой режим SignalR и устранены рывки соперников за счёт повышения частоты
   обновлений, сглаживания и экстраполяции.

**Итог:** приложение собирается без предупреждений, тесты проходят (23/23), CRUD проверен
запросами, игра запускается на `http://localhost:5079`.

**Направления развития:** миграции EF вместо `EnsureCreated`, JWT-аутентификация,
горизонтальное масштабирование через Redis backplane, вынос live-состояния в отдельный сервис.

---

## Приложение А. Сетевой режим и сглаживание движения

### А.1. Как было

Клиент отправлял свою позицию раз в 100 мс (10 Гц), а соперники рисовались ровно в последней
полученной точке. Любой сетевой джиттер или потеря пакета приводили к «дёрганью» и подвисанию.

### А.2. Что изменено

1. Частота отправки повышена до 20 Гц (`REMOTE_SEND_INTERVAL_MS = 50`).
2. Каждый соперник хранит `renderY` (то, что рисуется) и `y` (последняя цель с сервера).
3. В каждом кадре `renderY` экспоненциально приближается к цели:
   `renderY += (targetY - renderY) * (1 - exp(-dt / 6))`.
4. Наклон крыла вычисляется по фактическому смещению на экране, а не по разнице двух пакетов.
5. Если пакеты не приходят дольше 150 мс, включается экстраполяция по сглаженной оценке
   вертикальной скорости (не более 250 мс), чтобы соперник не замирал.

### А.3. Почему это работает

Клиент перестаёт быть «заложником» момента прихода пакета: даже если пакеты приходят неравномерно,
экранная позиция меняется плавно. Дополнительная задержка минимальна (около 0,1 с), а визуальная
плавность возрастает кратно. Сервер при этом не меняет формат сообщений и не хранит историю —
нагрузка остаётся линейной.
