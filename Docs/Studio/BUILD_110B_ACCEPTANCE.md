# BUILD-110B — три платформенные сборки

Дата: 3 октября 2026. Статус: принято; три Release-сборки успешно завершены и проверены.

## Поручение

Собрать текущую игру для RuStore, Yandex Games и itch.io в отдельную папку `Builds/v1.10b`. Используются существующие Build Profiles и платформенные адаптеры. Версия новых артефактов — `1.10b`; Android versionCode — `4` (выше текущего значения проекта `3`). Публикация не входит в поручение.

| Площадка | Выход | Проверка |
|---|---|---|
| RuStore | Release APK, исходная подпись | BuildReport Succeeded; package/version/ABI; apksigner; совпадение публичного сертификата |
| Yandex Games | WebGL-каталог и ZIP | BuildReport Succeeded; STORE_YANDEX/YandexGames SDK/template; index.html в корне ZIP, CRC и ресурсы |
| itch.io | WebGL-каталог и ZIP | BuildReport Succeeded; STORE_ITCH/EmptyWebGL/ItchIO template; index.html в корне ZIP, CRC и ресурсы |

## Исходные данные

- Unity `6000.3.9f1`; AndroidPlayer и WebGLSupport установлены в `PlaybackEngines` рядом с Unity.app.
- Предыдущий локальный APK `Builds/1.0.3/RuStore/Android_Build.apk` на самом деле содержит versionName `1.0.2`, versionCode `2`, package `com.tomasgames.astrodrift`, minSdk `25`, targetSdk `35`, ABI `arm64-v8a`. Название старой папки не используется как доказательство внутренней версии.
- Проверка старого APK через apksigner завершилась успешно. SHA-256 публичного сертификата: `385aff2019b9db487ec223d126bf55aad90d4f71318e47f40f34f947f349b1cc`. Новая Android-сборка должна сохранить эту подпись.
- Первая попытка APK остановилась на `Unable to sign the application; please provide passwords!`; хранилище и alias существуют, поля паролей пусты. Пользователь подтвердил, что введёт пароли непосредственно в Unity после веб-сборок. Пароли не запрашиваются через чат или файлы отчёта.
- Addressables пересобраны перед первой Android-попыткой; BuildReport для APK этой попытки не является успешной сборкой.

## Результат

YandexGames Release BuildReport `build-736b4d3c93`: Succeeded, 453.63 с, 18.22 MB, 0 errors / 36 warnings. Выход: `Builds/v1.10b/YandexGames/WebGL` и `YandexGames-1.10b.zip`.

Независимая проверка оркестратора: ZIP 18,743,046 байт, 20 записей, CRC без ошибок; `index.html` в корне; версия `1.10b`; SDK `sdk.js`/`YaGames` присутствует; все четыре ссылки на loader/data/framework/wasm существуют. В StreamingAssets есть свежие Addressables RU/EN. Абсолютных путей и `..` в архиве нет. SHA-256: `8c213c074ab28dda7f8a0b572a5daf4d355eff29c97e3cc91331e72866bd102e`.

ItchIO Release BuildReport: Succeeded, 380.096 с, 15.53 MB, 0 errors / 0 warnings. Выход: `Builds/v1.10b/ItchIO/WebGL` и `ItchIO-1.10b.zip`. Профиль использует STORE_ITCH, EmptyWebGL и PROJECT:ItchIO; Brotli/decompression fallback сохранены.

Независимая проверка оркестратора: ZIP 15,984,422 байт, CRC без ошибок; `index.html` в корне; версия `1.10b`; ссылки loader/data/framework/wasm существуют; свежие локализации RU/EN включены. В index нет YaGames/sdk.js; пути архива безопасны. SHA-256: `ffd1e7a23a8984a289350d9bf8fe13da06d28e898c7c7e1dc72e2c0c40c86a8e`.

Итоговый RuStore Release BuildReport `build-f59773d594`: Succeeded, 351.90 с, 0 errors / 14 warnings. APK: 54,782,014 байт, package `com.tomasgames.astrodrift`, versionName `1.10b`, versionCode `4`. SHA-256: `71c1c984143efdbd34efa2c42f366bb8ca125f1710e018a5571e4ffcd004d27f`.

Независимая проверка: подпись действительна и совпадает с предыдущим APK; `debuggable` отсутствует (Android default false), CRC корректен, локализации RU/EN включены, файлов приватного хранилища подписи в APK нет. Обнаруженный у промежуточной попытки Development-флаг устранён: профиль RuStore сохранён с `m_Development:0`, APK пересобран и проверен повторно.

Unity оставлен в RuStore/Android, YG2 возвращён в YandexMobileAds, глобальные настройки локализации сохранены. Профиль itch.io сохраняет только необходимое обновление версии. Пароли подписи не записывались в отчёты.

Подробные проверки: `Builds/v1.10b/Reports/ArtifactVerification.json`. Итоговые файлы и SHA-256: `build_manifest.json` и `SHA256SUMS.txt` в той же папке. Служебная папка Android backup не входит в файл для загрузки на RuStore.

Проверены результаты Unity, подпись, манифест и упаковка артефактов. Запуск на физическом Android-устройстве и в кабинетах площадок в эту проверку не входил; публикация не выполнялась.

После первоначальной приёмки выполнено исправление WebGL локализации: [WEB-110B](WEB_110B_ACCEPTANCE.md). Актуальные ZIP для загрузки имеют суффикс `webgl-fix`; manifest, README и SHA256SUMS обновлены. Исходные APK/ZIP и отчёты сохранены.
