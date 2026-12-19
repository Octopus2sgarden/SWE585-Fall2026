// ORIGIN - the look and sound of the game as one editable asset.
// Everything here is optional: an empty slot falls back to the built-in (code-made) version, so the
// game always runs. ORIGIN > Setup Project creates Assets/ORIGIN_Content/OriginTheme.asset with real
// material, texture and sound files, outside Assets/ORIGIN so script updates never overwrite them.
// Create another one with Assets > Create > ORIGIN > Theme and drag it onto the GameBootstrap.
using System;
using System.Collections.Generic;
using Origin.Audio;
using UnityEngine;

namespace Origin.World
{
    public enum SurfaceKind { WallInner, WallOuter, Floor, Ceiling, Metal, Door, Wood, Brass }

    [Serializable]
    public class SoundSlot
    {
        public Sfx sound;
        [Tooltip("Empty: the synthesized sound is used.")]
        public AudioClip clip;
    }

    [CreateAssetMenu(menuName = "ORIGIN/Theme (materials, paintings, sounds, props)", fileName = "OriginTheme")]
    public class OriginTheme : ScriptableObject
    {
        [Header("Surface materials (empty = built-in colour)")]
        [Tooltip("Inner walls of every room.")] public Material wallInner;
        [Tooltip("Walls, floors and ceilings that face the outside of the cube (the teal clue). Keep it clearly different from the inner walls!")]
        public Material wallOuter;
        public Material floor;
        public Material ceiling;
        [Tooltip("Grates, hatches, ladders, window grills, door handles.")] public Material metal;
        [Tooltip("Normal, rhythm and one-way door panels.")] public Material door;
        [Tooltip("Picture frames, the chair, the note crate.")] public Material wood;
        [Tooltip("Key pedestals and the core machine.")] public Material brass;
        [Tooltip("How many metres one texture repeat covers on walls, floors and ceilings (textures are not stretched).")]
        [Min(0.1f)] public float textureTileMetres = 2f;

        [Header("Layer light colours (a navigation clue: keep the three clearly different)")]
        public Color topLight = new Color(0.82f, 0.9f, 1f);
        public Color middleLight = new Color(1f, 0.82f, 0.42f);
        public Color bottomLight = new Color(0.95f, 0.28f, 0.2f);
        [Range(0f, 4f)] public float topIntensity = 1.5f;
        [Range(0f, 4f)] public float middleIntensity = 1.4f;
        [Range(0f, 4f)] public float bottomIntensity = 1.3f;

        [Header("Paintings (one per room, picked by room id; empty slot = built-in pattern)")]
        [Tooltip("Any number of images. Square images keep the built-in frame shapes, other images get a frame that matches their aspect ratio.")]
        public Texture2D[] paintings = new Texture2D[0];

        [Header("Sounds (empty = synthesized in code)")]
        public List<SoundSlot> sounds = new List<SoundSlot>();

        [Header("Props (empty = built-in shapes made of boxes)")]
        [Tooltip("Model shown instead of the glowing shards. Its colliders are removed, the trigger stays.")]
        public GameObject keyFragmentModel;
        [Tooltip("Replaces the broken chair in the start room.")]
        public GameObject startRoomProp;
        [Tooltip("Replaces the crate the notes lie on. The note is placed on top of the model.")]
        public GameObject noteCrateModel;
        [Tooltip("Random props for the free corners of the rooms (boxes, pipes, bones, plants...). Same room = same prop every run.")]
        public GameObject[] decorations = new GameObject[0];
        [Range(0f, 1f)] public float decorationChance = 0.5f;
        [Tooltip("Scale models so their largest side has the built-in size (key 0.45 m, chair 1 m, crate 0.9 m, decorations up to Decoration Size). Turn off to use the models' own scale.")]
        public bool autoFitModels = true;
        [Min(0.1f)] public float decorationSize = 1.2f;

        [Header("Final: falling cubes (after the third fragment)")]
        [Tooltip("Model of one falling cube. Empty: a plain cube. Its own colliders are replaced; it is scaled to Falling Cube Size.")]
        public GameObject fallingCubeModel;
        [Tooltip("Material for the falling cubes. Empty: the model's own material, or the inner wall material for the plain cube.")]
        public Material fallingCubeMaterial;
        [Tooltip("How many cubes fall in the game. More cubes = a heavier scene (this is the profiling challenge).")]
        [Range(0, 3000)] public int fallingCubeCount = 800;
        [Tooltip("Largest side of one cube, in metres. Keep it under 0.3 so the player can step over the pile.")]
        [Range(0.08f, 0.5f)] public float fallingCubeSize = 0.22f;

        public Material Get(SurfaceKind s)
        {
            switch (s)
            {
                case SurfaceKind.WallInner: return wallInner;
                case SurfaceKind.WallOuter: return wallOuter;
                case SurfaceKind.Floor: return floor;
                case SurfaceKind.Ceiling: return ceiling;
                case SurfaceKind.Metal: return metal;
                case SurfaceKind.Door: return door;
                case SurfaceKind.Wood: return wood;
                case SurfaceKind.Brass: return brass;
            }
            return null;
        }

        public void Set(SurfaceKind s, Material m)
        {
            switch (s)
            {
                case SurfaceKind.WallInner: wallInner = m; break;
                case SurfaceKind.WallOuter: wallOuter = m; break;
                case SurfaceKind.Floor: floor = m; break;
                case SurfaceKind.Ceiling: ceiling = m; break;
                case SurfaceKind.Metal: metal = m; break;
                case SurfaceKind.Door: door = m; break;
                case SurfaceKind.Wood: wood = m; break;
                case SurfaceKind.Brass: brass = m; break;
            }
        }

        public AudioClip Clip(Sfx s)
        {
            if (sounds == null) return null;
            foreach (var slot in sounds) if (slot != null && slot.sound == s) return slot.clip;
            return null;
        }

        public Color LightColor(int layer, int size) =>
            layer == size - 1 ? topLight : (layer == 0 ? bottomLight : middleLight);

        public float LightIntensity(int layer, int size) =>
            layer == size - 1 ? topIntensity : (layer == 0 ? bottomIntensity : middleIntensity);

        /// <summary>Keeps one sound slot per game sound, so every sound is visible in the Inspector.</summary>
        public void EnsureSoundSlots()
        {
            if (sounds == null) sounds = new List<SoundSlot>();
            foreach (Sfx s in Enum.GetValues(typeof(Sfx)))
            {
                bool found = false;
                foreach (var slot in sounds) if (slot != null && slot.sound == s) { found = true; break; }
                if (!found) sounds.Add(new SoundSlot { sound = s });
            }
        }

        void Reset() => EnsureSoundSlots();
        void OnValidate() => EnsureSoundSlots();
    }
}
