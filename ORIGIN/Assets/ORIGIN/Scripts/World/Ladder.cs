// ORIGIN - ladder under a ceiling grate. Climbing is handled by the PlayerController;
// the ladder only tells it where to stand and how high it may go right now.
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class Ladder : MonoBehaviour, IInteractable
    {
        public RoomView Room;
        /// <summary>Where the climbing player's feet are kept (local XZ).</summary>
        public Vector3 ClimbSpotLocal = new Vector3(0f, 0f, 0.3f);

        public string Prompt => "[E] Climb";
        public bool CanInteract => PlayerController.Active != null && !PlayerController.Active.IsClimbing;
        public void Interact(PlayerController player) => player.BeginClimb(this);

        public Vector3 ClimbSpotWorld(float feetY)
        {
            var p = Room.transform.TransformPoint(ClimbSpotLocal);
            p.y = feetY;
            return p;
        }

        public float BottomY => Room.transform.position.y + CubeMetrics.FloorTop;

        /// <summary>Is the grate above open into another room (so the player may climb through)?</summary>
        public int RoomAboveIfOpen => Room.World.OpenAbove(Room.Id);

        public bool LeadsNowhere => Room.Layer == Room.World.Grid.Size - 1;

        /// <summary>Highest feet position: the upper floor when open, otherwise head just under the ceiling.</summary>
        public float TopY(float playerHeight)
        {
            if (RoomAboveIfOpen >= 0) return Room.transform.position.y + CubeMetrics.Height + CubeMetrics.FloorTop + 0.02f;
            return Room.transform.position.y + CubeMetrics.CeilingBottom - playerHeight - 0.05f;
        }

        /// <summary>Direction to step off at the top (towards the ladder's side of the hole).</summary>
        public Vector3 StepOffDirection => Room.transform.forward;
    }
}
