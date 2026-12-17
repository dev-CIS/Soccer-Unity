using FStudio.Input;

namespace FStudio.MatchEngine.Input {
    internal class GeneralUserInput : InputListener {
        public GeneralUserInput(string actionMap, int playerIndex, int layer = 0) : base(actionMap, playerIndex, layer) {
            RegisterAction("Pause", PauseInput);
        }

        ~GeneralUserInput() {
            Clear();
        }

        private bool PauseInput(bool pressed) {
            if (!pressed) {
                return false;
            }

            MatchPause.Toggle();

            return true;
        }
    }
}
