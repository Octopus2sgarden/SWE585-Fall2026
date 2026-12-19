// ORIGIN - builds one room out of primitives. Every room comes from this same "prefab" code so
// they all look alike; only the small differences (paint, grills, light colour, props) carry clues.
using Origin.Core;
using Origin.Game;
using UnityEngine;
using static Origin.World.CubeMetrics;

namespace Origin.World
{
    public static class RoomBuilder
    {
        struct Opening
        {
            public float width, bottom, height;
            public static Opening None => new Opening();
            public static Opening Door => new Opening { width = DoorWidth, bottom = 0f, height = DoorHeight };
            public static Opening Window => new Opening { width = 2.6f, bottom = 0.9f, height = 1.6f };
        }

        public static Color LayerLightColor(int layer, int size)
        {
            if (MaterialLibrary.Theme != null) return MaterialLibrary.Theme.LightColor(layer, size);
            if (layer == size - 1) return new Color(0.82f, 0.9f, 1f);      // top: cold white
            if (layer == 0) return new Color(0.95f, 0.28f, 0.2f);          // bottom: dim red
            return new Color(1f, 0.82f, 0.42f);                            // middle: yellow
        }

        static float LayerLightIntensity(int layer, int size) =>
            MaterialLibrary.Theme != null ? MaterialLibrary.Theme.LightIntensity(layer, size)
                                          : (layer == 0 ? 1.3f : (layer == size - 1 ? 1.5f : 1.4f));

        public static Vector3 DirVec(Dir d)
        {
            DirUtil.Delta(d, out int dx, out int dz);
            return new Vector3(dx, 0f, dz);
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static RoomView Build(CubeWorld world, RoomDef def, Transform parent)
        {
            var grid = world.Grid;
            int size = grid.Size;
            var go = new GameObject($"Room {def.id} {def.name}");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RoomView>();
            view.Id = def.id;
            view.Def = def;
            view.Layer = def.start.y;
            view.World = world;
            var t = go.transform;

            var matInner = MaterialLibrary.ForSurface(SurfaceKind.WallInner);
            var matOuter = MaterialLibrary.ForSurface(SurfaceKind.WallOuter);
            var matFloor = MaterialLibrary.ForSurface(SurfaceKind.Floor);
            var matCeil = MaterialLibrary.ForSurface(SurfaceKind.Ceiling);
            var matMetal = MaterialLibrary.ForSurface(SurfaceKind.Metal);

            // ---------- floor & ceiling ----------
            bool floorCore = grid.FloorFacesCore(def.id);
            bool ceilCore = grid.CeilingFacesCore(def.id);
            bool floorHole = (def.floorGrate && view.Layer > 0) || floorCore;
            bool ceilHole = (def.ceilingGrate && view.Layer < size - 1) || ceilCore || (def.ceilingGrate && def.ladder);
            Slab(t, "Floor", T * 0.5f, view.Layer == 0 ? matOuter : matFloor, floorHole);
            Slab(t, "Ceiling", Height - T * 0.5f, view.Layer == size - 1 ? matOuter : matCeil, ceilHole);

            if (floorCore) FixedGrill(t, "CoreGrillFloor", T * 0.5f, matMetal);
            else if (floorHole) view.FloorHatch = Hatch(view, GrateHatch.Kind.Floor, T * 0.5f, matMetal);

            if (ceilCore) FixedGrill(t, "CoreGrillCeiling", Height - T * 0.5f, matMetal);
            else if (ceilHole) view.CeilingGrate = Hatch(view, GrateHatch.Kind.Ceiling, Height - T * 0.5f, matMetal);

            // ---------- walls ----------
            var solidWalls = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Dir, Transform>>();
            foreach (var d in DirUtil.All)
            {
                var worldDir = grid.LocalToWorld(def.id, d);
                bool outer = grid.FacesOutside(def.id, worldDir);
                bool core = grid.FacesCore(def.id, worldDir);
                var type = def.GetLocal(d);
                var mat = outer ? matOuter : matInner;

                if (type == ConnectionType.Exit && outer)
                {
                    var frame = Wall(t, d, mat, Opening.Door);
                    BuildExit(view, frame);
                }
                else if (CubeGrid.IsDoorway(type) && !core)
                {
                    var frame = Wall(t, d, mat, Opening.Door);
                    BuildDoor(view, frame, d, type, matMetal);
                }
                else if (core)
                {
                    var frame = Wall(t, d, mat, Opening.Window);
                    WindowGrill(frame, matMetal);
                }
                else solidWalls.Add(new System.Collections.Generic.KeyValuePair<Dir, Transform>(d, Wall(t, d, mat, Opening.None)));
            }
            Paintings.Place(view, solidWalls);

            // ---------- lights ----------
            var lc = LayerLightColor(view.Layer, size);
            float li = LayerLightIntensity(view.Layer, size);
            Box(t, "Lamp", new Vector3(-1.9f, CeilingBottom - 0.06f, -1.9f), new Vector3(0.6f, 0.12f, 0.6f), MaterialLibrary.Glow(lc, 1.5f), false);
            AddPointLight(view, "MainLight", new Vector3(-1.9f, CeilingBottom - 0.45f, -1.9f), lc, li, 10f, PerfSettings.ShadowedLightsPerRoom >= 1);
            Box(t, "Sconce", new Vector3(2.7f, 2.5f, Half - T - 0.08f), new Vector3(0.35f, 0.2f, 0.16f), MaterialLibrary.Glow(lc, 1.2f), false);
            AddPointLight(view, "WallLight", new Vector3(2.7f, 2.3f, Half - T - 0.5f), lc, li * 0.55f, 7f, PerfSettings.ShadowedLightsPerRoom >= 2);

            // ---------- contents ----------
            if (def.ceilingGrate && def.ladder) BuildLadder(view, matMetal);
            switch (def.type)
            {
                case RoomType.Start: BuildChair(t); ChalkHint.Build(view); break;
                case RoomType.Note: BuildNote(t); break;
                case RoomType.Key: BuildKey(t); break;
            }
            PlaceDecorations(view);

            view.CacheRenderers();
            return view;
        }

        // ----------------------------------------------------------------------------------------

        static void AddPointLight(RoomView view, string name, Vector3 pos, Color c, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(view.transform, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.9f;
            view.AddLight(l);
        }

        static void Slab(Transform room, string name, float y, Material mat, bool hole)
        {
            var root = new GameObject(name).transform;
            root.SetParent(room, false);
            if (!hole)
            {
                MaterialLibrary.TileUVs(Box(root, "Slab", new Vector3(0f, y, 0f), new Vector3(Pitch, T, Pitch), mat));
                return;
            }
            float h = Hole * 0.5f;
            float strip = Half - h;
            MaterialLibrary.TileUVs(Box(root, "N", new Vector3(0f, y, h + strip * 0.5f), new Vector3(Pitch, T, strip), mat));
            MaterialLibrary.TileUVs(Box(root, "S", new Vector3(0f, y, -(h + strip * 0.5f)), new Vector3(Pitch, T, strip), mat));
            MaterialLibrary.TileUVs(Box(root, "E", new Vector3(h + strip * 0.5f, y, 0f), new Vector3(strip, T, Hole), mat));
            MaterialLibrary.TileUVs(Box(root, "W", new Vector3(-(h + strip * 0.5f), y, 0f), new Vector3(strip, T, Hole), mat));
        }

        static Transform Bars(Transform parent, Material mat, float thickness)
        {
            for (int i = 0; i < 6; i++)
            {
                float x = -Hole * 0.5f + Hole * (i + 0.5f) / 6f;
                Box(parent, "Bar", new Vector3(x, 0f, 0f), new Vector3(0.06f, thickness, Hole), mat, false);
            }
            Box(parent, "Cross", new Vector3(0f, 0f, 0f), new Vector3(Hole, thickness, 0.06f), mat, false);
            Box(parent, "Rim", new Vector3(0f, 0f, Hole * 0.5f - 0.04f), new Vector3(Hole, thickness, 0.08f), mat, false);
            Box(parent, "Rim", new Vector3(0f, 0f, -Hole * 0.5f + 0.04f), new Vector3(Hole, thickness, 0.08f), mat, false);
            return parent;
        }

        static GrateHatch Hatch(RoomView view, GrateHatch.Kind kind, float y, Material mat)
        {
            var root = new GameObject(kind == GrateHatch.Kind.Floor ? "FloorHatch" : "CeilingGrate");
            root.transform.SetParent(view.transform, false);
            root.transform.localPosition = new Vector3(0f, y, 0f);
            var panel = new GameObject("Panel").transform;
            panel.SetParent(root.transform, false);
            Bars(panel, mat, T * 0.5f);
            var col = panel.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(Hole, T * 0.6f, Hole);
            var h = root.AddComponent<GrateHatch>();
            h.Room = view;
            h.Where = kind;
            h.Panel = panel;
            return h;
        }

        static void FixedGrill(Transform room, string name, float y, Material mat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(room, false);
            root.localPosition = new Vector3(0f, y, 0f);
            Bars(root, mat, T * 0.8f);
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(Hole, T, Hole);
        }

        /// <summary>Builds a wall on a local side. Returns its frame: origin at the wall centre on the floor,
        /// +Z pointing out of the room, +X along the wall.</summary>
        static Transform Wall(Transform room, Dir d, Material mat, Opening op)
        {
            var n = DirVec(d);
            var frame = new GameObject("Wall " + d).transform;
            frame.SetParent(room, false);
            frame.localPosition = n * (Half - T * 0.5f);
            frame.localRotation = Quaternion.LookRotation(n, Vector3.up);
            // North/South walls run the full length, East/West stop at them, so corners never overlap.
            float len = (d == Dir.North || d == Dir.South) ? Pitch : Pitch - 2f * T;
            float h = Height - 2f * T;
            float y0 = T;
            if (op.width <= 0f)
            {
                MaterialLibrary.TileUVs(Box(frame, "Solid", new Vector3(0f, y0 + h * 0.5f, 0f), new Vector3(len, h, T), mat));
                return frame;
            }
            float side = (len - op.width) * 0.5f;
            MaterialLibrary.TileUVs(Box(frame, "Left", new Vector3(-(op.width * 0.5f + side * 0.5f), y0 + h * 0.5f, 0f), new Vector3(side, h, T), mat));
            MaterialLibrary.TileUVs(Box(frame, "Right", new Vector3(op.width * 0.5f + side * 0.5f, y0 + h * 0.5f, 0f), new Vector3(side, h, T), mat));
            if (op.bottom > 0f) MaterialLibrary.TileUVs(Box(frame, "Sill", new Vector3(0f, y0 + op.bottom * 0.5f, 0f), new Vector3(op.width, op.bottom, T), mat));
            float top = op.bottom + op.height;
            float lintel = h - top;
            if (lintel > 0f) MaterialLibrary.TileUVs(Box(frame, "Lintel", new Vector3(0f, y0 + top + lintel * 0.5f, 0f), new Vector3(op.width, lintel, T), mat));
            return frame;
        }

        static void WindowGrill(Transform frame, Material mat)
        {
            var w = Opening.Window;
            float yc = T + w.bottom + w.height * 0.5f;
            for (int i = 0; i < 9; i++)
            {
                float x = -w.width * 0.5f + w.width * (i + 0.5f) / 9f;
                Box(frame, "GrillBar", new Vector3(x, yc, 0f), new Vector3(0.05f, w.height, 0.05f), mat, false);
            }
            Box(frame, "GrillRail", new Vector3(0f, yc, 0f), new Vector3(w.width, 0.06f, 0.06f), mat, false);
            var col = frame.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, yc, 0f);
            col.size = new Vector3(w.width, w.height, T);
        }

        static void BuildDoor(RoomView view, Transform frame, Dir d, ConnectionType type, Material metal)
        {
            var panel = Box(frame, "DoorPanel", new Vector3(0f, T + DoorHeight * 0.5f, 0f), new Vector3(DoorWidth, DoorHeight, T * 0.45f),
                MaterialLibrary.ForSurface(SurfaceKind.Door)).transform;
            Box(panel, "Handle", new Vector3(0.38f, 0f, -0.7f), new Vector3(0.05f, 0.12f, 0.6f), metal, false);
            var door = frame.gameObject.AddComponent<DoorPanel>();
            door.Room = view;
            door.LocalSide = d;
            door.Type = type;
            door.Panel = panel;
            if (type == ConnectionType.Rhythm || type == ConnectionType.OneWay)
            {
                var c = type == ConnectionType.Rhythm ? new Color(1f, 0.62f, 0.15f) : new Color(0.3f, 0.55f, 1f);
                var ind = Box(frame, "Indicator", new Vector3(0f, T + DoorHeight + 0.25f, -T * 0.5f - 0.04f), new Vector3(0.32f, 0.12f, 0.08f), MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.12f)), false);
                door.Indicator = ind.GetComponent<Renderer>();
                door.IndicatorOn = MaterialLibrary.Glow(c, 3f);
                door.IndicatorOff = MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.12f));
            }
            view.Doors.Add(door);
        }

        static void BuildExit(RoomView view, Transform frame)
        {
            var dark = MaterialLibrary.Lit(new Color(0.16f, 0.15f, 0.15f), 0.5f, 0.6f);
            var panel = Box(frame, "ExitPanel", new Vector3(0f, T + 0.04f + (DoorHeight - 0.04f) * 0.5f, 0f), new Vector3(DoorWidth + 0.1f, DoorHeight - 0.04f, T * 0.6f), dark).transform;
            var exit = frame.gameObject.AddComponent<ExitDoor>();
            exit.Panel = panel;
            exit.SlotEmpty = MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.05f), 0.7f);
            exit.SlotFilled = MaterialLibrary.Glow(new Color(0.35f, 0.9f, 1f), 3f);
            exit.Slots = new Renderer[3];
            for (int i = 0; i < 3; i++)
            {
                // panel is scaled, so place the slots on the frame and parent them afterwards
                var s = Box(frame, "Slot" + i, new Vector3(-0.42f + 0.42f * i, T + 1.45f, -T * 0.3f - 0.03f), new Vector3(0.22f, 0.3f, 0.06f), exit.SlotEmpty, false);
                s.transform.SetParent(panel, true);
                exit.Slots[i] = s.GetComponent<Renderer>();
            }
            // light leaking from underneath
            var warm = new Color(1f, 0.93f, 0.78f);
            Box(frame, "LeakStrip", new Vector3(0f, T + 0.012f, -T * 0.5f - 0.12f), new Vector3(DoorWidth, 0.02f, 0.22f), MaterialLibrary.Glow(warm, 4f), false);
            var lg = new GameObject("Leak");
            lg.transform.SetParent(frame, false);
            lg.transform.localPosition = new Vector3(0f, T + 0.12f, -0.7f);
            var leak = lg.AddComponent<Light>();
            leak.type = LightType.Point; leak.color = warm; leak.range = 2.6f; leak.intensity = 1.1f; leak.shadows = LightShadows.None;
            exit.Leak = leak;
            view.AddLight(leak);
            view.Exit = exit;

            // outside: a landing and daylight, hidden until the door opens
            var outside = new GameObject("Outside");
            outside.transform.SetParent(frame, false);
            Box(outside.transform, "Landing", new Vector3(0f, T * 0.5f, T * 0.5f + 1.6f), new Vector3(3.2f, T, 3.2f), MaterialLibrary.Lit(new Color(0.6f, 0.6f, 0.58f)));
            var dg = new GameObject("Daylight");
            dg.transform.SetParent(outside.transform, false);
            dg.transform.localPosition = new Vector3(0f, 2.2f, 2.6f);
            var day = dg.AddComponent<Light>();
            day.type = LightType.Point; day.color = Color.white; day.range = 12f; day.intensity = 3f;
            outside.SetActive(false);
            exit.Outside = outside;
        }

        static void BuildLadder(RoomView view, Material metal)
        {
            var root = new GameObject("Ladder");
            root.transform.SetParent(view.transform, false);
            float z = Hole * 0.5f + 0.1f;
            float h = CeilingBottom - FloorTop;
            for (int s = -1; s <= 1; s += 2)
                Box(root.transform, "Rail", new Vector3(0.32f * s, FloorTop + h * 0.5f, z), new Vector3(0.06f, h, 0.06f), metal, false);
            for (float y = FloorTop + 0.3f; y < CeilingBottom - 0.1f; y += 0.32f)
                Box(root.transform, "Rung", new Vector3(0f, y, z), new Vector3(0.64f, 0.04f, 0.04f), metal, false);
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, FloorTop + h * 0.5f, z);
            col.size = new Vector3(0.8f, h, 0.12f);
            var ladder = root.AddComponent<Ladder>();
            ladder.Room = view;
            ladder.ClimbSpotLocal = new Vector3(0f, 0f, z - 0.5f);
            view.Ladder = ladder;
        }

        static void BuildChair(Transform room)
        {
            var theme = MaterialLibrary.Theme;
            if (theme != null && theme.startRoomProp != null)
            {
                PropUtil.SpawnOnFloor(theme.startRoomProp, room, new Vector3(1.8f, FloorTop, 1.6f), 25f, theme.autoFitModels ? 1f : 0f);
                return;
            }
            var wood = MaterialLibrary.ForSurface(SurfaceKind.Wood);
            var chair = new GameObject("BrokenChair").transform;
            chair.SetParent(room, false);
            chair.localPosition = new Vector3(1.8f, FloorTop, 1.6f);
            chair.localRotation = Quaternion.Euler(0f, 25f, 0f);
            var tilt = new GameObject("Tilted").transform;
            tilt.SetParent(chair, false);
            tilt.localRotation = Quaternion.Euler(0f, 0f, 16f);
            Box(tilt, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.06f, 0.5f), wood);
            Box(tilt, "Back", new Vector3(0f, 0.8f, 0.22f), new Vector3(0.5f, 0.65f, 0.05f), wood, false);
            Box(tilt, "Leg", new Vector3(0.21f, 0.22f, 0.21f), new Vector3(0.05f, 0.45f, 0.05f), wood, false);
            Box(tilt, "Leg", new Vector3(-0.21f, 0.22f, 0.21f), new Vector3(0.05f, 0.45f, 0.05f), wood, false);
            Box(tilt, "Leg", new Vector3(0.21f, 0.22f, -0.21f), new Vector3(0.05f, 0.45f, 0.05f), wood, false);
            var broken = Box(chair, "BrokenLeg", new Vector3(-0.6f, 0.03f, -0.3f), new Vector3(0.05f, 0.05f, 0.45f), wood, false);
            broken.transform.localRotation = Quaternion.Euler(0f, 60f, 0f);
        }

        static void BuildNote(Transform room)
        {
            var crate = Box(room, "Crate", new Vector3(-2.4f, FloorTop + 0.35f, 2.2f), new Vector3(0.9f, 0.7f, 0.7f), MaterialLibrary.ForSurface(SurfaceKind.Wood));
            float paperY = FloorTop + 0.71f;
            var theme = MaterialLibrary.Theme;
            if (theme != null && theme.noteCrateModel != null)
            {
                // the model replaces the crate's look; the box stays as an invisible collider fitted to it
                var model = PropUtil.SpawnOnFloor(theme.noteCrateModel, room, new Vector3(-2.4f, FloorTop, 2.2f), 0f, theme.autoFitModels ? 0.9f : 0f);
                Object.Destroy(crate.GetComponent<MeshRenderer>());
                Object.Destroy(crate.GetComponent<MeshFilter>());
                if (PropUtil.LocalBounds(model, room, out var b))
                {
                    crate.transform.localPosition = b.center;
                    crate.transform.localScale = Vector3.Max(b.size, new Vector3(0.2f, 0.2f, 0.2f));
                    paperY = b.max.y + 0.01f;
                }
            }
            var paper = Box(crate.transform.parent, "Note", new Vector3(-2.4f, paperY, 2.2f), new Vector3(0.3f, 0.01f, 0.4f), MaterialLibrary.Glow(MaterialLibrary.Paper, 0.4f), false);
            paper.transform.localRotation = Quaternion.Euler(0f, 17f, 0f);
            var col = paper.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(3.7f, 90f, 2.3f); // local (scaled) units: about 1.1 x 0.9 x 0.9 m around the paper and crate top
            paper.AddComponent<NotePickup>();
        }

        static void BuildKey(Transform room)
        {
            var metal = MaterialLibrary.ForSurface(SurfaceKind.Brass);
            Cyl(room, "Pedestal", new Vector3(2f, FloorTop + 0.5f, -2f), new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, metal);
            var key = new GameObject("KeyFragment");
            key.transform.SetParent(room, false);
            key.transform.localPosition = new Vector3(2f, FloorTop + 1.35f, -2f);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(key.transform, false);
            var theme = MaterialLibrary.Theme;
            if (theme != null && theme.keyFragmentModel != null)
                PropUtil.Spawn(theme.keyFragmentModel, visual, Vector3.zero, 0f, theme.autoFitModels ? 0.45f : 0f, false, true);
            else
            {
                var glow = MaterialLibrary.Glow(new Color(0.35f, 0.9f, 1f), 3f);
                var a = Box(visual, "ShardA", Vector3.zero, new Vector3(0.18f, 0.42f, 0.08f), glow, false);
                a.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
                var b = Box(visual, "ShardB", new Vector3(0.07f, -0.05f, 0f), new Vector3(0.12f, 0.28f, 0.1f), glow, false);
                b.transform.localRotation = Quaternion.Euler(10f, 40f, -25f);
            }
            var col = key.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.7f, 0.9f, 0.7f);
            var lg = new GameObject("Glow");
            lg.transform.SetParent(key.transform, false);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.35f, 0.9f, 1f); l.range = 3f; l.intensity = 1.2f; l.shadows = LightShadows.None;
            room.GetComponent<RoomView>().AddLight(l);
            var k = key.AddComponent<KeyFragment>();
            k.Visual = visual;
        }

        // Two free corners per room (south-west and north-east): away from doors, ladders, the lamp,
        // the chair, the crate and the key pedestal. The choice depends only on the room id and corner,
        // so the same room always looks the same: decorations work as landmarks, like the paintings.
        static readonly Vector3[] DecorationSpots = { new Vector3(-3.05f, 0f, -3.05f), new Vector3(3.05f, 0f, 3.05f) };

        static void PlaceDecorations(RoomView view)
        {
            var theme = MaterialLibrary.Theme;
            if (theme == null || theme.decorations == null || theme.decorations.Length == 0) return;
            for (int i = 0; i < DecorationSpots.Length; i++)
            {
                uint h = (uint)(view.Id * 73856093) ^ (uint)((i + 1) * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                float roll = (h & 0xFFFF) / 65535f;
                if (roll >= theme.decorationChance) continue;
                var prefab = theme.decorations[(int)((h >> 16) % (uint)theme.decorations.Length)];
                if (prefab == null) continue;
                var spot = DecorationSpots[i] + new Vector3(0f, FloorTop, 0f);
                var go = PropUtil.SpawnOnFloor(prefab, view.transform, spot, (h >> 8) % 360, theme.autoFitModels ? theme.decorationSize : 0f);
                // keep it inside the corner: push it away from the walls if it is wider than the spot allows
                if (PropUtil.LocalBounds(go, view.transform, out var b))
                {
                    float limit = Half - T - 0.05f;
                    var p = go.transform.localPosition;
                    if (b.max.x > limit) p.x -= b.max.x - limit;
                    if (b.min.x < -limit) p.x += -limit - b.min.x;
                    if (b.max.z > limit) p.z -= b.max.z - limit;
                    if (b.min.z < -limit) p.z += -limit - b.min.z;
                    go.transform.localPosition = p;
                }
                foreach (var l in go.GetComponentsInChildren<Light>(true)) view.AddLight(l);
            }
        }
    }
}
