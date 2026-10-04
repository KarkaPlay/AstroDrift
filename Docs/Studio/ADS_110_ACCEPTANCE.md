# Рекламная матрица v1.10 — повторная проверка

Дата: 4 октября 2026. Статус: integrated; callback contract verified в Editor; целевые показы не проверены. Билд запрещён владельцем и не выполнялся.

## Требование владельца

| Профиль | Показ | Награда |
|---|---|---|
| ItchIO / WebGL | Рекламы нет | Выдаётся без рекламы по политике платформы |
| YandexGames / WebGL | Реклама Яндекс Игр через PluginYG | Только после совпавшего SDK reward |
| RuStore / Android | Yandex Mobile Ads через PluginYG | Только после совпавшего SDK reward |

Это правило распространяется на continue, стартовый щит и платный реролл через общий AdsFlow/IAdsService. Баннер itch — no-op, ЯИ — PluginYG sticky, RuStore — PluginYG YMA banner; текущая политика видимости в игре сохранена.

## Исправления

- Из YandexGamesAdsService удалены прежний прямой DllImport и сторонний callback shim. Яндекс и RuStore используют `YG2.RewardedAdvShow(id)` и события PluginYG.
- ItchAdsService доступен для rewarded-действий, возвращает true без SDK-показа; interstitial/banner не показываются. Прежняя политика false не соответствовала уточнённому поручению.
- RewardedAdCompletion хранит ID конкретного запроса и выдаёт результат однократно. На рекламных платформах true требует совпавшего события награды; без него close/error/no-open дают false.
- В адаптере PluginYG YMA ID сохраняется при загрузке/показе и передаётся в `YGInsides.RewardAdv(id)` вместо общего текущего ID. Отсутствие загруженной рекламы при выключенном autoload теперь вызывает error callback.
- No-open timeout увеличен до 30 секунд; последующая блокировка повторного запроса ограничена 15 секундами, без постоянного lockout. Поздний reward другого ID не выдаёт награду новому запросу. Untagged close/error PluginYG не дают полной корреляции между запросами и могут завершить новый запрос неуспехом при запоздалом событии.
- Добавлены штатная подготовка PluginYG для активного Build Profile и положительные проверки platform/module defines в build guards. Общие InfoYG и global defines не изолированы профилями: одних STORE_* недостаточно.

## Подготовка следующей сборки

Выбрать целевой Build Profile, выполнить `Tools/AstroDrift/Platform/Prepare Active Build Profile`, дождаться завершения компиляции и проверить Console. Команда использует штатные PlatformSettings/DefineSymbols PluginYG и ставит `giveReward=true` для EmptyWebGL/itch. Build guard проверяет настройки и не переключает defines внутри сборки.

Соответствие: ItchIO → EmptyWebGL; YandexGames → YandexGames; RuStore → YandexMobileAds.

## Фактически выполненные проверки

- Независимое read-only ревью выбора платформы, рекламных сервисов, профильной подготовки и рисков тайм-аута; выявленные ошибки исправлены.
- `Tools/AstroDrift/Ads/Run Rewarded Contract Checks`: PASS. Проверен общий latch: reward, close/error/no-open без награды, дубли, поздний/чужой ID и восстановление по cooldown.
- Ветка STORE_RUSTORE выполнена: изолированный YandexMobileAdsService получил fake reward→close→duplicate close (true однократно) и close/error без reward (false однократно). Это тест обработчиков, не показ рекламы и не end-to-end SDK тест.
- Unity refresh: C# compile errors не обнаружены. В Console остался `Resolution Failed.`; полной чистоты проекта это не подтверждает.
- Подготовка текущего профиля: RuStore / Android / YandexMobileAds до и после; target и активный профиль сохранены.
- `git diff --check` изменённых рекламных файлов прошёл; .meta новых Unity файлов сохранены. Временных probe-ассетов не осталось.

В исходной проверке YandexGames и ItchIO профили не переключались. Последующая проверка выбранного владельцем YandexGames описана ниже; ItchIO отдельно не компилировался. SDK success/error в целевых средах не подтверждены. Реальные рекламные показы, доставка рекламы и баннера на Android/WebGL остаются отдельной приёмкой после разрешённой будущей сборки. Новые правки не меняют уже экспортированные ZIP/APK.

## Исправление ошибок Prepare для YandexGames

После выбора владельцем YandexGames/WebGL и запуска Prepare воспроизведены CS0111: одновременно компилировались Yandex Games и Yandex Mobile Ads реализации `PlatformYG2.InterstitialAdvShow` / `RewardedAdvShow`. Девять runtime-файлов `Platforms/YandexMobileAds/SDK/ScriptsYandexMobIntegration` были ограничены только модульными defines; добавлен обязательный guard `YandexMobileAdsPlatform_yg`. PlatformSettings/Editor-типы остаются доступны для штатного выбора платформы.

Проверено в текущем YandexGames/WebGL: свежая компиляция успешна (`Tundra build success`), повторная Prepare Active Build Profile выполнена, следующая компиляция успешна. Console errors=0; WebGL и `YandexGamesPlatform_yg` сохранены. Это компиляция скриптов Editor, не сборка игрока и не показ рекламы. Билд не выполнялся.
