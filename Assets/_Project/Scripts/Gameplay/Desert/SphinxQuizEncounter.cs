using System;
using UnityEngine;

namespace Noddsay.Desert
{
    [Serializable]
    public sealed class SphinxQuizQuestion
    {
        public string id, category, question, explanation, source;
        public bool answer;
    }

    [Serializable]
    internal sealed class SphinxQuizBank
    {
        public SphinxQuizQuestion[] questions;
    }

    [DefaultExecutionOrder(-100), RequireComponent(typeof(DesertCarpetController)), DisallowMultipleComponent]
    public sealed class SphinxQuizEncounter : MonoBehaviour
    {
        public enum QuizState { Waiting, Answering, Penalty, Cleared }
        [SerializeField] private TextAsset questionBank;
        [SerializeField, Min(1f)] private float approachDistance = 20f;
        [SerializeField, Range(1, 4)] private int firstPlayerSlot = 1;
        [SerializeField, Range(1, 4)] private int secondPlayerSlot = 2;
        [SerializeField] private SphinxPassageGate passageGate;

        public QuizState State { get; private set; }
        public SphinxQuizQuestion CurrentQuestion { get; private set; }
        public int RequestId { get; private set; }
        public int FirstPlayerSlot => firstPlayerSlot;
        public int SecondPlayerSlot => secondPlayerSlot;
        public DesertCarpetController Carpet => carpet;
        public bool? FirstAnswer { get; private set; }
        public bool? SecondAnswer { get; private set; }
        public float PenaltyRemaining => State == QuizState.Penalty ? Mathf.Max(0f, penaltyUntil - Time.time) : 0f;
        // Camera adapters request CIRCLE_O / ESCAPE_X for both 1-based slots on the main thread.
        // Cancel both requests on AnswersClosed; never treat quiz ESCAPE_X as an emergency escape.
        public event Action<SphinxQuizEncounter, int> AnswersRequested;
        public event Action<SphinxQuizEncounter, int> AnswersClosed;

        private DesertCarpetController carpet;
        private SphinxQuizQuestion[] questions;
        private bool requestOpen;
        private float penaltyUntil, feedbackUntil, clearedAt;
        private string feedback;
        private static int nextRequestId;
        private Font font;
        private GUIStyle heading, questionStyle, caption, selection;

        private void Awake()
        {
            carpet = GetComponent<DesertCarpetController>();
            if (firstPlayerSlot == secondPlayerSlot || questionBank == null)
            {
                Debug.LogError("Sphinx quiz needs a question bank and two different player slots.", this);
                enabled = false;
                return;
            }
            try { questions = JsonUtility.FromJson<SphinxQuizBank>(questionBank.text)?.questions; }
            catch (ArgumentException) { questions = null; }
            if (questions == null || questions.Length == 0 || Array.Exists(questions,
                q => q == null || string.IsNullOrWhiteSpace(q.id) || string.IsNullOrWhiteSpace(q.question)))
            {
                Debug.LogError("Sphinx quiz question bank is empty or invalid.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            carpet = GetComponent<DesertCarpetController>();
            if (passageGate == null) passageGate = UnityEngine.Object.FindAnyObjectByType<SphinxPassageGate>();
            carpet.Restarted += ResetEncounter;
            ResetEncounter();
        }

        private void OnDisable()
        {
            if (carpet == null) return;
            carpet.Restarted -= ResetEncounter;
            ResetEncounter();
        }

        private void ResetEncounter()
        {
            CloseRequest();
            if (passageGate != null) passageGate.Withdraw(this);
            State = QuizState.Waiting;
            CurrentQuestion = null;
            FirstAnswer = SecondAnswer = null;
            feedbackUntil = penaltyUntil = 0;
            carpet.SetQuizHeld(false);
        }

        private void FixedUpdate()
        {
            // Once the race ends (or before it starts) the quiz closes its requests and panel, and does not reopen.
            if (carpet.IsRaceStopped) { if (State != QuizState.Waiting) ResetEncounter(); return; }
            if (State == QuizState.Penalty && Time.time >= penaltyUntil) Release();
            if ((State != QuizState.Waiting && State != QuizState.Cleared) || !carpet.figureEight || carpet.Finished) return;
            float delta = Mathf.Repeat(carpet.CourseDistance - DesertLoopCourse.SphinxDistance
                + DesertLoopCourse.Length * .5f, DesertLoopCourse.Length) - DesertLoopCourse.Length * .5f;
            // Route distance covers both shoulders and keeps the two crossing levels separate.
            if (Mathf.Abs(delta) > approachDistance) return;
            if (passageGate == null) passageGate = UnityEngine.Object.FindAnyObjectByType<SphinxPassageGate>();
            if (State == QuizState.Cleared)
            {
                if (passageGate != null) passageGate.GrantPassage(this);
                return;
            }
            if (passageGate != null) passageGate.Register(this);
            carpet.SetQuizHeld(true);
            CurrentQuestion = PickQuestion();
            State = QuizState.Answering;
            RequestAnswers();
        }

        private SphinxQuizQuestion PickQuestion()
        {
            var otherQuizzes = UnityEngine.Object.FindObjectsByType<SphinxQuizEncounter>();
            var available = Array.FindAll(questions, question => !Array.Exists(otherQuizzes,
                other => other != this && other.gameObject.scene == gameObject.scene
                    && other.CurrentQuestion != null && other.CurrentQuestion.id == question.id));
            return available[UnityEngine.Random.Range(0, available.Length)];
        }

        private void RequestAnswers()
        {
            CloseRequest();
            FirstAnswer = SecondAnswer = null;
            RequestId = ++nextRequestId;
            requestOpen = true;
            AnswersRequested?.Invoke(this, RequestId);
        }

        private void CloseRequest()
        {
            if (!requestOpen) return;
            requestOpen = false;
            AnswersClosed?.Invoke(this, RequestId);
        }

        // Returns true only for an accepted answer. Camera and keyboard follow the same path.
        public bool SubmitMotion(int requestId, int playerSlot, string motionCode)
        {
            if (!isActiveAndEnabled || State != QuizState.Answering || !requestOpen || requestId != RequestId) return false;
            if (motionCode != "CIRCLE_O" && motionCode != "ESCAPE_X") return false;
            bool answer = motionCode == "CIRCLE_O";
            if (playerSlot == firstPlayerSlot && !FirstAnswer.HasValue) FirstAnswer = answer;
            else if (playerSlot == secondPlayerSlot && !SecondAnswer.HasValue) SecondAnswer = answer;
            else return false;
            if (!FirstAnswer.HasValue || !SecondAnswer.HasValue) return true;
            if (FirstAnswer.Value != SecondAnswer.Value)
            {
                feedback = "두 사람의 답이 달라요. 같은 답으로 다시 선택해주세요.";
                feedbackUntil = Time.time + 4f;
                RequestAnswers();
                return true;
            }
            CloseRequest();
            if (answer == CurrentQuestion.answer) Release();
            else
            {
                State = QuizState.Penalty;
                penaltyUntil = Time.time + 5f;
            }
            return true;
        }

        private void Release()
        {
            State = QuizState.Cleared;
            clearedAt = Time.time;
            if (passageGate != null) passageGate.GrantPassage(this);
            carpet.SetQuizHeld(false);
        }

        private void OnGUI()
        {
            if (State == QuizState.Waiting || carpet.IsRaceStopped || (State == QuizState.Cleared && Time.time - clearedAt > 2.5f)) return;
            if (heading == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 32);
                heading = Style(30, FontStyle.Bold);
                questionStyle = Style(27, FontStyle.Bold);
                caption = Style(19, FontStyle.Normal);
                selection = Style(30, FontStyle.Bold);
            }
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            int previousDepth = GUI.depth;
            Rect viewport = carpet.HudRect;
            float scale = Mathf.Min(viewport.width / 900f, viewport.height / 650f);
            Vector3 origin = new Vector3(viewport.x + (viewport.width - 1280 * scale) * .5f,
                viewport.y + (viewport.height - 720 * scale) * .5f, 0);
            GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * scale);
            GUI.depth = -100;
            GUI.color = Color.white;
            if (State == QuizState.Cleared)
            {
                Panel(new Rect(300, 80, 680, 90));
                GUI.Label(new Rect(310, 90, 660, 65), "통과!  다시 노를 저어 출발하세요", heading);
            }
            else
            {
                Panel(new Rect(220, 130, 840, 440));
                GUI.Label(new Rect(240, 145, 800, 45), $"{firstPlayerSlot}P · {secondPlayerSlot}P  스핑크스의 수수께끼", heading);
                GUI.Label(new Rect(265, 198, 750, 108), CurrentQuestion.question, questionStyle);
                if (State == QuizState.Penalty)
                {
                    GUI.Label(new Rect(255, 311, 770, 50), $"아쉬워요!  {Mathf.CeilToInt(PenaltyRemaining)}초 뒤 출발", heading);
                    GUI.Label(new Rect(270, 369, 740, 98), $"정답은 {(CurrentQuestion.answer ? "O" : "X")}\n{CurrentQuestion.explanation}", caption);
                    GUI.Label(new Rect(260, 506, 760, 40), "잠시 기다리면 양탄자가 풀려납니다", caption);
                }
                else
                {
                    DrawSelection(new Rect(280, 318, 340, 82), firstPlayerSlot, FirstAnswer);
                    DrawSelection(new Rect(660, 318, 340, 82), secondPlayerSlot, SecondAnswer);
                    GUI.Label(new Rect(255, 410, 770, 42), Time.time < feedbackUntil ? feedback
                        : "머리 위 O  /  가슴 앞 X  ·  두 사람이 같은 답을 선택하세요", caption);
                    var keyboard = GetComponent<SphinxQuizKeyboardInput>();
                    if (keyboard != null && keyboard.isActiveAndEnabled)
                        GUI.Label(new Rect(255, 474, 770, 42), keyboard.Hint, caption);
                    GUI.Label(new Rect(260, 524, 760, 30), "정답이면 바로 통과  ·  오답이면 5초 대기", caption);
                }
            }
            GUI.depth = previousDepth;
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private GUIStyle Style(int size, FontStyle weight) => new GUIStyle(GUI.skin.label)
        {
            font = font, fontSize = size, fontStyle = weight, alignment = TextAnchor.MiddleCenter,
            wordWrap = true, normal = { textColor = new Color(1f, .94f, .79f) }
        };

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Panel(Rect rect)
        {
            Fill(rect, new Color(.8f, .59f, .24f));
            Fill(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6), new Color(.08f, .10f, .16f, .97f));
        }

        private void DrawSelection(Rect rect, int slot, bool? answer)
        {
            Fill(rect, new Color(.15f, .19f, .26f));
            GUI.Label(rect, $"{slot}P   ·   {(answer.HasValue ? (answer.Value ? "O" : "X") : "답변 대기")}", selection);
        }

        private void OnDestroy() { if (font != null) Destroy(font); }
    }
}
