# Подтверждённый контекст AstroDrift

Снимок: 1 октября 2026. Это карта входа; актуальные значения проверяются в исходных файлах перед зависимой работой.

| Область | Наблюдаемые источники |
|---|---|
| Unity | `ProjectSettings/ProjectVersion.txt`: 6000.3.9f1 |
| Пакеты | `Packages/manifest.json`: URP 17.3.0, uGUI 2.0.0, Input System 1.18.0, Localization 1.5.13, Test Framework 1.6.0 |
| Unity MCP | В manifest присутствует `com.coplaydev.unity-mcp`; рабочее подключение не проверено |
| Игровой цикл | `Assets/Scripts/Core/GameManager.cs`, `GameEvents.cs`, `Bootstrap.cs` |
| Полёт и бой | `Assets/Scripts/Entities/ShipController.cs`, `ShipWeapon.cs`, `Asteroid.cs`, `Missile.cs`; `Assets/Scripts/Spawners/` |
| Баланс | `Assets/Scripts/Core/GameConfig.cs`, `DifficultyConfig.cs`, `PickupConfig.cs`, `PerkConfig.cs` |
| Прогрессия | `Assets/Scripts/Core/PilotProgressManager.cs`, `PilotProgressConfig.cs`, `PerkManager.cs`, `ScoreManager.cs` |
| UI | `Assets/Scripts/UI/`, `Assets/Prefabs/Menu/`, `Assets/Prefabs/Upgrade/`, `Assets/New UI/` |
| Источники сборки UI | `Assets/Scripts/Core/AstroDriftSceneSetup.cs`, `Assets/Scripts/Editor/`: Menu/Upgrade builders и migration; конкретную точку вызова проверять |
| Типографика | `Assets/Scripts/UI/Typography.cs`, `TypeRoleTag.cs`, `Assets/Scripts/Core/TypographyConfig.cs`, `Assets/Fonts/` |
| Локализация | `Assets/Localizations/`, `Assets/Scripts/Core/LanguageService.cs`, `Assets/Docs/Localization_HowTo.md`, `Localization_TZ.md` |
| Экран смерти | `Assets/Docs/GDD_DeathScreen_v3.md`; документ описывает решения, наличие реализации проверять отдельно |
| Платформы | `Assets/_Platform/`, `Assets/PluginYourGames/`, `Assets/WebGLTemplates/YandexGames/` |
| Аналитика | `Assets/Scripts/Core/Analytics.cs` форвардит в `PlatformServices.Analytics`; в manifest есть AppMetrica 6.10.0 |
| Реклама | Yandex Mobile Ads 8.3.0 в manifest; rewarded/interstitial пути в GameManager/UI/платформенных адаптерах |

В рабочем дереве уже были многочисленные изменения кода, UI, сцен и ассетов до создания студии. Они принадлежат текущей работе; создание студии их не переопределяет. Платформа выпуска, KPI, бюджет и целевая аудитория этим снимком не установлены.
