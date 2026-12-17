
using UnityEngine;

using System.Linq;

namespace FStudio.MatchEngine.Players.Behaviours {
    public class GKBallHoldStay : BaseBehaviour {
        private const float BALL_HOLD_TIME_MIN = 1.25f, BALL_HOLD_TIME_MAX = 3f;

        private const float CLOSER_OPPONENT_RADIUS = 10f;

        /// <summary>
        /// The keeper waits for opponents to back off, but never longer than this. Without a
        /// limit an opponent standing next to him stops the match forever.
        /// </summary>
        private const float BALL_HOLD_TIME_LIMIT = 6f;

        private float timer;

        private float deadline;

        private bool expired;

        public override sealed bool Behave(bool isAlreadyActive) {
            if (!Player.IsGKUntouchable || !Player.IsHoldingBall) {
                timer = 0f;
                expired = false;
                return false;
            }

            if (expired) {
                return false;
            }

            if (timer == 0f) {
                timer = time + Random.Range(BALL_HOLD_TIME_MIN, BALL_HOLD_TIME_MAX);
                deadline = time + BALL_HOLD_TIME_LIMIT;
            }

            var isBlocked = opponents.
                Where(x => 
                Vector3.Distance(x.Position, Player.Position) < CLOSER_OPPONENT_RADIUS || 
                !Player.IsFrontOfMe (x.Position)).Any ();

            if (isBlocked) {
                timer = time + 1;
            }

            Player.Stop(in deltaTime);
            Player.LookTo(in deltaTime, goalNet.Direction); // look to forward.

            expired = time >= timer || time >= deadline;

            return !expired;
        }
    }
}
