using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using Noddsay.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Entry
{
    // Base for the login, signup and team name panels: status text, busy state and request cancellation.
    public abstract class EntryView : MonoBehaviour
    {
        public TextMeshProUGUI statusText;
        public Selectable firstField;
        protected EntryFlow Flow { get; private set; }
        protected bool Busy { get; private set; }
        private CancellationTokenSource cancel;

        protected CancellationToken Token => (cancel ??= new CancellationTokenSource()).Token;

        public void Init(EntryFlow flow) => Flow = flow;

        public virtual void OnShow()
        {
            SetStatus("");
            if (firstField) firstField.Select();
        }

        protected virtual void OnDisable()
        {
            cancel?.Cancel();
            cancel?.Dispose();
            cancel = null;
            Busy = false;
        }

        protected void SetStatus(string message)
        {
            if (statusText) statusText.text = message ?? "";
        }

        protected void SetBusy(bool busy, string message = null)
        {
            Busy = busy;
            foreach (Selectable s in GetComponentsInChildren<Selectable>(true)) s.interactable = !busy || s is TMP_InputField;
            if (message != null) SetStatus(message);
        }

        protected static string Describe(Exception e)
        {
            if (e is OperationCanceledException) return null;
            if (e is HttpRequestException) return "서버에 연결하지 못했어요. 인터넷 연결을 확인해 주세요.";
            if (!(e is ApiException api))
            {
                Debug.LogException(e);
                return "알 수 없는 문제가 생겼어요. 잠시 후 다시 시도해 주세요.";
            }
            switch (api.Error?.code)
            {
                case "INVALID_CREDENTIALS": return "이메일 또는 비밀번호가 맞지 않아요.";
                case "ACCOUNT_DISABLED": return "사용할 수 없는 계정이에요. 운영팀에 문의해 주세요.";
                case "EMAIL_ALREADY_EXISTS": return "이미 가입한 이메일이에요.";
                case "TEAM_NAME_ALREADY_EXISTS": return "이미 사용 중인 팀명이에요.";
                case "RATE_LIMITED": return "요청이 너무 많아요. 잠시 후 다시 시도해 주세요.";
                case "SERVICE_UNAVAILABLE": return "서버 점검 중이에요. 잠시 후 다시 시도해 주세요.";
                case "VALIDATION_FAILED":
                    var details = api.Error.details;
                    return details != null && details.Length > 0 ? details[0].reason : "입력값을 확인해 주세요.";
                default: return $"요청을 처리하지 못했어요. ({api.Error?.code ?? api.StatusCode.ToString()})";
            }
        }
    }

    // Client-side checks that mirror the backend AuthInput rules.
    public static class EntryRules
    {
        public static string Email(string value) => (value ?? "").Trim().ToLowerInvariant();
        public static bool IsEmail(string value) => value.Length <= 254 && Regex.IsMatch(value, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        public static int CodePoints(string value)
        {
            int count = 0;
            foreach (char c in value ?? "") if (!char.IsLowSurrogate(c)) count++;
            return count;
        }
        public static bool IsPassword(string value) => CodePoints(value) >= 12 && CodePoints(value) <= 128;
        public static string Team(string value) => (value ?? "").Normalize(System.Text.NormalizationForm.FormC).Trim();
        public static bool IsTeam(string value) => Regex.IsMatch(value, "^[가-힣A-Za-z0-9_]{2,10}$");
    }
}
