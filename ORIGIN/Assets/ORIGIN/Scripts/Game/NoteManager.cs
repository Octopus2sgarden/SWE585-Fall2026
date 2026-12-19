// ORIGIN - hands out notes in a fixed order, whichever note room the player finds first.
using System.Collections.Generic;
using UnityEngine;

namespace Origin.Game
{
    public class NoteManager : MonoBehaviour
    {
        public static NoteManager Instance { get; private set; }
        List<string> notes = new List<string>();
        int next;
        public int ReadCount => next;
        public int Total => notes.Count;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Init(List<string> list)
        {
            notes = list ?? new List<string>();
            next = 0;
        }

        public string TakeNext()
        {
            if (notes.Count == 0) return "The page is blank.";
            if (next >= notes.Count) return notes[notes.Count - 1];
            return notes[next++];
        }
    }
}
