// ORIGIN - anything the player can use with E while looking at it.
using Origin.Player;

namespace Origin.World
{
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact(PlayerController player);
    }
}
