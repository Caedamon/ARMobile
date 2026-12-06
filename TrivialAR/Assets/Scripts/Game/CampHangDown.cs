using UnityEngine;

namespace Game
{
    /// <summary>
    /// Keeps a hanging part (a fishing line with its float and hook) pointing straight down, however the hand that holds the rod moves.
    /// Added by RosterStage to the line of the fishing rod. "Down" is the stage's down, so it still hangs right when the table is tilted in AR.
    /// </summary>
    public sealed class CampHangDown : MonoBehaviour
    {
        Transform _stage;

        public void Init(Transform stage) { _stage = stage; }

        void LateUpdate()
        {
            Vector3 up = _stage != null ? _stage.up : Vector3.up;
            transform.rotation = Quaternion.FromToRotation(transform.up, up) * transform.rotation;
        }
    }
}
