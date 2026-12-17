using System;
using FStudio.Events;
using FStudio.UI.Events;
using UnityEngine;
using UnityEngine.UIElements;

namespace FStudio.UIToolkit {
    /// <summary>
    /// Shared runtime plumbing for every UI Toolkit document in CIS Soccer:
    /// one panel, one theme, layout loading and a few element helpers.
    /// </summary>
    public static class CISUI {
        public const string ResourceRoot = "CISUI/";
        public const string RootClass = "cis-root";

        // Every layout is authored on this canvas.
        private const float DesignWidth = 1920f;
        private const float DesignHeight = 1080f;

        // Elements with this class are pushed in from the notch / home indicator.
        private const string SafeClass = "cis-safe";
        // Same, bottom edge only (for horizontally centred elements).
        private const string SafeBottomClass = "cis-safe-bottom";
        // A background inside a safe element that must still reach the screen edges.
        private const string SafeBleedClass = "cis-safe-bleed";

        // Sorting orders of the documents inside the shared panel.
        public const int SortMenu = 0;
        public const int SortMatch = 10;
        public const int SortTouch = 40;
        public const int SortOverlay = 100;

        // Same, for backgrounds that only need to reach the left and right edges.
        private const string SafeBleedXClass = "cis-safe-bleed-x";
        // Full-width bottom bar: the bar stays edge to edge, only its content is inset.
        private const string SafeBarClass = "cis-safe-bar";
        // Keep in sync with .menu__footer in CISMenu.uss.
        private const float BarHeight = 84f;
        private const float BarPadding = 72f;

        private static PanelSettings panelSettings;
        private static float lastFocusSoundTime;

        public static PanelSettings PanelSettings {
            get {
                if (panelSettings == null) {
                    // PanelSettings.OnEnable warns about the missing theme before we get the
                    // chance to assign it on the next line; keep that false alarm out of the console.
                    var logEnabled = Debug.unityLogger.logEnabled;
                    Debug.unityLogger.logEnabled = false;
                    try {
                        panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                    } finally {
                        Debug.unityLogger.logEnabled = logEnabled;
                    }

                    panelSettings.name = "CIS Panel Settings";
                    panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ResourceRoot + "CISTheme");
                    // The scale is driven by FitScale: ScaleWithScreenSize only knows about
                    // the full screen, and the layouts have to fit inside the safe area.
                    panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                    panelSettings.scale = FitScale(Screen.safeArea);
                    panelSettings.sortingOrder = 100;
                    panelSettings.clearColor = false;

                    if (panelSettings.themeStyleSheet == null) {
                        Debug.LogError("[CISUI] Theme not found at Resources/" + ResourceRoot + "CISTheme");
                    }
                }

                return panelSettings;
            }
        }

        /// <summary>
        /// Screen pixels per UI unit, chosen so the safe area is never smaller than
        /// the 1920x1080 design canvas on either axis, whatever the aspect ratio.
        /// </summary>
        private static float FitScale(Rect safeArea) {
            if (safeArea.width <= 0 || safeArea.height <= 0) {
                return 1f;
            }

            return Mathf.Min(safeArea.width / DesignWidth, safeArea.height / DesignHeight);
        }

        /// <summary>
        /// Keeps the panel scale and the document's safe-area insets in sync with the
        /// screen. Polled, because rotating between the two landscape orientations
        /// moves the notch to the other side.
        /// </summary>
        private static void TrackSafeArea(VisualElement root) {
            var safeElements = root.Query(className: SafeClass).ToList();
            var bottomElements = root.Query(className: SafeBottomClass).ToList();
            var bleedElements = root.Query(className: SafeBleedClass).ToList();

            var bleedXElements = root.Query(className: SafeBleedXClass).ToList();
            var barElements = root.Query(className: SafeBarClass).ToList();

            var appliedScreen = Vector2Int.zero;
            var appliedArea = Rect.zero;

            void Refresh() {
                var screen = new Vector2Int(Screen.width, Screen.height);
                var area = Screen.safeArea;

                if ((screen == appliedScreen && area == appliedArea) || area.width <= 0 || area.height <= 0) {
                    return;
                }

                appliedScreen = screen;
                appliedArea = area;

                var scale = FitScale(area);
                PanelSettings.scale = scale;

                // Screen.safeArea has a bottom-left origin, UI Toolkit a top-left one.
                var left = Mathf.Max(0, area.xMin) / scale;
                var right = Mathf.Max(0, screen.x - area.xMax) / scale;
                var top = Mathf.Max(0, screen.y - area.yMax) / scale;
                var bottom = Mathf.Max(0, area.yMin) / scale;

                // Margins add to the offsets of absolutely positioned elements, so
                // each element keeps its authored left/top/right/bottom from USS.
                foreach (var element in safeElements) {
                    element.style.marginLeft = left;
                    element.style.marginRight = right;
                    element.style.marginTop = top;
                    element.style.marginBottom = bottom;
                }

                foreach (var element in bottomElements) {
                    element.style.marginBottom = bottom;
                }

                foreach (var element in bleedElements) {
                    element.style.marginLeft = -left;
                    element.style.marginTop = -top;
                    element.style.marginBottom = -bottom;
                }

                foreach (var element in bleedXElements) {
                    element.style.marginLeft = -left;
                    element.style.marginRight = -right;
                }

                foreach (var element in barElements) {
                    element.style.height = BarHeight + bottom;
                    element.style.paddingLeft = BarPadding + left;
                    element.style.paddingRight = BarPadding + right;
                    element.style.paddingBottom = bottom;
                }
            }

            Refresh();
            root.schedule.Execute(Refresh).Every(100);
        }

        /// <summary>
        /// Creates a child GameObject with a UIDocument rendering the given layout
        /// from Resources/CISUI/Layouts.
        /// </summary>
        public static UIDocument CreateDocument(Transform parent, string layout, int sortingOrder) {
            var host = new GameObject("UIDocument - " + layout);
            host.SetActive(false);
            host.transform.SetParent(parent, false);

            var document = host.AddComponent<UIDocument>();
            document.panelSettings = PanelSettings;
            document.sortingOrder = sortingOrder;
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>(ResourceRoot + "Layouts/" + layout);

            if (document.visualTreeAsset == null) {
                Debug.LogError("[CISUI] Layout not found: " + layout);
            }

            host.SetActive(true);

            var root = document.rootVisualElement;
            root.AddToClassList(RootClass);
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;

            TrackSafeArea(root);
            CISGradients.Apply(root);
            CISNavigation.Attach(root);

            return document;
        }

        public static T Q<T>(VisualElement root, string name) where T : VisualElement {
            var element = root.Q<T>(name);
            if (element == null) {
                Debug.LogWarning($"[CISUI] Element '{name}' ({typeof(T).Name}) not found.");
            }
            return element;
        }

        public static VisualElement Element(string classes, VisualElement parent = null) {
            var element = new VisualElement();
            AddClasses(element, classes);
            element.pickingMode = PickingMode.Ignore;
            parent?.Add(element);
            return element;
        }

        public static Label Text(string text, string classes, VisualElement parent = null) {
            var label = new Label(text);
            AddClasses(label, classes);
            label.pickingMode = PickingMode.Ignore;
            parent?.Add(label);
            return label;
        }

        public static void AddClasses(VisualElement element, string classes) {
            if (string.IsNullOrEmpty(classes)) {
                return;
            }

            foreach (var c in classes.Split(' ')) {
                if (!string.IsNullOrEmpty(c)) {
                    element.AddToClassList(c);
                }
            }
        }

        public static void SetVisible(VisualElement element, bool visible) {
            if (element != null) {
                element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public static void SetText(Label label, string text) {
            if (label != null) {
                label.text = text;
            }
        }

        /// <summary>
        /// Runs the action on click and on gamepad/keyboard submit.
        /// </summary>
        public static void OnActivate(VisualElement element, Action action) {
            if (element == null) {
                return;
            }

            element.RegisterCallback<ClickEvent>(evt => {
                evt.StopPropagation();
                PlayClickSound();
                action();
            });

            element.RegisterCallback<NavigationSubmitEvent>(evt => {
                evt.StopPropagation();
                PlayClickSound();
                action();
            });
        }

        /// <summary>
        /// Restarts a one-shot USS animation by toggling a class over two frames.
        /// </summary>
        public static void Pulse(VisualElement element, string className, long holdMs = 0) {
            if (element == null) {
                return;
            }

            element.RemoveFromClassList(className);
            element.schedule.Execute(() => {
                element.AddToClassList(className);
                if (holdMs > 0) {
                    element.schedule.Execute(() => element.RemoveFromClassList(className)).StartingIn(holdMs);
                }
            }).StartingIn(16);
        }

        public static void PlayFocusSound() {
            var now = Time.unscaledTime;
            if (now - lastFocusSoundTime < 0.06f) {
                return;
            }

            lastFocusSoundTime = now;
            EventManager.Trigger(new UIPointerEnterEvent());
        }

        public static void PlayClickSound() {
            EventManager.Trigger(new UIClickEvent());
        }

        public static string Upper(string value) {
            return string.IsNullOrEmpty(value) ? string.Empty : value.ToUpperInvariant();
        }
    }
}
