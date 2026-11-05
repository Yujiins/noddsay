using Noddsay.Nodleihi.UI;
using UnityEngine;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow
    {
        public SmileShutterRecorder smileShutter;
        public ResultPresentationSettings resultPresentation;
        private Coroutine resultTransition;
        private void CancelResultTransition(){if(resultTransition!=null)StopCoroutine(resultTransition);resultTransition=null;}
        public int ResultMediaCount=>(smileShutter?smileShutter.Clips.Count:0)+photos.Count;
        private void StartSmileShutter(){if(smileShutter&&Stage)smileShutter.Begin(Router,Stage.Feed);}
        private void ShowTeamMemories()
        {
            foreach(var album in pages[(int)NodleihiPage.Result].GetComponentsInChildren<ResultTeamMediaView>(true))
                album.Populate(smileShutter?smileShutter.Clips:null,photos,photoTeams);
        }
        private void ClearTeamMemories()
        {
            if(pages==null||pages.Length<=(int)NodleihiPage.Result||!pages[(int)NodleihiPage.Result])return;
            foreach(var album in pages[(int)NodleihiPage.Result].GetComponentsInChildren<ResultTeamMediaView>(true))album.Clear();
        }
    }
}
