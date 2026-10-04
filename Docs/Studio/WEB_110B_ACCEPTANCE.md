# WEB-110B — проверка запуска itch.io и локализации WebGL

Дата: 3 октября 2026. Статус: локальные веб-исправления приняты; две Release-сборки готовы.

## Воспроизведение

Публичная страница: https://karkaplay.itch.io/astro-drift . Встроенный запуск после Run game дважды показал «Соединение сброшено» до загрузки документа iframe. URL iframe: https://html-classic.itch.zone/html/19542421/index.html?v=1791051019 . Проверка curl также завершилась Connection reset by peer. Причина сетевого сброса не установлена. Владелец сообщил, что та же опубликованная страница успешно работает на iPhone 17 в Safari; это пользовательское подтверждение, а не собственный прогон агента. Владелец также подтвердил успешный запуск на том же ноутбуке в частном режиме Safari. Сетевой сбой зависит от обычного браузерного профиля/условий запуска и не воспроизведён как постоянный сбой всех клиентов. Кэш/расширения остаются гипотезой; очистка данных и изменения настроек браузера не выполнялись.

Прямое открытие URL iframe в браузере успешно загрузило главное меню; клик по кораблю запустил забег, видны астероиды, стрельба и растущий счёт. Поэтому сетевой сбой не доказывает повреждение ZIP. При этом консоль выдала семь исключений `WebGLPlayer does not support synchronous Addressable loading; Please do not use WaitForCompletion`. Эти же исключения воспроизведены в исходной локальной itch-сборке через HTTP.

Доказательства: `Builds/v1.10b/Reports/ItchStartup/Uploaded.ConsoleErrors.json`, `Uploaded.Run.jpg`, `PublishedPage.NetworkFailure.jpg`.

## Исправление

Разработчик владеет общей локализацией, Unity и платформенными ZIP. Перед использованием текстов необходимо асинхронно загрузить GameTexts; ранние чтения должны брать готовую таблицу либо возвращать fallback без синхронной загрузки Addressables. Смена локали не должна применять устаревший callback.

Пересобираются itch.io и Yandex Games; исходный APK сохраняется. Проверка должна включать фактический запуск новой itch WebGL и старт забега. В настройках текущей игры нет выбора языка игроком; browser smoke покрывает текущую RU локаль, RU/EN переключение проверяется отдельно в Unity либо указывается как ограничение. Замена опубликованного ZIP не поручена.

## Первая контрольная пересборка

Itch Release успешно собран (522.6 с), но runtime-приёмку не прошёл: после загрузки по прежнему URL и по новому адресу точной копии файлов сохранились семь startup WaitForCompletion exceptions. Этот ZIP не является принятым исправлением. Ошибки сохранены в `Reports/ItchStartup/FirstFix.ConsoleErrors.json`. Проверка выявила оставшееся sync-чтение LocalizedString в wrapper и отдельный ранний accessor `Typography.CurrentLang → LocalizationSettings.SelectedLocale` при OnEnable типографических тегов. Оба пути заменяются перед повторной сборкой.

## Принятая itch-сборка V2

Release build: Succeeded, 247.3 с, output `ItchIO/WebGL-AsyncLocaleV2`. Фактический новый локальный URL успешно загрузился без WaitForCompletion исключений. В браузере проверены RU меню, прокачка с названиями/иконками модулей, забег и подпись Rapid Fire, пауза/Resume, смерть/возврат в меню, настройки. Весь console error log пуст (`Fixed.ConsoleErrors.json`); остался лишь штатный Unity warning о deprecated filesystem sync. Кадры Fixed.*.jpg лежат в Reports/ItchStartup. RU/EN переключение через игровой UI недоступно; достижение порога выбора перка в этом smoke не проверено.

ZIP `ItchIO-1.10b-webgl-fix.zip` побайтно сопоставлен с каталогом, проверенным браузером; CRC, четыре ресурса из index, версия 1.10b и свежие RU/EN locale bundles корректны. SHA-256: `ef8c624a68425e4d857e2a6962cc7d397d51e99ff8bd4b89caaace4d4cb3a641`. Независимая проверка: `Reports/WebGLFixVerification.json`. Yandex Games также успешно пересобран.

## Yandex Games и итоговые файлы

Yandex Release: Succeeded, 555.2 с, 18.21 MB, output `YandexGames/WebGL-AsyncLocaleV2`. ZIP `YandexGames-1.10b-webgl-fix.zip` проверен независимо: CRC, root index, все четыре Build-ресурса, версия 1.10b, SDK и RU/EN bundles корректны; каждый файл ZIP совпадает с успешным build output. Browser smoke Yandex SDK не выполнялся; общий код локализации проверен в itch WebGL. BuildRecord и независимая проверка сохранены в Reports.

`build_manifest.json` и `SHA256SUMS.txt` указывают два принятых `webgl-fix` ZIP и прежний RuStore Release APK. Публикация новых файлов и очистка браузерного профиля не выполнялись. Подготовлены RU/EN списки изменений v1.10 в Docs/ReleaseNotes.
