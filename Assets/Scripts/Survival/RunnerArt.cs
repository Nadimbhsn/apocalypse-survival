using System.Collections.Generic;
using UnityEngine;

namespace Platformer.Survival
{
    /// <summary>The painted look a stretch of the runner wears.</summary>
    public enum ArtStyle { Grass, Moss, Ember, Stone }

    /// <summary>
    /// The runner's painted world (Resources/Runner, made by the offline painter at
    /// 170.67 px per metre): crimson-grass walkways over hanging rock, violet moss for the
    /// cemetery and the storm, charred earth with embers, castle stone for the ramparts,
    /// stone slabs, thorns, toxic pools, painted props and parallax bands.
    ///
    /// Gameplay objects keep their colliders and their flat placeholder sprite, which is
    /// only hidden: the art hangs under an "Art" child that undoes the parent's scale, so
    /// it is laid out in world units and recycled with its object. Depth: the art sits a
    /// little behind z = 0 (the plane the dead and the pickups stand in) so 3D bodies are
    /// never hidden by it; draw order between sprites comes from the sorting order.
    /// </summary>
    public static class RunnerArt
    {
        public const float Ppu = 1024f / 6f;
        /// <summary>Height of the ground strip, and where its surface line sits (from the bottom).</summary>
        const float TopHeight = 128f / Ppu, TopPivot = (128f - 46f) / 128f;
        /// <summary>Width of a rounded end of the ground strip (its painted part).</summary>
        const float CornerWidth = 76f / Ppu;
        const float UnderHeight = 640f / Ppu, UnderWidth = 1024f / Ppu;
        const float WallTile = 512f / Ppu;

        // Sorting orders of the painted layers (the player and gameplay sprites sit at 0 and above).
        public const int OrderFar = -60, OrderMid = -55, OrderBackProp = -12, OrderWall = -9, OrderUnder = -7,
            OrderNearProp = -4, OrderTop = -1;
        // Depths behind the gameplay plane.
        public const float ZGround = 0.6f, ZNearProp = 1.4f, ZBackProp = 3f, ZWall = 4f;

        static readonly Dictionary<string, Sprite> sprites = new();
        static int available = -1;

        public static bool Available
        {
            get
            {
                if (available < 0) available = Resources.Load<Texture2D>("Runner/top_grass") != null ? 1 : 0;
                return available == 1;
            }
        }

        public static string Key(ArtStyle s) => s switch
        {
            ArtStyle.Moss => "moss",
            ArtStyle.Ember => "ember",
            ArtStyle.Stone => "stone",
            _ => "grass",
        };

        public static ArtStyle StyleOf(ZoneKind k) => k switch
        {
            ZoneKind.Infested or ZoneKind.Storm => ArtStyle.Moss,
            ZoneKind.Wasteland => ArtStyle.Ember,
            ZoneKind.Highway or ZoneKind.Rooftops or ZoneKind.Descent or ZoneKind.Ascent or ZoneKind.Shaft => ArtStyle.Stone,
            _ => ArtStyle.Grass,
        };

        public static Sprite Get(string name, Vector2 pivot, Vector4 border = default, float ppu = Ppu)
        {
            string key = $"{name}|{pivot.x:0.###}|{pivot.y:0.###}|{border}|{ppu}";
            if (sprites.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Runner/" + name);
            if (tex != null)
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect, border);
            sprites[key] = s;
            return s;
        }

        static readonly Dictionary<string, Sprite[]> strips = new();

        /// <summary>The frames of a horizontal strip of equal square-ish frames, centred.</summary>
        public static Sprite[] Frames(string name, int count, float ppu)
        {
            string key = name + "|" + count + "|" + ppu;
            if (strips.TryGetValue(key, out var f)) return f;
            var tex = Resources.Load<Texture2D>("Runner/" + name);
            if (tex == null) { strips[key] = null; return null; }
            int w = tex.width / count;
            f = new Sprite[count];
            for (int i = 0; i < count; i++)
                f[i] = Sprite.Create(tex, new Rect(i * w, 0, w, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            strips[key] = f;
            return f;
        }

        /// <summary>A painted prop, its pivot at its feet.</summary>
        public static Sprite Prop(string name)
        {
            var pivot = RunnerPropPivots.All.TryGetValue("prop_" + name, out var p) ? p : new Vector2(0.5f, 0.05f);
            return Get("prop_" + name, pivot);
        }

        static SpriteRenderer Child(Transform parent, string name, Sprite sprite, Vector3 localPos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>
        /// An unscaled child at the top centre of a box scaled to (width, thickness), whose
        /// children are laid out in world units; the box's own flat sprite is hidden.
        /// </summary>
        static Transform ArtRoot(GameObject box, float z = ZGround)
        {
            var sr = box.GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;
            var old = box.transform.Find("Art");
            if (old != null) Object.Destroy(old.gameObject);
            var art = new GameObject("Art").transform;
            art.SetParent(box.transform, false);
            var s = box.transform.localScale;
            art.localScale = new Vector3(1f / Mathf.Max(0.0001f, s.x), 1f / Mathf.Max(0.0001f, s.y), 1f);
            art.localPosition = new Vector3(0f, 0.5f, z);
            return art;
        }

        /// <summary>
        /// A walkway: grass (or paving) strip along the top with rounded ends, and the rock
        /// it belongs to hanging below - or, for the ramparts, a castle wall going down.
        /// </summary>
        public static void DressGround(GameObject seg, float width, float depth, ArtStyle style, bool castle = false)
        {
            var art = ArtRoot(seg);
            string k = Key(style);
            float rockTop = -0.2f;
            if (castle)
            {
                var wall = Child(art, "Wall", Get("wall_castle", new Vector2(0.5f, 1f)), new Vector3(0f, -0.15f, 0.2f), OrderWall);
                wall.drawMode = SpriteDrawMode.Tiled;
                wall.size = new Vector2(width, Mathf.Max(WallTile, depth));
                rockTop = -0.15f - depth + 0.3f;
                depth = Mathf.Clamp(width * 0.5f, 2f, 5f);
            }
            var under = Child(art, "Under", Get($"under_{k}_{Random.Range(0, 3)}", new Vector2(0.5f, 1f)), new Vector3(0f, rockTop, 0.1f), OrderUnder);
            under.flipX = Random.value < 0.5f;
            under.transform.localScale = new Vector3(width * 1.04f / UnderWidth, depth / UnderHeight, 1f);

            var top = Child(art, "Top", Get($"top_{k}", new Vector2(0.5f, TopPivot)), Vector3.zero, OrderTop);
            top.drawMode = SpriteDrawMode.Tiled;
            top.tileMode = SpriteTileMode.Continuous;
            top.size = new Vector2(Mathf.Max(0.3f, width - 2f * CornerWidth + 0.06f), TopHeight);

            var corner = Get($"corner_{k}", new Vector2(0f, TopPivot));
            if (width > 1.2f)
            {
                Child(art, "EndR", corner, new Vector3(width / 2f - CornerWidth, 0f, 0f), OrderTop);
                Child(art, "EndL", corner, new Vector3(-width / 2f + CornerWidth, 0f, 0f), OrderTop).flipX = true;
            }
            else top.size = new Vector2(width, TopHeight);
        }

        /// <summary>A thin floating slab (stepping stone, bonus ledge, debris, bounce pad).</summary>
        public static void DressSlab(GameObject box, float width, ArtStyle style, Color? tint = null)
        {
            var art = ArtRoot(box);
            string name = $"slab_{Key(style)}";
            // where each slab's walking surface is, from its top edge, and its height (px)
            var (surface, height) = name == "slab_ember" ? (12f, 128f) : (38f, 154f);
            var slab = Child(art, "Slab", Get(name, new Vector2(0.5f, 1f - surface / height), new Vector4(70f, 0f, 70f, 0f)), Vector3.zero, OrderTop);
            slab.drawMode = SpriteDrawMode.Sliced;
            slab.size = new Vector2(width + 0.15f, height / Ppu);
            if (tint.HasValue) slab.color = tint.Value;
        }

        /// <summary>A row of stone thorns with glowing tips, as tall as the hazard.</summary>
        public static void DressSpikes(GameObject box, float width, float height)
        {
            var art = ArtRoot(box, 0f);
            art.localPosition = new Vector3(0f, -0.5f, 0f);  // bottom of the box
            var tile = Get("spikes", new Vector2(0.5f, 0f));
            var sr = Child(art, "Thorns", tile, Vector3.zero, 1);
            sr.drawMode = SpriteDrawMode.Tiled;
            float tileH = 104f / Ppu;
            sr.transform.localScale = new Vector3(1f, height / tileH, 1f);
            sr.size = new Vector2(width, tileH);
        }

        /// <summary>
        /// A body of toxic liquid: a glowing surface over violet depths. surfaceOnTop false
        /// turns it into the Survol's toxic cloud ceiling (the surface faces down).
        /// </summary>
        public static void DressToxic(GameObject box, float width, float depth, bool surfaceOnTop = true)
        {
            var art = ArtRoot(box, 0.2f);
            art.localPosition = new Vector3(0f, surfaceOnTop ? 0.5f : -0.5f, 0.2f);
            var surf = Child(art, "Surface", Get("toxic", new Vector2(0.5f, 1f - 25f / 105f)), Vector3.zero, surfaceOnTop ? 1 : 2);
            surf.drawMode = SpriteDrawMode.Tiled;
            surf.size = new Vector2(width, 105f / Ppu);
            if (!surfaceOnTop) surf.flipY = true;
            if (depth > 0.6f)
            {
                var body = Child(art, "Depths", PlaceholderVisuals.Square(Color.white), new Vector3(0f, surfaceOnTop ? -depth / 2f - 0.3f : depth / 2f + 0.3f, 0.05f), 0);
                body.color = new Color(0.16f, 0.05f, 0.2f, 0.96f);
                body.transform.localScale = new Vector3(width, depth, 1f);
            }
        }

        /// <summary>A crackling arcane chain (the Survol's live cables).</summary>
        public static void DressCable(GameObject box, float width)
        {
            var art = ArtRoot(box, 0f);
            art.localPosition = Vector3.zero;
            var sr = Child(art, "Chain", Get("chain", new Vector2(0.5f, 0.5f)), Vector3.zero, 2);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(width, 75f / Ppu);
        }

        /// <summary>A stone wall surface (the tower behind the climb, the shaft, its side walls).</summary>
        public static SpriteRenderer Wall(Transform parent, Vector3 centre, Vector2 size, Color tint, int order = OrderWall)
        {
            var sr = Child(parent, "Wall", Get("wall_castle", new Vector2(0.5f, 0.5f)), centre, order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.color = tint;
            return sr;
        }

        public static SpriteRenderer Window(Transform parent, Vector3 pos, int order = OrderWall + 1)
        {
            return Child(parent, "Window", Get("window", new Vector2(0.5f, 0f)), pos, order);
        }

        /// <summary>A painted prop standing at (x, groundY), possibly mirrored, with a depth haze.</summary>
        public static GameObject PlaceProp(Transform parent, string name, float x, float groundY, bool back, float scale = 1f, Color? tint = null)
        {
            // a prop drawn as several frames (prop_<name>_0, _1, ...) plays them in a loop
            Sprite[] frames = null;
            if (Prop(name) == null)
            {
                var list = new List<Sprite>();
                for (Sprite f; (f = Prop($"{name}_{list.Count}")) != null; ) list.Add(f);
                if (list.Count > 0) frames = list.ToArray();
            }
            var sprite = frames != null ? frames[0] : Prop(name);
            if (sprite == null) return null;
            var sr = Child(parent, "Prop_" + name, sprite, new Vector3(x, groundY, back ? ZBackProp : ZNearProp), back ? OrderBackProp : OrderNearProp);
            sr.transform.localScale = Vector3.one * scale;
            sr.flipX = Random.value < 0.5f && !name.Contains("banner");
            sr.color = tint ?? Color.white;
            if (frames != null && frames.Length > 1) Flipbook.Attach(sr, frames, Random.Range(7f, 9f));
            return sr.gameObject;
        }

        /// <summary>Props that stand behind the walkway (trees, ruins, fences) and on it (bushes, tufts, rocks, graves, fire), per style.</summary>
        public static string[] BackProps(ArtStyle s, bool castle) => castle
            ? new[] { "castle_maple_0_1", "castle_maple_1_0", "castle_pine_0" }
            : s switch
            {
                ArtStyle.Moss => new[] { "moss_deadtree_0", "moss_deadtree_1", "moss_deadtree_2", "moss_deadtree_3", "moss_ironfence", "moss_pine_0", "moss_rock_0" },
                ArtStyle.Ember => new[] { "ember_burnt_0", "ember_burnt_1", "ember_burnt_2", "ember_burnt_3", "ember_rock_0", "ember_ruin_0", "ember_ruin_1", "ember_ruin_2" },
                ArtStyle.Stone => new[] { "stone_maple_0_0", "stone_maple_0_1", "stone_maple_1_0", "stone_maple_1_1", "stone_pine_0", "stone_pine_1", "stone_rock_0", "stone_ruin_0", "stone_ruin_1", "stone_ruin_2" },
                _ => new[] { "grass_maple_0_0", "grass_maple_0_1", "grass_maple_1_0", "grass_maple_1_1", "grass_maple_2_0", "grass_maple_2_1", "grass_pine_0", "grass_pine_1", "grass_rock_0", "grass_ruin_0", "grass_ruin_1", "grass_ruin_2" },
            };

        public static string[] NearProps(ArtStyle s, bool castle) => castle
            ? new[] { "castle_rock_2" }
            : s switch
            {
                ArtStyle.Moss => new[] { "moss_bush_0", "moss_grass_0_1", "moss_grass_0_2", "moss_grass_0_3", "moss_grass_1_0", "moss_grass_1_1", "moss_grass_1_2", "moss_grave_0", "moss_grave_1", "moss_grave_2", "moss_rock_1", "moss_rock_2", "moss_ruin_1", "moss_ruin_2" },
                ArtStyle.Ember => new[] { "ember_fire", "ember_rock_1", "ember_rock_2" },
                ArtStyle.Stone => new[] { "stone_bush_1", "stone_rock_1", "stone_rock_2" },
                _ => new[] { "grass_bush_0", "grass_bush_1", "grass_bush_2", "grass_grass_0_1", "grass_grass_0_2", "grass_grass_0_3", "grass_grass_1_0", "grass_grass_1_1", "grass_grass_1_2", "grass_rock_1", "grass_rock_2" },
            };
    }

    /// <summary>Plays a looping strip of frames on a sprite (the spinning coins).</summary>
    public class Flipbook : MonoBehaviour
    {
        Sprite[] frames;
        SpriteRenderer sr;
        float fps, t;

        public static Flipbook Attach(SpriteRenderer sr, Sprite[] frames, float fps)
        {
            if (frames == null || frames.Length == 0) return null;
            var f = sr.gameObject.AddComponent<Flipbook>();
            f.sr = sr;
            f.frames = frames;
            f.fps = fps;
            f.t = Random.Range(0f, frames.Length);
            sr.sprite = frames[0];
            return f;
        }

        void Update()
        {
            t += Time.deltaTime * fps;
            sr.sprite = frames[(int)t % frames.Length];
        }
    }
}
