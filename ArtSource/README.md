# Ashen Front · исходники моделей, карты и миниатюр

[Передача проекта](../HANDOFF.md) · [Реальные кадры](../Docs/Gallery.md) · [Код и импорт](../Docs/Development.md)

Сверка 15.12.2026. В [Resources/Models](../Assets/Ashen/Resources/Models) лежат 44 игровых файла `.bytes`, в [Resources/Atlas](../Assets/Ashen/Resources/Atlas) — 19 изображений PNG. Ресурсы уже подготовлены. Для игры ничего генерировать не нужно.

| Что изменить | Исходники | Выход для Unity |
| --- | --- | --- |
| Армии, полевые постройки, окружение | [Основная библиотека](Ashen%20Front%20-%20Models.blend), [лист](roster.png), [статистика](stats.txt) | 32 меша |
| Машины и карта | [Campaign](Campaign) | Три `convoy0…2.bytes`, три `Rover0…2.png` 512 × 256 и `Atlas.png` 1024 × 1152 |
| Город | [Библиотека города](City/Ashen%20Front%20-%20City.blend), [лист](City/City.png) | Семь мешей `city_*.bytes`, включая `city_pad`. Другие здания используют также основную библиотеку |
| Флагманы | [Библиотека флагманов](Vanguard/Flagships.blend), [лист](Vanguard/Flagships.png) | `aurora.bytes`, `thunder.bytes` и два `Flagship0…1.png` 300 × 300 |
| Карточки регионов | [RenderRegions.py](Regions/RenderRegions.py) | `Province0…10.png`, `Province0Orks.png` и `Province10Sisters.png`, 512 × 288 |

**Перед запуском генераторов.** Сохраните отдельную копию редактируемых исходников. Команды ниже предназначены для работы в копии. Сценарии пишут рядом с собой и могут перезаписать одноимённые файлы. В Unity переносят только проверенные необходимые результаты с прежними именами и сохранением `.meta`. При ненулевом коде завершения остановитесь и проверьте вывод. Следующий шаг может подобрать старый файл.

## Основные 32 модели

В файле `Ashen Front - Models.blend` находятся 32 редактируемых объекта в натуральном масштабе. Один юнит Blender соответствует одному метру. Контактный лист `roster.png` показывает каждый объект в собственном увеличении. Габариты и количество треугольников приведены в `stats.txt`.

## Как внести изменения

1. Откройте библиотеку в Blender 4.3. Для редактирования используйте Edit Mode. Сохраните имена объектов и вершины опоры под моделью. В Blender вертикаль совпадает с Z, перед направлен вдоль +Y. Расстановка на обзорной сетке не переносится в игру.
2. Для цвета используйте атрибут `Pigment` на углах полигонов, для группы анимации — целочисленный атрибут `Motion` на гранях. Примените модификаторы и пересчитайте нормали наружу. Исходная коллекция видна в рабочем пространстве. Для обычного рендера включите ей значок камеры.
3. Сохраните файл. Из текущей папки PowerShell запустите экспорт. Команды рассчитаны на установленный у автора Blender 4.3.2.

```powershell
$blender = 'E:\Software\Blender\blender.exe'
& $blender --background --factory-startup 'Ashen Front - Models.blend' --python-exit-code 2 --python export_edits.py
& $blender --background --factory-startup --python-exit-code 2 --python roster.py
```

[Экспортёр](export_edits.py) требует ровно 32 объекта и записывает 32 файла `.bytes` в отдельный каталог `Reexport`. [roster.py](roster.py) читает соседний файл Blender, строит обзорный лист в Cycles и использует системный шрифт Segoe UI. Замените в каталоге игровых ресурсов нужные файлы с теми же именами, сохранив соответствующие `.meta`.

## Как восстановить первоначальную библиотеку

Сценарий [forge.py](forge.py) заново создаёт модели, **перезаписывает файл Blender и stats.txt** и экспортирует исходный набор в `Models`. Запускайте его в отдельной папке, если хотите сохранить ручные правки. Проверка [check_models.py](check_models.py) читает только соседнюю папку `Models` с исходными моделями с плоскими цветами граней. Эта папка появится после генерации. Файлы из `Reexport` и игровых ресурсов отдельно этим запуском не проверяются. Она проверяет индексы, размеры, теги, уровень основания и согласованность порядка обхода с нормалями.

```powershell
& $blender --background --factory-startup --python-exit-code 2 --python forge.py -- --no-preview
& 'E:\Software\Blender\4.3\python\bin\python.exe' check_models.py
```

## Остальные наборы

Команды сверены по скриптам. При обновлении документации их не запускали. Используйте PowerShell. Переменные ниже задаются из корня **копии ArtSource**. Каждый блок можно запускать отдельно после задания переменных. Не запускайте генераторы города и флагманов поверх ручных правок.

```powershell
$art = (Get-Location).Path
$blender = 'E:\Software\Blender\blender.exe'
$python = 'E:\Software\Blender\4.3\python\bin\python.exe'
```

### Машины

[GeneratorRovers.py](Campaign/GeneratorRovers.py) рендерит три карточки. [ExportConvoys.py](Campaign/ExportConvoys.py) использует соседний генератор без детализации болтов на колёсах. [CheckConvoys.py](Campaign/CheckConvoys.py) читает три соседних файла `.bytes`. Номера 0, 1, 2 — Гончая, Тягач, Бастион.

```powershell
Set-Location -LiteralPath (Join-Path $art 'Campaign')
& $blender --background --factory-startup --python-exit-code 2 --python GeneratorRovers.py
& $blender --background --factory-startup --python-exit-code 2 --python ExportConvoys.py
& $python CheckConvoys.py
```

### Подложка Гефеста

[Generator.cs](Campaign/Generator.cs) строит рельеф и берег. Координаты `Targets` дублируют нормализованные позиции [CampaignState.Map](../Assets/Ashen/Core/CampaignState.cs) для проверки суши. При переносе регионов согласовать обе таблицы, миниатюры, соседство и линии Canvas. Дороги и машины отрисовывает игровой код. Для повторной компиляции одноимённого типа удобнее новый процесс PowerShell 7.7 в Windows.

```powershell
Set-Location -LiteralPath (Join-Path $art 'Campaign')
Add-Type -Path ./Generator.cs -CompilerOptions '/optimize+' -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.Threading.Tasks.Parallel,System.Runtime.InteropServices
[CampaignAtlas]::Render((Join-Path $PWD 'Atlas.png'))
```

### Город и флагманы

[ForgeCity.py](City/ForgeCity.py) и [Flagships.py](Vanguard/Flagships.py) строят геометрию заново и записывают свои `.blend` и `.bytes`. Аргумент `-- --preview` дополнительно рендерит листы. [CheckCity.py](City/CheckCity.py) проверяет экспорт на месте. [ExportIcons.py](Vanguard/ExportIcons.py) отдельно открывается с соседней библиотекой `Flagships.blend` в аргументах Blender. Для одних иконок достаточно последней команды из папки Vanguard. Основной `export_edits.py` для других библиотек не подходит. Отдельного экспортёра ручных правок этих двух библиотек в комплекте нет.

```powershell
Set-Location -LiteralPath (Join-Path $art 'City')
& $blender --background --factory-startup --python-exit-code 2 --python ForgeCity.py -- --preview
& $python CheckCity.py
Set-Location -LiteralPath (Join-Path $art 'Vanguard')
& $blender --background --factory-startup --python-exit-code 2 --python Flagships.py -- --preview
& $blender --background --factory-startup Flagships.blend --python-exit-code 2 --python ExportIcons.py
```

### Диорамы регионов

[RenderRegions.py](Regions/RenderRegions.py) собирает кадры из игровых `.bytes`. В копии сохранить взаимное расположение `ArtSource/Regions` и `Assets/Ashen/Resources/Models`. Пример для четырёх изображений приведён ниже. Для всех тринадцати убрать `-- 3 5 0Orks 10Sisters`. Убедиться, что для каждого выводится `VERIFIED`.

```powershell
Set-Location -LiteralPath (Join-Path $art 'Regions')
& $blender --background --factory-startup --python-exit-code 2 --python RenderRegions.py -- 3 5 0Orks 10Sisters
```

### После переноса

Дождаться импорта. Сравнить силуэт вблизи и издалека, опору на рельеф, направление движения, цвет, анимацию, обрезку и прозрачность карточки. Проверить обе фракции и ориентации. При замене транспорта посмотреть и карту, и [личную защиту](../Docs/Media/Escort.png). При смене флагмана проверить технологии, базу и выход в поле.

Игровой [FrontSans.ttf](../Assets/Ashen/Resources/Ashen/UI/FrontSans.ttf) совпадает по SHA-256 с [LiberationSans.ttf](../Assets/TextMesh%20Pro/Fonts/LiberationSans.ttf) из TMP. Рядом лежит [текст OFL](../Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt). Segoe UI используется для листа моделей. При замене шрифта проверить русские подписи и условные знаки в Canvas.

## Формат

В Unity вертикаль совпадает с Y, перед направлен вдоль +Z. Все числа записаны в порядке little-endian. Заголовок — два числа Int32, количество вершин и количество индексов. На вершину приходится 28 байт. Позиция и нормаль содержат по три Float32, затем идут три байта sRGB и байт группы анимации. Индексы треугольников хранятся как Int32.

| Motion | Назначение |
| --- | --- |
| 255 | Статичная часть |
| 100 и 150 | Ноги со стороны отрицательного и положительного X |
| 50 и 200 | Руки в том же порядке |
| 10 | Вращение вокруг вертикальной оси через центр модели |

Имена `s0…s6` и `o0…o6` соответствуют бойцам, технике и добытчикам Святых Сестёр и Орков. У построек добавлена буква `b`. Остальные идентификаторы — `ore` для феррита, `rock` для базальта, `ruin` для руин и `stack` для дымовых труб.
