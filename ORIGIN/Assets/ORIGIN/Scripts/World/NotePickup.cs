// ORIGIN - a handwritten note. Whichever note room the player enters first gets note #1:
// the NoteManager hands them out in a fixed order so the story always unfolds the same way.
using Origin.Audio;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class NotePickup : MonoBehaviour, IInteractable
    {
        string text;

        public string Prompt => text == null ? "[E] Read the note" : "[E] Read the note again";
        public bool CanInteract => true;

        public void Interact(PlayerController player)
        {
            if (text == null) text = NoteManager.Instance != null ? NoteManager.Instance.TakeNext() : "...";
            AudioDirector.PlayAt(Sfx.Paper, transform.position, 0.8f);
            GameEvents.NoteRead(text);
        }
    }
}
