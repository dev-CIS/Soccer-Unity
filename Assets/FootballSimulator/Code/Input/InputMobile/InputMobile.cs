using System.Collections.Generic;
using FStudio.MatchEngine;
using FStudio.UIToolkit;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UIElements;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace FStudio.Input {
    /// <summary>
    /// Mobile touch controls (UI Toolkit). A floating joystick plus action
    /// buttons that feed the same virtual gamepad controls the old uGUI
    /// on-screen stick / buttons used, so the match input code is unchanged.
    /// </summary>
    internal class InputMobile : MonoBehaviour {
        private const string MATCH_ENGINE_ACTION_MAP = "MatchEngine";
        private const string PressedClass = "touch__btn--pressed";
        private const float StickRadius = 90f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Load() {
            var host = new GameObject("InputMobile");
            DontDestroyOnLoad(host);
            host.AddComponent<InputMobile>();
        }

        private VisualElement controls;
        private VisualElement pauseButton;
        private VisualElement stickZone;
        private VisualElement stickBase;
        private VisualElement stickKnob;

        private readonly List<CISOnScreenControl> mainControls = new List<CISOnScreenControl>();
        private readonly List<ButtonTarget> buttons = new List<ButtonTarget>();

        // Touches are read straight from the Input System instead of through UI
        // Toolkit pointer events: the UI Toolkit pipeline in this Unity version does
        // not reliably deliver several simultaneous touches, so a second finger
        // (a button) would cancel the first (the stick). Mouse still uses UI Toolkit.
        private readonly Dictionary<int, ButtonTarget> touchButtons = new Dictionary<int, ButtonTarget>();
        private readonly HashSet<int> ignoredTouches = new HashSet<int>();
        private readonly List<int> staleTouches = new List<int>();
        private readonly HashSet<int> liveTouches = new HashSet<int>();

        private CISOnScreenControl stick;
        private CISOnScreenControl pauseControl;

        private const int NoKey = -1;
        private const int MouseKey = -2;

        // identifies what drives the stick: MouseKey or a touch id.
        private int stickKey = NoKey;
        private int stickMousePointer = -1;
        private Vector2 stickOrigin;

        private bool mainVisible = true;
        private bool cancelVisible = true;

        private void Awake() {
            EnhancedTouchSupport.Enable();

            var document = CISUI.CreateDocument(transform, "TouchControls", CISUI.SortTouch);
            var root = document.rootVisualElement;

            controls = root.Q("touch-controls");
            pauseButton = root.Q("touch-pause");
            stickZone = root.Q("touch-stick-zone");
            stickBase = root.Q("touch-stick-base");
            stickKnob = root.Q("touch-stick-knob");

            stick = CISOnScreenControl.Create(transform, "<Gamepad>/leftStick");
            mainControls.Add(stick);
            BindStick();

            BindButton(root.Q("touch-a"), "<XInputController>/buttonSouth", true);
            BindButton(root.Q("touch-b"), "<XInputController>/buttonEast", true);
            BindButton(root.Q("touch-x"), "<XInputController>/buttonWest", true);
            BindButton(root.Q("touch-y"), "<XInputController>/buttonNorth", true);
            BindButton(root.Q("touch-lb"), "<XInputController>/leftShoulder", true);
            BindButton(root.Q("touch-tactic-down"), "<XInputController>/dpad/left", true);
            BindButton(root.Q("touch-tactic-up"), "<XInputController>/dpad/right", true);
            pauseControl = BindButton(pauseButton, "<XInputController>/start", false);

            Apply(false, false);
        }

        private void Update() {
            var mainEnabled = false;
            var cancelEnabled = false;

#if UNITY_ANDROID || UNITY_IOS
            try {
                var matchEngineActive = MatchManager.Current != null;
                var hasUserTeam = MatchManager.Current?.UserTeam != null;

                var activeSchema = GameInput.ActiveSchema;
                var inMatch = GameInput.ActiveMap == MATCH_ENGINE_ACTION_MAP &&
                    activeSchema != "GamePad" &&
                    activeSchema != "XBoxController" &&
                    matchEngineActive;

                mainEnabled = inMatch && hasUserTeam;
                cancelEnabled = inMatch;
            } catch (System.Exception) {
                // no PlayerInput yet.
            }
#endif

            if (mainEnabled != mainVisible || cancelEnabled != cancelVisible) {
                Apply(mainEnabled, cancelEnabled);
            }

            ProcessTouches();
        }

        private void OnDisable() {
            ReleaseAll();
        }

        private void ReleaseAll() {
            foreach (var button in buttons) {
                button.Release();
            }

            touchButtons.Clear();
            ignoredTouches.Clear();
            ReleaseStick();
        }

        // ------------------------------------------------------------------ touch

        private void ProcessTouches() {
            var activeTouches = ETouch.activeTouches;

            if (activeTouches.Count == 0 && touchButtons.Count == 0 && ignoredTouches.Count == 0 &&
                stickKey == NoKey) {
                return;
            }

            liveTouches.Clear();

            for (var i = 0; i < activeTouches.Count; i++) {
                var touch = activeTouches[i];
                var id = touch.touchId;
                liveTouches.Add(id);

                if (touchButtons.ContainsKey(id) || ignoredTouches.Contains(id)) {
                    if (id == stickKey) {
                        MoveStick(StickLocal(touch.screenPosition) - stickOrigin);
                    }
                    continue;
                }

                if (id == stickKey) {
                    MoveStick(StickLocal(touch.screenPosition) - stickOrigin);
                    continue;
                }

                // first time we see this finger: decide what it owns, once.
                if (!BeginTouch(id, touch.startScreenPosition)) {
                    ignoredTouches.Add(id);
                }
            }

            // fingers that lifted (or were cancelled) are no longer active.
            staleTouches.Clear();
            foreach (var id in touchButtons.Keys) {
                if (!liveTouches.Contains(id)) {
                    staleTouches.Add(id);
                }
            }

            foreach (var id in staleTouches) {
                touchButtons[id].Release();
                touchButtons.Remove(id);
            }

            ignoredTouches.RemoveWhere(id => !liveTouches.Contains(id));

            if (stickKey >= 0 && !liveTouches.Contains(stickKey)) {
                ReleaseStick();
            }
        }

        private bool BeginTouch(int id, Vector2 screenPosition) {
            var panelPosition = ScreenToPanel(screenPosition);

            foreach (var button in buttons) {
                if (!IsTargetEnabled(button) || !button.Element.worldBound.Contains(panelPosition)) {
                    continue;
                }

                if (button.Key != NoKey) {
                    // already held by another finger: swallow this one.
                    return false;
                }

                button.Press(id);
                touchButtons[id] = button;
                return true;
            }

            if (stickZone != null && mainVisible && stickKey == NoKey &&
                stickZone.worldBound.Contains(panelPosition)) {
                BeginStick(id, stickZone.WorldToLocal(panelPosition));
                return true;
            }

            return false;
        }

        private bool IsTargetEnabled(ButtonTarget button) {
            return button.Main ? mainVisible : cancelVisible;
        }

        private Vector2 ScreenToPanel(Vector2 screenPosition) {
            // screen space is bottom-left based, the panel is top-left based.
            var scale = Mathf.Max(0.0001f, CISUI.PanelSettings.scale);
            return new Vector2(screenPosition.x, Screen.height - screenPosition.y) / scale;
        }

        private Vector2 StickLocal(Vector2 screenPosition) {
            return stickZone.WorldToLocal(ScreenToPanel(screenPosition));
        }

        private void Apply(bool main, bool cancel) {
            mainVisible = main;
            cancelVisible = cancel;

            ReleaseAll();

            CISUI.SetVisible(controls, main);
            CISUI.SetVisible(pauseButton, cancel);

            foreach (var control in mainControls) {
                control.SetActive(main);
            }

            pauseControl.SetActive(cancel);
        }

        // ------------------------------------------------------------------ buttons

        private CISOnScreenControl BindButton(VisualElement element, string controlPath, bool isMainControl) {
            var control = CISOnScreenControl.Create(transform, controlPath);

            if (isMainControl) {
                mainControls.Add(control);
            }

            if (element == null) {
                return control;
            }

            var button = new ButtonTarget(element, control, isMainControl);
            buttons.Add(button);

            // mouse only (editor / desktop); touches are handled in ProcessTouches.
            var mousePointer = -1;

            void ReleaseMouse() {
                if (button.Key != MouseKey) {
                    return;
                }

                if (mousePointer != -1 && element.HasPointerCapture(mousePointer)) {
                    element.ReleasePointer(mousePointer);
                }

                mousePointer = -1;
                button.Release();
            }

            element.RegisterCallback<PointerDownEvent>(evt => {
                if (IsTouch(evt) || button.Key != NoKey) {
                    return;
                }

                mousePointer = evt.pointerId;
                element.CapturePointer(mousePointer);
                button.Press(MouseKey);
                evt.StopPropagation();
            });

            element.RegisterCallback<PointerUpEvent>(evt => {
                if (!IsTouch(evt) && evt.pointerId == mousePointer) {
                    ReleaseMouse();
                }
            });

            element.RegisterCallback<PointerCancelEvent>(evt => {
                if (!IsTouch(evt) && evt.pointerId == mousePointer) {
                    ReleaseMouse();
                }
            });

            element.RegisterCallback<PointerCaptureOutEvent>(evt => ReleaseMouse());

            return control;
        }

        private static bool IsTouch(IPointerEvent evt) {
            return evt.pointerType == UnityEngine.UIElements.PointerType.touch;
        }

        // ------------------------------------------------------------------ joystick

        private void BindStick() {
            if (stickZone == null) {
                return;
            }

            // mouse only (editor / desktop); touches are handled in ProcessTouches.
            stickZone.RegisterCallback<PointerDownEvent>(evt => {
                if (IsTouch(evt) || stickKey != NoKey) {
                    return;
                }

                stickMousePointer = evt.pointerId;
                stickZone.CapturePointer(stickMousePointer);
                BeginStick(MouseKey, evt.localPosition);
                evt.StopPropagation();
            });

            stickZone.RegisterCallback<PointerMoveEvent>(evt => {
                if (stickKey != MouseKey || evt.pointerId != stickMousePointer) {
                    return;
                }

                MoveStick((Vector2)evt.localPosition - stickOrigin);
            });

            stickZone.RegisterCallback<PointerUpEvent>(evt => {
                if (stickKey == MouseKey && evt.pointerId == stickMousePointer) {
                    ReleaseStick();
                }
            });

            stickZone.RegisterCallback<PointerCancelEvent>(evt => {
                if (stickKey == MouseKey && evt.pointerId == stickMousePointer) {
                    ReleaseStick();
                }
            });

            stickZone.RegisterCallback<PointerCaptureOutEvent>(evt => {
                if (stickKey == MouseKey) {
                    ReleaseStick();
                }
            });
        }

        private void BeginStick(int key, Vector2 localPosition) {
            stickKey = key;

            // the stick re-centres under the thumb.
            stickOrigin = localPosition;
            var half = stickBase.resolvedStyle.width * 0.5f;
            stickBase.style.left = stickOrigin.x - half;
            stickBase.style.top = stickOrigin.y - half;
            stickBase.style.bottom = StyleKeyword.Auto;
            stickBase.AddToClassList("touch__stick-base--active");

            MoveStick(Vector2.zero);
        }

        private void MoveStick(Vector2 delta) {
            delta = Vector2.ClampMagnitude(delta, StickRadius);
            stickKnob.style.translate = new Translate(delta.x, delta.y, 0);

            // UI space grows downwards, stick "up" is positive.
            stick.Move(new Vector2(delta.x, -delta.y) / StickRadius);
        }

        private void ReleaseStick() {
            var wasMouse = stickKey == MouseKey;
            stickKey = NoKey;

            if (wasMouse && stickMousePointer != -1 && stickZone.HasPointerCapture(stickMousePointer)) {
                stickZone.ReleasePointer(stickMousePointer);
            }

            stickMousePointer = -1;

            stickKnob.style.translate = new Translate(0, 0, 0);
            stickBase.style.left = StyleKeyword.Null;
            stickBase.style.top = StyleKeyword.Null;
            stickBase.style.bottom = StyleKeyword.Null;
            stickBase.RemoveFromClassList("touch__stick-base--active");

            stick.Release();
        }

        private sealed class ButtonTarget {
            public readonly VisualElement Element;
            public readonly bool Main;
            public int Key = NoKey;

            private readonly CISOnScreenControl control;

            public ButtonTarget(VisualElement element, CISOnScreenControl control, bool main) {
                Element = element;
                this.control = control;
                Main = main;
            }

            public void Press(int key) {
                Key = key;
                Element.AddToClassList(PressedClass);
                control.Press(true);
            }

            public void Release() {
                if (Key == NoKey) {
                    return;
                }

                Key = NoKey;
                Element.RemoveFromClassList(PressedClass);
                control.Press(false);
            }
        }
    }
}
