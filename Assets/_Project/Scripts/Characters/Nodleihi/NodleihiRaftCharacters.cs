using Noddsay.Gameplay;
using UnityEngine;

namespace Noddsay.Nodleihi.Characters
{
    /// <summary>Replaces the figures without changing raft physics or side-specific input.</summary>
    public static class NodleihiRaftCharacters
    {
        public static void Apply(KeyboardRowingBoat boat, NodleihiCharacter[] catalog, int[] picks, int team)
        {
            foreach (var seat in boat.GetComponentsInChildren<RaftRider>(true))
            {
                int player = team * 2 + (seat.Side == KeyboardRowingBoat.OarSide.Left ? 0 : 1);
                int choice = picks[player];
                if (choice < 0 || choice >= catalog.Length || !catalog[choice].rowerPrefab) continue;
                foreach (var old in seat.GetComponentsInChildren<Animator>(true))
                {
                    old.gameObject.SetActive(false);
                    Object.Destroy(old.gameObject);
                }
                var figure = Object.Instantiate(catalog[choice].rowerPrefab, seat.transform, false);
                figure.name = (player + 1) + "P · " + catalog[choice].displayName;
                var animator = figure.GetComponentInChildren<Animator>();
                animator.enabled = true; animator.Rebind();
                animator.Play("Sitting", 0, 1f); animator.Update(0f);
                seat.PreviewPaddleGrip();
                foreach (var collider in figure.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
        }
    }
}
