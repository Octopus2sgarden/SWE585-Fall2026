// ORIGIN - the scene side of the cube. Builds the rooms from the grid, keeps one pivot per
// horizontal layer, snaps transforms back to the grid after every turn and manages the
// vertical passages (hatch above + grate below open together).
using System.Collections.Generic;
using Origin.Core;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class CubeWorld : MonoBehaviour
    {
        public CubeGrid Grid { get; private set; }
        public LayoutData Layout { get; private set; }
        public RoomView[] Rooms { get; private set; }
        public Transform[] LayerPivots { get; private set; }
        public CoreMachine Core { get; private set; }
        public int StartRoom { get; private set; } = -1;

        float halfIndex;
        List<GameObject> exteriorSeams;

        /// <summary>Glowing cell seams on the outside: on for menu/ending shots, off while playing.</summary>
        public void SetExteriorVisible(bool on)
        {
            if (exteriorSeams == null) return;
            foreach (var s in exteriorSeams) if (s != null) s.SetActive(on);
        }

        struct VPair { public int upper, lower; public float openedAt; }
        readonly List<VPair> openPairs = new List<VPair>();

        public Vector3 Center => transform.position + new Vector3(0f, Grid.Size * CubeMetrics.Height * 0.5f, 0f);
        public float Extent => Grid.Size * CubeMetrics.Pitch * 0.5f;

        public static CubeWorld Build(LayoutData layout, Transform parent)
        {
            var go = new GameObject("Cube");
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<CubeWorld>();
            w.Construct(layout);
            return w;
        }

        void Construct(LayoutData layout)
        {
            Layout = layout;
            Grid = new CubeGrid(layout);
            int n = Grid.Size;
            halfIndex = (n - 1) * 0.5f;

            LayerPivots = new Transform[n];
            for (int y = 0; y < n; y++)
            {
                var p = new GameObject($"Layer {y}").transform;
                p.SetParent(transform, false);
                p.localPosition = new Vector3(0f, y * CubeMetrics.Height, 0f);
                if (PerfSettings.KinematicLayers)
                {
                    // One kinematic body per layer: its colliders move as a single compound
                    // instead of Unity rebuilding dozens of static colliders every frame.
                    var rb = p.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    rb.interpolation = RigidbodyInterpolation.None;
                }
                LayerPivots[y] = p;
            }

            Rooms = new RoomView[Grid.Rooms.Count];
            for (int i = 0; i < Rooms.Length; i++)
            {
                var def = Grid.Def(i);
                var view = RoomBuilder.Build(this, def, LayerPivots[def.start.y]);
                Rooms[i] = view;
                PlaceRoom(i);
            }
            StartRoom = Grid.FindRoomOfType(RoomType.Start);

            exteriorSeams = CubeFrame.Build(this);

            if (n % 2 == 1)
            {
                Core = CoreMachine.Build(transform, new Vector3(0f, (n / 2) * CubeMetrics.Height, 0f));
            }
        }

        void Start()
        {
            foreach (var r in Rooms)
                foreach (var d in r.Doors) d.SnapOpenIfNormal();
        }

        public Vector3 CellLocal(Cell c) => new Vector3((c.x - halfIndex) * CubeMetrics.Pitch, 0f, (c.z - halfIndex) * CubeMetrics.Pitch);

        /// <summary>Put a room exactly where the grid says it is.</summary>
        public void PlaceRoom(int id)
        {
            var c = Grid.PositionOf(id);
            var t = Rooms[id].transform;
            t.localPosition = CellLocal(c);
            t.localRotation = Quaternion.Euler(0f, 90f * Grid.OrientationOf(id), 0f);
        }

        /// <summary>After the animation: reset the pivot and snap every room of the layer to the grid.</summary>
        public void SnapLayer(int layer)
        {
            LayerPivots[layer].localRotation = Quaternion.identity;
            for (int i = 0; i < Rooms.Length; i++)
                if (Rooms[i].Layer == layer) PlaceRoom(i);
        }

        public Cell WorldToCell(Vector3 p)
        {
            var l = transform.InverseTransformPoint(p);
            int x = Mathf.RoundToInt(l.x / CubeMetrics.Pitch + halfIndex);
            int z = Mathf.RoundToInt(l.z / CubeMetrics.Pitch + halfIndex);
            int y = Mathf.FloorToInt((l.y + 0.05f) / CubeMetrics.Height);
            return new Cell(x, y, z);
        }

        public int RoomIdAt(Vector3 p) => Grid == null ? -1 : Grid.RoomAt(WorldToCell(p));

        public Vector3 HoleCenterWorld(int room) => Rooms[room].transform.position;

        // ------------------------------------------------------------ vertical passages

        bool IsPairOpen(int upper, int lower)
        {
            foreach (var p in openPairs) if (p.upper == upper && p.lower == lower) return true;
            return false;
        }

        void OpenPair(int upper, int lower)
        {
            if (IsPairOpen(upper, lower)) return;
            openPairs.Add(new VPair { upper = upper, lower = lower, openedAt = Time.time });
            Rooms[upper].FloorHatch?.SetOpen(true);
            Rooms[lower].CeilingGrate?.SetOpen(true);
        }

        /// <summary>Floor hatch release. Opens only if the room below has its ceiling grate lined up.</summary>
        public bool TryOpenBelow(int upper)
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Rotating) return false;
            int lower = Grid.AlignedBelow(upper);
            if (lower < 0) return false;
            OpenPair(upper, lower);
            return true;
        }

        /// <summary>Ladder: the grate above opens when the room above lines up. Returns the upper room or -1.</summary>
        public int TryOpenAbove(int lower)
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Rotating) return -1;
            int upper = Grid.AlignedAbove(lower);
            if (upper < 0) return -1;
            OpenPair(upper, lower);
            return upper;
        }

        public int OpenAbove(int lower)
        {
            foreach (var p in openPairs) if (p.lower == lower) return p.upper;
            return -1;
        }

        public void CloseAllVertical()
        {
            foreach (var p in openPairs)
            {
                Rooms[p.upper].FloorHatch?.SetOpen(false);
                Rooms[p.lower].CeilingGrate?.SetOpen(false);
            }
            openPairs.Clear();
        }

        void Update()
        {
            // Close a passage once the player has moved away from its column.
            var player = PlayerController.Active;
            for (int i = openPairs.Count - 1; i >= 0; i--)
            {
                var p = openPairs[i];
                if (Time.time - p.openedAt < 2.5f) continue;
                bool near = false;
                if (player != null)
                {
                    var hole = HoleCenterWorld(p.lower);
                    var d = player.transform.position - hole;
                    d.y = 0f;
                    near = d.magnitude < 1.6f || player.IsClimbing;
                }
                if (!near)
                {
                    Rooms[p.upper].FloorHatch?.SetOpen(false);
                    Rooms[p.lower].CeilingGrate?.SetOpen(false);
                    openPairs.RemoveAt(i);
                }
            }
        }
    }
}
