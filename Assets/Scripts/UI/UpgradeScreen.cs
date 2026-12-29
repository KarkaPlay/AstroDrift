using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Экран «ПРОКАЧКА» главного меню (открывается кнопкой ПРОКАЧКА).
/// Владелец экрана: заголовок-нода с LSE (ключ menu_upgrade — ключ не назначается кодом,
/// он в префабе), ScrollView со шкалой уровней, кнопка НАЗАД и билдер содержимого.
///
/// Переход — тот же приём, что у SettingsScreen (дети меню уезжают вниз и гаснут, слои
/// панели приходят каскадом, всё unscaled), но с одним отличием по ТЗ: у этого экрана
/// НЕТ исключения «оставить один ребёнок меню» — уезжают ВСЕ дети StartPanel, и в самой
/// панели нет логотипа. Логика SettingsScreen не копировалась целиком лишь постольку,
/// поскольку её переход завязан на keepVisibleName и ссылки на слайдеры настроек;
/// общий примитив (UiAnim) — тот же.
/// Скрытый экран: alpha 0 + raycasts/interactable off + SetActive(false) (§8).
/// Содержимое перестраивается на КАЖДЫЙ Show() — прогресс мог измениться.
/// </summary>
public class UpgradeScreen : MonoBehaviour
{
    [Header("Корень экрана")]
    [Tooltip("GameObject экрана (он же — этот компонент). Гасится целиком при закрытии (§8).")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Содержимое")]
    [Tooltip("Заголовок «ПРОКАЧКА» — неподвижен, вне ScrollView; ключ menu_upgrade на его LSE")]
    [SerializeField] private RectTransform header;
    [SerializeField] private RectTransform progressSummary;
    [SerializeField] private RectTransform rewardsLabel;
    [Tooltip("ScrollRect со шкалой уровней и картами (единственный скролл экрана)")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Button backBtn;
    [Tooltip("Билдер содержимого из PilotProgressConfig + текущего прогресса")]
    [SerializeField] private UpgradeScreenBuilder builder;

    /// <summary>Корень меню, возвращаемый по BACK (StartPanel). Ссылка на объект СЦЕНЫ —
    /// в префабе пуста, резолвится в Awake (FindMenuRoot).</summary>
    [SerializeField] private GameObject menuRoot;

    [Header("Переход «меню → экран»")]
    [Tooltip("Куда уезжают элементы меню при входе. В отличие от настроек, не остаётся НИ ОДНОГО ребёнка.")]
    [SerializeField] private Vector2 menuSlide = new Vector2(0f, -140f);
    [SerializeField] private float menuDur = 0.22f;
    [SerializeField] private float menuStagger = 0.03f;
    [Tooltip("Пауза перед возвратом меню после BACK — экран успевает уйти.")]
    [SerializeField] private float menuReturnDelay = 0.18f;

    [Header("Появление блоков экрана")]
    [SerializeField] private float panelDuration = 0.38f;
    [SerializeField] private float panelStagger = 0.055f;
    [SerializeField] private Vector2 panelSlide = new Vector2(0f, -42f);

    private sealed class Layer
    {
        public CanvasGroup cg;
        public RectTransform rt;
        public Vector2 rest;
        public Vector2 layoutOffset;
    }

    private sealed class Tween
    {
        public Layer layer;
        public bool panelLayer;
        public Vector2 fromPosition;
        public Vector2 toPosition;
        public float fromAlpha;
        public float toAlpha;
        public float delay;
        public float duration;
        public AnimationCurve curve;
    }

    private static readonly AnimationCurve PanelEaseOut = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f));
    private List<Tween> _activeTweens;

    private readonly List<Layer> _menuLayers = new List<Layer>();
    private readonly List<Layer> _panelLayers = new List<Layer>();
    private bool _panelLayersCaptured;
    private Transform _menuAnimRoot;
    private Coroutine _transition;
    private bool _open;

    public bool IsOpen => _open;

    /// <summary>Заполнить ссылки из кода (редакторный билдер префаба, сетапер сцены).</summary>
    public void Configure(CanvasGroup cg, RectTransform headerRt, ScrollRect scroll, Button back,
                          UpgradeScreenBuilder builderRef, GameObject menu)
    {
        canvasGroup = cg != null ? cg : GetComponent<CanvasGroup>();
        header = headerRt;
        scrollRect = scroll;
        backBtn = back;
        builder = builderRef;
        menuRoot = menu;
    }

    private void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (menuRoot == null) menuRoot = FindMenuRoot();
        _menuAnimRoot = menuRoot != null ? menuRoot.transform : null;
    }

    /// <summary>
    /// Корабль — объект МИРА, вне StartPanel: каскад CollectMenuLayers его не достаёт.
    /// Гасим его общей шиной ShipController.SetMenuVisual тем же unscaled-временем и
    /// кривыми, что у слайда меню. Ссылка на ShipController — своя, а логика — одна.
    /// </summary>
    private static ShipController Ship => ShipController.Instance;

    private void ApplyShipVisual(bool opening)
    {
        if (Ship == null) return;
        if (opening) Ship.SetMenuVisual(0f, menuDur);
        // Возврат ждём столько же, сколько меню (его возврат идёт с той же задержкой).
        else Ship.SetMenuVisual(1f, menuDur, menuReturnDelay);
    }

    private void OnEnable()
    {
        if (backBtn != null) { backBtn.onClick.RemoveListener(Close); backBtn.onClick.AddListener(Close); }
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        LanguageService.GameTextsReadyChanged += OnGameTextsReadyChanged;
    }

    private void OnDisable()
    {
        if (backBtn != null) backBtn.onClick.RemoveListener(Close);
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        LanguageService.GameTextsReadyChanged -= OnGameTextsReadyChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (_open && builder != null) builder.Rebuild();
    }

    private void OnGameTextsReadyChanged()
    {
        if (_open && LanguageService.GameTextsReady && builder != null) builder.Rebuild();
    }

    // ——— Открытие / закрытие ———

    public void Show()
    {
        if (_open) return;
        _open = true;

        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        UiAnim.EnsureActive(canvasGroup); // контент должен быть активен ДО перестройки лэйаута
        if (builder != null) builder.Rebuild();
        else Debug.LogError("UpgradeScreen: builder не назначен — экран пуст (AstroDrift → Build Upgrade Prefabs).", this);

        CapturePanelLayers();
        BlockMenu(true);
        ApplyShipVisual(opening: true);
        StartTransition(true);
        Analytics.Log("upgrade_opened");
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;
        ApplyShipVisual(opening: false);
        StartTransition(false);
        Analytics.Log("upgrade_closed");
    }

    private void StartTransition(bool opening)
    {
        bool interrupted = _transition != null;
        if (_transition != null)
        {
            StopCoroutine(_transition);
            _transition = null;
        }

        if (_menuAnimRoot == null)
        {
            if (menuRoot == null) menuRoot = FindMenuRoot();
            _menuAnimRoot = menuRoot != null ? menuRoot.transform : null;
        }

        if (opening)
        {
            CollectMenuLayers(refresh: !interrupted);
            CapturePanelLayers();
            PreparePanelForOpening(!interrupted);
            PrepareMenuForOpening();
        }
        else
        {
            CollectMenuLayers(refresh: false);
            CapturePanelLayers();
            for (int i = 0; i < _panelLayers.Count; i++)
            {
                var group = _panelLayers[i].cg;
                if (group == null) continue;
                group.blocksRaycasts = false;
                group.interactable = false;
            }
        }

        _transition = StartCoroutine(TransitionRoutine(opening));
    }

    private void CapturePanelLayers()
    {
        if (_panelLayersCaptured) return;
        _panelLayers.Clear();
        var rts = new[] { header, progressSummary, rewardsLabel, scrollRect != null ? scrollRect.transform as RectTransform : null, backBtn != null ? backBtn.transform as RectTransform : null };
        for (int i = 0; i < rts.Length; i++)
        {
            var rt = rts[i];
            if (rt == null) continue;
            _panelLayers.Add(new Layer { cg = Cg(rt), rt = rt, rest = rt.anchoredPosition });
        }
        _panelLayersCaptured = true;
    }

    public void BeforeLayoutChanged()
    {
        // Preserve the current animation offset while the layout writes new resting positions.
        foreach (var layer in _panelLayers)
            if (layer.rt != null) layer.layoutOffset = layer.rt.anchoredPosition - layer.rest;
    }

    public void NotifyLayoutChanged()
    {
        if (!_panelLayersCaptured) return;
        foreach (var layer in _panelLayers)
        {
            if (layer.rt == null) continue;
            Vector2 newRest = layer.rt.anchoredPosition;
            Vector2 delta = newRest - layer.rest;
            layer.rest = newRest;
            if (_transition == null) continue;
            if (_activeTweens != null)
                foreach (var tween in _activeTweens)
                    if (tween.panelLayer && tween.layer == layer)
                    {
                        tween.fromPosition += delta;
                        tween.toPosition += delta;
                    }
            layer.rt.anchoredPosition = newRest + layer.layoutOffset;
        }
    }

    private void PreparePanelForOpening(bool reset)
    {
        for (int i = 0; i < _panelLayers.Count; i++)
        {
            var layer = _panelLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            UiAnim.EnsureActive(layer.cg);
            if (reset)
            {
                layer.rt.anchoredPosition = layer.rest + panelSlide;
                layer.cg.alpha = 0f;
            }
            layer.cg.blocksRaycasts = false;
            layer.cg.interactable = false;
        }
        if (canvasGroup != null)
        {
            if (reset) canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }
    }

    private void PrepareMenuForOpening()
    {
        for (int i = 0; i < _menuLayers.Count; i++)
        {
            var layer = _menuLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            UiAnim.EnsureActive(layer.cg);
            layer.cg.blocksRaycasts = false;
            layer.cg.interactable = false;
        }
    }

    private IEnumerator TransitionRoutine(bool opening)
    {
        var tweens = new List<Tween>();
        _activeTweens = tweens;
        BuildPanelTweens(tweens, opening);
        BuildMenuTweens(tweens, opening);

        float backgroundAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
        float elapsed = 0f;
        float total = 0f;
        for (int i = 0; i < tweens.Count; i++)
            total = Mathf.Max(total, tweens[i].delay + tweens[i].duration);

        while (elapsed < total)
        {
            ApplyTweens(tweens, elapsed);
            if (canvasGroup != null)
            {
                float backgroundT = Mathf.Clamp01(elapsed / (opening ? 0.24f : total));
                float eased = (opening ? PanelEaseOut : UiAnim.EaseInQuick).Evaluate(backgroundT);
                canvasGroup.alpha = Mathf.Lerp(backgroundAlpha, opening ? 1f : 0f, eased);
            }
            yield return null;
            // A content rebuild or a slow first frame must not skip the entrance.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        }
        ApplyTweens(tweens, total);
        FinishTransition(opening);
        _transition = null;
        _activeTweens = null;
    }

    private void BuildPanelTweens(List<Tween> tweens, bool opening)
    {
        var curve = opening ? PanelEaseOut : UiAnim.EaseInQuick;
        for (int i = 0; i < _panelLayers.Count; i++)
        {
            var layer = _panelLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            Vector2 current = layer.rt.anchoredPosition;
            float alpha = layer.cg.alpha;
            Vector2 targetPosition = opening ? layer.rest : layer.rest + panelSlide;
            float targetAlpha = opening ? 1f : 0f;
            Vector2 fromPosition = opening && Mathf.Approximately(alpha, 0f) ? layer.rest + panelSlide : current;
            float delay = opening ? i * panelStagger : (_panelLayers.Count - 1 - i) * panelStagger;
            tweens.Add(new Tween
            {
                layer = layer,
                panelLayer = true,
                fromPosition = fromPosition,
                toPosition = targetPosition,
                fromAlpha = alpha,
                toAlpha = targetAlpha,
                delay = delay,
                duration = Mathf.Max(0.01f, panelDuration),
                curve = curve
            });
        }
    }

    private void BuildMenuTweens(List<Tween> tweens, bool opening)
    {
        var curve = opening ? UiAnim.EaseInQuick : UiAnim.EaseOutSoft;
        float stagger = Mathf.Max(0f, menuStagger);
        for (int i = 0; i < _menuLayers.Count; i++)
        {
            var layer = _menuLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            if (!opening) UiAnim.EnsureActive(layer.cg);
            Vector2 current = layer.rt.anchoredPosition;
            float alpha = layer.cg.alpha;
            Vector2 targetPosition = opening ? layer.rest - menuSlide : layer.rest;
            Vector2 fromPosition = !opening && Mathf.Approximately(alpha, 0f) ? layer.rest - menuSlide : current;
            float targetAlpha = opening ? 0f : 1f;
            float delay = opening ? i * stagger : menuReturnDelay + (_menuLayers.Count - 1 - i) * stagger;
            tweens.Add(new Tween
            {
                layer = layer,
                panelLayer = false,
                fromPosition = fromPosition,
                toPosition = targetPosition,
                fromAlpha = alpha,
                toAlpha = targetAlpha,
                delay = delay,
                duration = Mathf.Max(0.01f, menuDur),
                curve = curve
            });
        }
    }

    private static void ApplyTweens(List<Tween> tweens, float elapsed)
    {
        for (int i = 0; i < tweens.Count; i++)
        {
            var tween = tweens[i];
            if (tween.layer.cg == null || tween.layer.rt == null) continue;
            float t = elapsed - tween.delay;
            if (t <= 0f) continue;
            float k = tween.duration <= 0f ? 1f : Mathf.Clamp01(t / tween.duration);
            float eased = tween.curve != null ? tween.curve.Evaluate(k) : k;
            tween.layer.rt.anchoredPosition = Vector2.LerpUnclamped(tween.fromPosition, tween.toPosition, eased);
            tween.layer.cg.alpha = Mathf.LerpUnclamped(tween.fromAlpha, tween.toAlpha, eased);
            if (tween.panelLayer && tween.toAlpha > 0f && k >= 1f)
            {
                tween.layer.cg.blocksRaycasts = true;
                tween.layer.cg.interactable = true;
            }
        }
    }

    private void FinishTransition(bool opening)
    {
        for (int i = 0; i < _panelLayers.Count; i++)
        {
            var layer = _panelLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            layer.rt.anchoredPosition = layer.rest;
            UiAnim.SetVisible(layer.cg, opening); // слои панели остаются живыми, пока экран открыт
        }

        for (int i = 0; i < _menuLayers.Count; i++)
        {
            var layer = _menuLayers[i];
            if (layer.cg == null || layer.rt == null) continue;
            layer.rt.anchoredPosition = layer.rest;
            UiAnim.SetVisible(layer.cg, !opening);
        }

        if (opening)
        {
            BlockMenu(true);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
        }
        else
        {
            BlockMenu(false);
            UiAnim.SetVisible(canvasGroup, false); // §8: скрытый экран неактивен
        }
    }

    private static CanvasGroup Cg(Component c)
    {
        if (c == null) return null;
        if (!c.gameObject.TryGetComponent<CanvasGroup>(out var cg)) cg = c.gameObject.AddComponent<CanvasGroup>();
        return cg;
    }

    /// <summary>
    /// Меню под экраном не должно ловить тапы. Гасим только raycast-приём, а не interactable:
    /// interactable = false на родителе Unity распространяет на Все Selectable внутри,
    /// и кнопки самого экрана перестали бы работать.
    /// </summary>
    private void BlockMenu(bool blocked)
    {
        if (menuRoot == null) menuRoot = FindMenuRoot();
        if (menuRoot == null) return;
        var cg = menuRoot.GetComponent<CanvasGroup>();
        if (cg == null) cg = menuRoot.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = !blocked;
    }

    /// <summary>Слои меню: ВСЕ активные дети StartPanel — в отличие от настроек, логотип не исключается.</summary>
    /// <summary>Слои меню собираются на КАЖДОМ открытии: часть элементов (стартовый щит) включается
    /// по ходу сессии, и список с первого открытия оставлял их поверх экрана. Если прошлый переход
    /// прерван, меню не в покое — тогда берём прежний список.</summary>
    private void CollectMenuLayers(bool refresh)
    {
        if (!refresh && _menuLayers.Count > 0) return;
        _menuLayers.Clear();
        if (_menuAnimRoot == null) return;
        for (int i = 0; i < _menuAnimRoot.childCount; i++)
        {
            var child = _menuAnimRoot.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            _menuLayers.Add(new Layer { cg = Cg(child), rt = child, rest = child.anchoredPosition });
        }
    }

    private GameObject FindMenuRoot()
    {
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            var found = FindInHierarchy(root.transform, "StartPanel");
            if (found != null) return found;
        }
        return null;
    }

    private static GameObject FindInHierarchy(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t != parent && t.name == name) return t.gameObject;
        return null;
    }
}
