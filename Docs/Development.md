# Ashen Front · Путеводитель разработчика

[Старт](../HANDOFF.md) · [Дизайн](Game-Design.md) · [Арт](../ArtSource/README.md) · [Проверки](QA-and-Fixes.md) · [План](Roadmap.md)

Сверено с рабочей папкой 15.12.2026. В путях без диска отсчёт от корня проекта. Фактическое поведение определяют код, сериализованные настройки и сохранение конкретной кампании. При расхождении с документом воспроизвести случай и уточнить соответствующий раздел.

## Сначала сохранить рабочее состояние

На машине автора проект находится в `E:\LAB\W10\Ashen Front`. Имя от шаблона `Game Lab` ещё может встречаться в служебных файлах. Для чтения состояния в PowerShell от владельца папки достаточно следующих команд.

```powershell
Set-Location -LiteralPath 'E:\LAB\W10\Ashen Front'
git status --short --branch
git ls-files --stage
git submodule status
git -C Packages/com.othergames.voxer rev-parse HEAD
git -C Packages/com.othergames.voxer status --short
git -C Packages/com.othergames.voxer diff --stat
```

- Основная ветка `main` в [Ashen Front](https://github.com/nynenadoblat/Ashen-Front). В первом коммите игровые исходники, сцены, настройки, манифесты, арт, документация и ссылка на отдельный репозиторий Voxer. Доступ к обоим репозиториям проверять отдельно.
- [Voxer](../Packages/com.othergames.voxer/package.json) встроен в `Packages/com.othergames.voxer`. Адрес в `.gitmodules` — `https://github.com/OtherGames/Voxer.git`. Закреплённый и фактически открытый коммит `603f915a72b50268bf5c80bfecd25416ddd2a6d4`. В исходной папке присутствуют **13 локально изменённых файлов .mat**. Различия версий сериализации и параметров рендера сохранены в [патче](Voxer-Unity6.patch). Его применение к чистым копиям этих 13 файлов с LF проверено по SHA-256. Git может показывать `modified content` у сабмодуля после восстановления. Перед дальнейшими правками сверяйте фактическую разницу.
- Перед переносом или чисткой проверить резервную копию `Assets` со всеми `.meta`, `ProjectSettings`, `Packages` с манифестами, полным рабочим деревом Voxer и его правками, `ArtSource`, `Docs`, корневых документов и служебных файлов Git. Для сохранения истории и связи сабмодуля важен также корневой `.git/modules`. `Library`, `Temp` и генерируемые проекты IDE не заменяют исходники. Прогресс игрока хранится отдельно.
### Новая копия из Git

Только при **новом клонировании** из родительской папки без каталога `Ashen Front`. Выполнить до открытия Unity. В текущем проекте автора повторять не нужно. Патч восстанавливает рабочие материалы без изменения коммита в репозитории Voxer.

```powershell
git clone --branch main https://github.com/nynenadoblat/Ashen-Front.git 'Ashen Front'
if ($LASTEXITCODE -ne 0) { throw 'Не удалось клонировать Ashen Front' }
Set-Location -LiteralPath 'Ashen Front'
git -c core.autocrlf=false submodule update --init --recursive
if ($LASTEXITCODE -ne 0) { throw 'Проверьте доступ к Voxer и закреплённую ревизию' }
$patch = Join-Path $PWD 'Docs/Voxer-Unity6.patch'
git -C Packages/com.othergames.voxer -c core.autocrlf=false apply --check $patch
if ($LASTEXITCODE -ne 0) { throw 'Проверьте версию Voxer и наличие локальных изменений' }
git -C Packages/com.othergames.voxer -c core.autocrlf=false apply $patch
if ($LASTEXITCODE -ne 0) { throw 'Не удалось восстановить материалы' }
```

Настройка `core.autocrlf=false` действует только на указанные команды. В историческом снимке исходников часть остальных файлов Voxer имеет окончания строк Windows. После клонирования с LF их побайтовые суммы могут отличаться.

### Проверка после переноса

В [реестре SHA-256 от 15 декабря](Checks/2026-12-15-sources.sha256) 1069 файлов текущей рабочей копии. Включены `Assets`, `Packages` с локальными файлами Voxer, `ProjectSettings`, `ArtSource` без его инструкции, `.gitmodules` и `.gitignore`. Пути относительные. Метаданные репозиториев, кэши, документы передачи и прогресс игрока в эту сверку не входят. Реестр позволяет обнаружить изменения. Для восстановления понадобятся сами файлы.

В PowerShell из корня проекта до открытия копии в Unity можно проверить наличие и содержимое файлов. Команды только читают данные. Добавленные после снимка файлы этот способ не перечислит. При отличиях проверить, были ли они намеренными, включая смену окончаний строк.

```powershell
$root = (Get-Location).Path
$changes = @(
    foreach ($line in Get-Content -LiteralPath 'Docs/Checks/2026-12-15-sources.sha256' -Encoding utf8) {
        if ($line -cnotmatch '^([0-9a-f]{64})  (.+)$') { throw "Некорректная строка $line" }
        $name = $Matches[2]
        $expected = $Matches[1]
        $path = Join-Path $root $name
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { "Нет файла $name" }
        elseif ((Get-FileHash -Algorithm SHA256 -LiteralPath $path -ErrorAction Stop).Hash -ne $expected) { "Изменён $name" }
    }
)
$changes
"Расхождений — $($changes.Count)"
```

### Происхождение проекта

| Источник | Роль |
| --- | --- |
| `E:\LAB\W10\Template By Codex` | Исходное имя шаблона перед переименованием. В шаблоне уже была Unity 6, патч 6000.6.2f1. Для продолжения нужен текущий Ashen Front |
| `E:\Voxer Devground` | Самостоятельный исходный проект автора на Unity 2022.3.62f3 и URP 14. Использовался как технический ориентир. Оставлять отдельно |
| `E:\LAB\W10\Escape from Slavery` | Действующий пример интеграции Voxer в Unity 6 через пакет-сабмодуль. Оттуда взята схема подключения и сверена ревизия |
| [ArtSource](../ArtSource/README.md) | Редактируемые библиотеки Blender и скрипты проекта. Готовые ресурсы уже в [Resources](../Assets/Ashen/Resources) |

Для работы с игрой исходная папка шаблона и два соседних проекта не требуются. При первом импорте системе пакетов может потребоваться доступ к реестру Unity и Git-зависимостям.

## Редактор и сцена

- [Версия](../ProjectSettings/ProjectVersion.txt) — Unity **6000.6.9f1** (`8c45277fb9c5`). Локальный редактор `C:\Program Files\Unity\Hub\Editor\6000.6.9f1\Editor\Unity.exe`. Для этой установки найдены модули Windows и WebGL. Android и iOS для неё не обнаружены. Для обычной проверки достаточно Play Mode.
- [Настройки сборки](../ProjectSettings/EditorBuildSettings.asset) содержат одну активную сцену [Assets/Scenes/Ashen Front.unity](../Assets/Scenes/Ashen%20Front.unity). Открыть её, проверить ссылку `FrontGame.Rules` на [Balance.asset](../Assets/Ashen/Balance.asset), дождаться завершения компиляции. В сцене уже есть камера и свет. `FrontGame.Awake` требует `Camera.main` и `EventSystem` с `InputSystemUIInputModule`. Рельеф, войска, город и Canvas формируются во время игры. `SampleScene.unity` осталась от шаблона.
- [Настройки проекта](../ProjectSettings/ProjectSettings.asset) задают `DefaultCompany`, `Ashen Front`, `com.ashenfront.game` для Android, iPhone и Standalone, автоматический поворот и новый Input System. До публикации проверить идентификаторы и влияние их изменения на уже записанный прогресс.
- [Манифест](../Packages/manifest.json) и [зафиксированные зависимости](../Packages/packages-lock.json) содержат URP 17.6.0, Input System 1.20.1, uGUI 2.6.0, Burst 2.0.0, Collections 6.6.0, Mathematics 1.4.0 и AI Navigation 2.0.16. `com.iterum.log` закреплён на Git-ревизии из манифеста.
- [FrontSetup.cs](../Assets/Ashen/Editor/FrontSetup.cs) и пункт **Ashen Front → Подготовить игровую сцену** предназначены для восстановления. Команда подготавливает ресурсы TMP, шрифт, материал и баланс при их отсутствии, создаёт или открывает сцену, перезаписывает список сцен сборки, задаёт продукт, ориентации и размеры окна. Для открытия готового проекта эту команду пропустить.

## Где меняется каждая система

Весь собственный игровой C# находится в [Assets/Ashen](../Assets/Ashen). Несколько классов разделены на файлы через `partial`. При поиске метода полезно искать по имени во всей папке.

| Область | Начать здесь | Что учитывать |
| --- | --- | --- |
| Цикл игры | [FrontGame](../Assets/Ashen/Core/FrontGame.cs), [Operations](../Assets/Ashen/Core/Operations.cs), [CityView](../Assets/Ashen/Core/CityView.cs) | `Phase` 0 — меню, 1 — бой, 2 — отчёт, 3 — кампания. Личная защита — `Escorting` в фазе 1. Вид Причала относится к кампании |
| Правила матча | [BattleRules](../Assets/Ashen/Core/BattleRules.cs), [Match](../Assets/Ashen/Core/Match.cs) | В сцене используются значения ассета. Изменение только значений по умолчанию C# может сказаться на диагностике, оставив обычный бой прежним |
| Движение | [Marching](../Assets/Ashen/Core/Marching.cs) | `Routes.Fill`, пространственная сетка `Partition` и параллельный `MoveLine`. Добытчики перемещаются отдельно через `Match.Haul` |
| Рельеф | [Valley](../Assets/Ashen/Terrain/Valley.cs), [ValleyDetail](../Assets/Ashen/Terrain/ValleyDetail.cs), [AshenTalus](../Assets/Ashen/Resources/AshenTalus.shader) | Сетка Voxer, биомы, декор и разметка. Статичные ориентиры и визуальные позиции войск зависят также от FieldView |
| Отрисовка | [FieldView](../Assets/Ashen/Core/FieldView.cs), [Forge](../Assets/Ashen/Resources/Forge.shader), [GroundInk](../Assets/Ashen/Resources/GroundInk.shader) | `Resources.Load`, чтение мешей, `ForgeActors`, `Graphics.RenderMeshInstanced`, группы движения, наземные отметки и эффекты |
| Карта и противник | [CampaignState](../Assets/Ashen/Core/CampaignState.cs), [WarCouncil](../Assets/Ashen/Core/WarCouncil.cs) | `Map` хранит узлы и соседство. `EnemyPlan`, `EnemyOpening`, экономика, связи со столицей, прогноз и ответ ИИ |
| Казна, база, гарнизон | [CapitalWorks](../Assets/Ashen/Core/CapitalWorks.cs), [GarrisonChoice](../Assets/Ashen/Core/GarrisonChoice.cs) | Старые улучшения связаны с новыми постройками. Применение бонусов и размещение гарнизона проверять также в `Match.Deploy` |
| Перевозки | [Trade](../Assets/Ashen/Core/Trade.cs), [EscortBattle](../Assets/Ashen/Core/EscortBattle.cs) | `Freight`, склады, запас движения, очередь налётов, волны, команды, исход |
| Сохранения | [CampaignStore](../Assets/Ashen/Core/CampaignStore.cs), [Operations](../Assets/Ashen/Core/Operations.cs) | Ротация копий, целостность, предупреждения, повтор записи |
| Звук | [FrontSound](../Assets/Ashen/Sound/FrontSound.cs), [FoundryScore](../Assets/Ashen/Sound/FoundryScore.cs) | Синтез клипов и музыка. Проверять повторный вход в матч и одновременные события |
| Инструменты | [Editor](../Assets/Ashen/Editor) | Команды меню и проверки. Сценарии, ожидаемые результаты и ограничения перечислены в [QA](QA-and-Fixes.md) |

### Canvas и ввод

[FrontHud](../Assets/Ashen/UI/FrontHud.cs) создаёт интерфейс uGUI с TMP. [FrontGlyph](../Assets/Ashen/UI/FrontGlyph.cs) отвечает за графические знаки. Экран, безопасные области и сенсорный ввод проверять на обеих ориентациях. Следить, чтобы касание UI не выбирало постройку под ним.

- [CommandPanel](../Assets/Ashen/UI/CommandPanel.cs) и [MatchReport](../Assets/Ashen/UI/MatchReport.cs) — боевые команды и отчёт. [GarrisonChoicePanel](../Assets/Ashen/UI/GarrisonChoicePanel.cs) — выбор пары зданий.
- [CampaignBoard](../Assets/Ashen/UI/CampaignBoard.cs), [Intelligence](../Assets/Ashen/UI/Intelligence.cs) и [CityPanel](../Assets/Ashen/UI/CityPanel.cs) — карта, сводка, сеть, база и технологии.
- [TradePanel](../Assets/Ashen/UI/TradePanel.cs), [ConvoyMap](../Assets/Ashen/UI/ConvoyMap.cs), [RaidChoice](../Assets/Ashen/UI/RaidChoice.cs), [EscortPanel](../Assets/Ashen/UI/EscortPanel.cs) — назначение маршрута, движение, выбор при налёте и личная защита.

## Инварианты симуляции

1. **Шаг и данные.** В `Balance.asset` установлены 20 Гц, лимит 120 бойцов на сторону, seed 24501, начальные 145 феррита, грузы 48 и 30, радиус жилы 6, время захвата 7 с и `homeAdvantage = 2.1`. Бонусы кампании могут менять старт. Скорость меняет число шагов, визуализация интерполирует состояние. Игровую экономику хранить в симуляции.
2. **Память.** `Match` владеет постоянными `NativeArray` и реализует `IDisposable`. `Partition` строит список соседей, `MoveLine` читает снимок и пишет следующий буфер. Сохранить зависимость Jobs, завершение до чтения результатов и освобождение при перезапуске. Измерять стоимость на 100, 150 и 200 участниках, включая ожидание задач и GC.
3. **Идентификаторы.** Фракция 0 — Сёстры, 1 — Орки. У обычных бойцов шесть профилей на фракцию. Модель 6 — добытчик, для флагмана предусмотрен отдельный индекс 7. Штаб занимает 0, полевые постройки 01–08. Номер площадки нужен для восстановления гарнизона. Проверять все места индексации при расширении набора.
4. **Геометрия.** Voxer выполняет `BuildSmoothChunkMeshJob` для 4 × 8 ближних чанков по 16. Экземпляр `WorldGenerator` для генерации арены не создаётся. Используется его константа `SMOOTH_PAD`. Загрузки дальних колец нет. Движение задают четыре поля направлений для двух сторон и двух размеров, без индивидуальных NavMeshAgent. Один seed и биом пока не описывают новую топологию. Ограничения новой карты разобраны в [плане](Roadmap.md).
5. **Старт.** В быстром бою план выбирается случайно из трёх. Кампания учитывает регион, состояние снабжения и стратегию врага. `Operation` вызывает `Launch` с `Rules.seed + region.Seed` и `region.Biome`. Конструктор `Match` уже заполняет поля и создаёт войска. `Deploy` добавляет условия операции. Сопровождение и быстрый бой не должны получать обычные бонусы кампании.

## Один ход и его сохранение

`CampaignState.Map` использует постоянные индексы. **0** Причал · **1** Разлом · **2** Полюс · **3** Перевал · **4** Факел · **5** Шлак · **6** Рубеж · **7** Иней · **8** Каскад · **9** Горн · **10** Венец. Они участвуют в битовых масках, массивах, пути машины, бонусах и выборе миниатюр. Изменение порядка требует миграции.

1. В `Settle` вызывается `CampaignState.Finish`. Учитываются запасы, победа, регион, гарнизон, угроза и срок. При обычном исходе выполняется `Trade`, затем начисляется сумма, растёт `turn`, вызывается `EnemyTurn`. Отступление пропускает производство и движение машин, расходует ход и припасы.
2. `PendingTruck` удерживает выбор по очередному налёту. Оба варианта защиты приходят в `FinishRaid → ResolveRaid`. Продолжить оставшуюся часть пути можно только с сохранённым остатком движения. Повторная анимация, решение по налёту, изменение гарнизона и покупка в городе не дают нового хода. Очередь обработать по одной машине.
3. `CampaignStore` хранит в PlayerPrefs ключи `AshenFront.Campaign.v1.<team>.<slot>`, где `team` и `slot` принимают 0 или 1. Снимок содержит ревизию и состояние. JSON защищён контрольной суммой Hash128 от случайного повреждения. При первой записи создаются обе копии. Затем заменяется старая или испорченная. Покупка без хода тоже поднимает ревизию.
4. При одной исправной копии загружается она с предупреждением. Две непригодные копии вызывают ошибку с сохранением исходных данных. При неудачной записи проверить `PendingSave` и повторить сохранение. Не стирать PlayerPrefs и не менять префикс для обхода ошибки. Облачного восстановления нет.
5. Обычный матч не сохраняется посреди боя. Налёт сохраняется на развилке перед выбором способа защиты. Перезапуск во время личной обороны должен вернуть тот же груз и выбор. Не начислять заново результат предыдущего хода.

### Как изолировать проверки от прогресса владельца

Для разовых проверок логики использовать [встроенные команды Editor](QA-and-Fixes.md). Для автоматизированного прохода по UI доступен метод `FrontGame.UseTestSlot`, скомпилированный только в Editor. Вызвать на **активном** экземпляре после появления меню (`Phase == 0`), до `OpenCampaign`. Это API для тестового кода, отдельной кнопки в интерфейсе нет.

```csharp
// game — текущий экземпляр Ashen.FrontGame в меню.
// Сохранить prefix и передать его повторно при проверке перезагрузки.
#if UNITY_EDITOR
string prefix = "AshenFront.PlayCheck." + System.Guid.NewGuid().ToString("N");
game.UseTestSlot(prefix);
#endif
```

Выбрать фракцию через меню. При повторном входе в Play Mode снова задать тот же префикс до открытия карты. Для независимого сценария выделить другой. Тестовые ключи обслуживать только в своём префиксе. Копия папки проекта сама по себе не гарантирует изоляцию PlayerPrefs.

## Рабочие правила

Сначала найти аналогичный участок кода, воспроизвести поведение и проверить фактические API пакетов. Если нужен другой подход, записать техническую причину до реализации. Сохранять кодировку, BOM, окончания строк, русские подписи, GUID и `.meta`. Ошибки обязательных зависимостей показывать явно. Для изменений с ростом стоимости измерять корректность и нагрузку на размере игры. Перед долгой операцией определить необходимость и способ отмены конкретного запуска. Полная сборка WebGL — только по отдельному запросу автора.
