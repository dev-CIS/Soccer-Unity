using FStudio.Events;
using FStudio.MatchEngine.Events;
using UnityEngine;

namespace FStudio.MatchEngine {
    public class MatchPause {
        public static bool IsPaused { private set; get; }

        private const float PlayingTimeScale = 1.5f;

        /// <summary>Freezes the match and opens the pause menu.</summary>
        public static void Pause() {
            if (IsPaused) {
                return;
            }

            IsPaused = true;
            Time.timeScale = 0;
            EventManager.Trigger(new MatchPauseEvent());
        }

        /// <summary>
        /// Unfreezes the match and closes the pause menu. Time is restored before
        /// anyone is notified, so a failing listener cannot leave the match frozen.
        /// </summary>
        public static void Resume() {
            if (!IsPaused) {
                return;
            }

            IsPaused = false;
            Time.timeScale = PlayingTimeScale;
            EventManager.Trigger<MatchPauseEvent>(null);
        }

        public static void Toggle() {
            if (IsPaused) {
                Resume();
            } else {
                Pause();
            }
        }
    }
}
