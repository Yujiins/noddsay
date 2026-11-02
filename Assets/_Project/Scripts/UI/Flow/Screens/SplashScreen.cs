using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>00 스플래시: 로고 + 로딩 바. 다 되면 버튼 없이 01 타이틀로.</summary>
    public sealed class SplashScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.Splash;

        public Image loadingFill;
        public TMP_Text loadingLabel;
        [Tooltip("샌드박스용 가짜 로딩 시간. 실제로는 리소스·모션 모델 로딩이 끝날 때 넘어가요.")]
        public float seconds = 2.2f;

        public override void OnEnter() { StartCoroutine(Load()); }

        public override void OnExit() { StopAllCoroutines(); }

        private IEnumerator Load()
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                loadingFill.fillAmount = k;
                loadingLabel.text = "불러오는 중… " + Mathf.RoundToInt(k * 100f) + "%";
                yield return null;
            }
            loadingFill.fillAmount = 1f;
            loadingLabel.text = "불러오는 중… 100%";
            yield return new WaitForSeconds(.25f);
            Flow.Go(FlowScreenId.Title);
        }
    }
}
