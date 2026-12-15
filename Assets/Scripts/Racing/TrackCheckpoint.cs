using UnityEngine;

namespace OceanRacer.Racing
{
    /// <summary>
    /// Sequential checkpoint / finish-line trigger for Ocean Racer Track 1.
    /// Notifies Track1RaceManager on player or AI rival entry while leaving all
    /// checkpoint/gate materials and colors completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackCheckpoint : MonoBehaviour
    {
        [Header("Checkpoint Identity")]
        [Tooltip("0-based sequential index (0 = CP1, 1 = CP2, 2 = CP3). Ignored when isFinishLine = true.")]
        public int checkpointIndex = 0;
        public bool isFinishLine = false;

        private void OnTriggerEnter(Collider other)
        {
            Track1RaceManager mgr = Track1RaceManager.Instance;
            if (mgr == null || mgr.isRaceOver) return;

            if (mgr.IsPlayerCollider(other))
            {
                mgr.NotifyCheckpointTriggered(this);
                return;
            }

            if (isFinishLine)
            {
                VesbaAIBoat rivalBoat = other.GetComponentInParent<VesbaAIBoat>();
                if (rivalBoat != null)
                {
                    mgr.NotifyRivalFinished(rivalBoat);
                }
            }
        }

        public void SetActiveHighlight(bool active)
        {
            // Intentionally no-op: checkpoints retain their default materials and colors throughout the race.
        }

        public void Configure(int index, bool finishLine, Renderer[] archRenderers = null)
        {
            checkpointIndex = index;
            isFinishLine = finishLine;
        }
    }
}
