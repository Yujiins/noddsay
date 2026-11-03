using System;
using UnityEngine;

namespace Noddsay.Nodleihi
{
    public enum NodleihiPage { Title, Login, Character, Map, Tutorial, Camera, Race, Result }

    [Serializable]
    public sealed class NodleihiSession
    {
        public int[] picks = { -1, -1, -1, -1 };
        public float[] finish = { -1f, -1f };
        public int turn;
        public int preview;
        public int tutorialStep;
        public int Count { get { int n = 0; foreach (int p in picks) if (p >= 0) n++; return n; } }
        public int Owner(int character) => Array.IndexOf(picks, character);
        public bool Select(int character)
        {
            if (character < 0 || character >= 8 || turn < 0 || Owner(character) >= 0) return false;
            picks[turn] = character;
            turn = Array.FindIndex(picks, p => p < 0);
            return true;
        }
        public void Repick(int player)
        {
            if (player < 0 || player >= 4) return;
            preview = picks[player] >= 0 ? picks[player] : 0;
            picks[player] = -1;
            turn = player;
        }
        public bool Replace(int player, int character)
        {
            if (player < 0 || player >= picks.Length || character < 0 || character >= 8) return false;
            int owner = Owner(character);
            if (owner >= 0 && owner != player) return false;
            picks[player] = character;
            turn = Array.FindIndex(picks, p => p < 0);
            return true;
        }
        public void Randomize()
        {
            int[] pool = { 0, 1, 2, 3, 4, 5, 6, 7 };
            for (int i = 0; i < picks.Length; i++)
            {
                int j = UnityEngine.Random.Range(i, pool.Length);
                (pool[i], pool[j]) = (pool[j], pool[i]);
                picks[i] = pool[i];
            }
            turn = -1; preview = picks[0];
        }
        public void Reset() { for (int i = 0; i < 4; i++) picks[i] = -1; turn = preview = tutorialStep = 0; ResetRace(); }
        public void ResetRace() { finish[0] = finish[1] = -1; }
        public static string TimeText(float time)
        {
            if (time < 0) return "미완주";
            int n = Mathf.FloorToInt(time * 100);
            return $"{n / 6000:00}:{n / 100 % 60:00}.{n % 100:00}";
        }
        public int Winner => finish[0] < 0 ? (finish[1] < 0 ? -1 : 1) : (finish[1] < 0 || finish[0] <= finish[1] ? 0 : 1);
    }
}
