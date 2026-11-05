using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.Desert
{
    [RequireComponent(typeof(SphinxQuizEncounter)), DisallowMultipleComponent]
    public sealed class SphinxQuizKeyboardInput : MonoBehaviour
    {
        [SerializeField] private Key firstO = Key.Q, firstX = Key.E;
        [SerializeField] private Key secondO = Key.O, secondX = Key.P;
        private SphinxQuizEncounter encounter;

        private void Awake()
        {
            encounter = GetComponent<SphinxQuizEncounter>();
            // Keep custom Inspector bindings, while giving the second team's default clone its own keys.
            if (encounter.FirstPlayerSlot == 3 && firstO == Key.Q && firstX == Key.E)
            { firstO = Key.T; firstX = Key.Y; }
            if (encounter.SecondPlayerSlot == 4 && secondO == Key.O && secondX == Key.P)
            { secondO = Key.I; secondX = Key.U; }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || encounter.State != SphinxQuizEncounter.QuizState.Answering) return;
            int requestId = encounter.RequestId;
            Send(keyboard, requestId, encounter.FirstPlayerSlot, firstO, firstX);
            Send(keyboard, requestId, encounter.SecondPlayerSlot, secondO, secondX);
        }

        private void Send(Keyboard keyboard, int requestId, int slot, Key o, Key x)
        {
            bool circle = keyboard[o].wasPressedThisFrame, cross = keyboard[x].wasPressedThisFrame;
            if (circle == cross) return;
            encounter.SubmitMotion(requestId, slot, circle ? "CIRCLE_O" : "ESCAPE_X");
        }

        public string Hint => $"{encounter.FirstPlayerSlot}P   O: {firstO} / X: {firstX}       ·       "
            + $"{encounter.SecondPlayerSlot}P   O: {secondO} / X: {secondX}";
    }
}
