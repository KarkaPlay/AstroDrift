# Настройка панели счёта

Откройте `Assets/Prefabs/UI/ScoreHudPanel.prefab` двойным нажатием в Project. Это источник оформления игровой панели, общий стиль описан в `PosterUI.md`.

| Элемент | Что настраивать |
|---|---|
| Корень `ScoreHudPanel` | В HudResponsiveLayout: высота, максимальная ширина и масштаб на широком экране |
| `CardFill` | Цвет и прозрачность фона, угол нижнего края в SlantShape |
| `Score` | Размер и границы Auto Size в TextMeshPro |
| `Multiplier/Slab` | Плашка множителя; цвет ставит ScoreHudPanelView → Tier Colors, при ×1 она тёмная |
| `Multiplier/ComboTrack` | Полоса оставшегося времени серии |
| `PerkProgress` | Прогресс до модуля по нижнему краю панели. Угол в SlantShape у полосы и фона одинаковый |
| `Btn_Pause` | Кнопка паузы; зона нажатия шире рисунка (Raycast Padding) |

Не удаляйте ссылки в компоненте `ScoreHudPanelView`: они связывают игровые значения с элементами панели. Экземпляр в сцене находится в `Canvas/Hud/HudSafeArea/ScoreHudPanel`; оформление правьте в префабе, а не на экземпляре.
