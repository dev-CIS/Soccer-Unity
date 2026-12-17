using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FStudio {
    public static class GameInput {
        public static string ActiveMap =>
                PlayerInput.all.First().currentActionMap.name;

        /// <summary>
        /// On-screen joystick, -1..1 on both axes. Zero when it is not being touched.
        /// </summary>
        public static Vector2 TouchMove { get; set; }

        public static void SwitchToMatchEngine() {
            // switch to game.
            var allInput = PlayerInput.all;
            foreach (var input in allInput) {
                input.SwitchCurrentActionMap("MatchEngine");
            }
            //
        }

        public static void SwitchToUI() {
            // switch to game.
            var allInput = PlayerInput.all;
            foreach (var input in allInput) {
                input.SwitchCurrentActionMap("UI");
            }
            //
        }
    }
}
