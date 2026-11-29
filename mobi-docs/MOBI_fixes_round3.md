# MOBI — виправлення за раундом 3

**Жодне виправлення ще не внесене у ваш проєкт:** доступу до коду в мене не було. Нижче готові фрагменти. Перед змінами збережіть копію проєкту.

| Знахідка | Стан фрагмента |
|---|---|
| M02, M03 (верстка) | CSS перевірено в браузері тимчасовою вставкою |
| M01 (карта головної), частина | Складено за HTML і скриптом сторінки, **у застосунку не перевірено** |
| M04–M09 | Чернетки без доступу до C#-коду: назви класів і змінних треба підставити свої, **не перевірено** |

## M02 і M03. Верстка

Додайте **в кінець** `wwwroot/css/site.css`:

```css
/* номери, дати й кнопки не рвуться посеред слова; широка таблиця прокручується всередині .table-wrap */
.table td { overflow-wrap: break-word; }
.table td:first-child, .table .btn, .table .badge { white-space: nowrap; }

/* довге ім'я в боковій панелі та довгий номер у картці не розтягують сторінку */
.shell > * { min-width: 0; }
.sidebar .me { min-width: 0; overflow-wrap: anywhere; }
.vcard { min-width: 0; }
.vcard .reg { overflow-wrap: anywhere; }
```

Перевірено: на 390 px основні списки адміна й оператора та клієнтські сторінки з дуже довгим іменем не мають горизонтальної прокрутки сторінки. На 1440 px зі звичайними даними таблиці вміщуються (у «Користувачах» лишалась прокрутка таблиці приблизно на 45 px). Записи з наддовгими рядками розширюють таблицю, і вона прокручується всередині.

## M01. Карта на головній ігнорує заборону бронювання

Ймовірний файл: `Views/Home/Index.cshtml`.

1. Перед посиланням `id="pLink"` додайте:

```html
<p id="pNote" class="small hide" role="note"></p>
```

2. У функції `show(v)` замініть рядок, який записує `v.statusLabel` у `pStatus` (і наступне присвоєння `s.className`, якщо воно є), на:

```js
var blocked = v.bookable === false && v.status === 'available';
s.textContent = blocked ? 'Недоступний для старту' : v.statusLabel;
s.classList.toggle('badge-ok', !blocked && v.status === 'available');
var note = document.getElementById('pNote');
note.textContent = v.note || '';
note.classList.toggle('hide', !v.note);
document.getElementById('pLink').textContent = v.bookable ? 'Переглянути та забронювати' : 'Детальніше';
```

3. Показуйте фразу про вхід лише гостю:

```cshtml
@if (User.Identity?.IsAuthenticated != true) { <text>Для бронювання потрібно увійти.</text> }
```

Бейджі «Доступний» у картках і лічильник «доступних зараз» формує сервер. Там потрібна та сама умова, що дає `bookable` в `/api/vehicles`.

## M04. Пошук користувача за #номером (чернетка)

У пошуку користувачів («Користувачі» адміна та «Оперативний пошук»):

```csharp
var term = (q ?? "").Trim();
if (term.StartsWith('#') && long.TryParse(term[1..], out var id))
    users = users.Where(u => u.UserId == id);
// інакше — наявний пошук за іменем, поштою, телефоном
```

## M05 і M06. Перевірка полігона (чернетка)

Спочатку перевіряйте самоперетин, потім форму (так симетричний «бантик» отримає правильне пояснення). Замість самого лише порогу площі перевіряйте ширину фігури в метрах:

```csharp
// pts: (Lat, Lon) без повтору першої точки
static double MinWidthMeters(IReadOnlyList<(double Lat, double Lon)> pts)
{
    double k = Math.Cos(pts[0].Lat * Math.PI / 180);
    var p = pts.Select(a => (X: a.Lon * 111_320 * k, Y: a.Lat * 111_320)).ToList();
    double area = 0, longest = 0;
    for (int i = 0; i < p.Count; i++)
    {
        var a = p[i]; var b = p[(i + 1) % p.Count];
        area += a.X * b.Y - b.X * a.Y;
        for (int j = i + 1; j < p.Count; j++)
            longest = Math.Max(longest, Math.Sqrt(Math.Pow(a.X - p[j].X, 2) + Math.Pow(a.Y - p[j].Y, 2)));
    }
    return longest == 0 ? 0 : Math.Abs(area) / longest;   // 2·площа / найбільша відстань
}
// після перевірки самоперетину:
// if (MinWidthMeters(pts) < 5) → «Точки лежать майже на одній лінії.»
```

Поріг 5 м — моя пропозиція, підберіть свій.

## M07. Вершини не повертаються в редактор зони (чернетка)

Найнадійніше заповнювати `Form.PolygonPoints` на сервері під час GET редагування у форматі `lat,lon;lat,lon;…` без повтору першої точки. Наявний скрипт сторінки вже відновлює точки з цього поля.

## M08. Неправильне пояснення без координат (чернетка)

Там, де техніку й оператору відмовляють у статусі «Доступний», перевіряйте координати окремо:

```csharp
if (vehicle.Latitude is null || vehicle.Longitude is null)
    return "Статус «Доступний» неможливий: у транспорту немає координат.";
if (vehicle.TechnicalCondition == "needs_inspection")
    return "Статус «Доступний» неможливий: транспорт потребує перевірки.";
```

## M09. Мовчазне ігнорування фільтрів (чернетка)

Для `Lat`, `Lon`, `MinBattery` і періоду статистики: якщо значення не розібралось, виходить за межі або «Від» пізніше за «До», додайте `ModelState.AddModelError(...)` і покажіть зведення помилок над результатами.
