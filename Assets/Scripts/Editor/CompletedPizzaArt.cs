using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MeowAndDough.EditorTools
{
    /// <summary>
    /// Wires the four finished-pizza PNGs (Olive, Shrimp, Leaf, Cheese) without any Inspector work.
    ///
    /// Drop the PNGs anywhere under Assets/ (e.g. Assets/Art_MnD/). A file counts as finished-pizza art when its
    /// name contains "pizza" plus one of: olive, shrimp, leaf/leaves/basil, cheese - and it is NOT one of the
    /// topping layers ("..._On_Pizza"), a holder, or a generated file. Examples: "Olive Pizza.png", "Pizza_Leaf.png".
    ///
    /// Each file gets a transparent copy (white background removed, cropped to the pizza, RGBA32) under
    /// Generated/PizzaArt, scaled so the pizza is as wide as the dough on the board. That copy is assigned to the
    /// matching RecipeData:
    ///   icon        -> customer order bubble, serve tray, hand slot
    ///   bakedSprite -> the finished pizza on the oven's landing mat
    /// Re-run any time with  Meow &amp; Dough > Wire Completed Pizza Art.
    /// </summary>
    public sealed class CompletedPizzaArt : AssetPostprocessor
    {
        public enum Kind { None, Olive, Shrimp, Leaf, Cheese }

        // World size of the 72 px dough on the board (kitchen strip: 910 px = 19.2 world units).
        private const float PizzaWorldDiameter = 72f / (910f / 19.2f);

        public static Kind KindOf(string assetPath)
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith("Assets/") || !p.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) return Kind.None;
            if (p.Contains("/Generated/") || p.Contains("/MeowAndDough/Art/Dishes/")) return Kind.None;
            string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
            if (!n.Contains("pizza")) return Kind.None;
            if (n.Contains("on_pizza") || n.Contains("holder") || n.Contains("make") || n.Contains("burnt")) return Kind.None;
            if (n.Contains("olive")) return Kind.Olive;
            if (n.Contains("shrimp")) return Kind.Shrimp;
            if (n.Contains("leaf") || n.Contains("leave") || n.Contains("basil")) return Kind.Leaf;
            if (n.Contains("cheese")) return Kind.Cheese;
            return Kind.None;
        }

        // ------------------------------------------------------------ transparent cut-outs
        //
        // The source PNGs may be plain RGB with a white background (a 910x230 layout with the pizza somewhere in
        // it). Using them directly gives a big white box. So every source gets a generated copy:
        //   white background removed (flood fill from the image border, soft anti-aliased edge),
        //   cropped to the pizza, saved as RGBA PNG under Generated/PizzaArt/, imported as a sprite whose
        //   width equals the dough on the board (same size as every other food).
        // The recipes use the cut-out; the source file is never modified.

        public const string CutoutFolder = "Assets/MeowAndDough/Generated/PizzaArt";

        [InitializeOnLoadMethod]
        private static void RefreshOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (GenerateCutouts(false)) AssetDatabase.Refresh();
                WireAll();
            };
        }

        private static string CutoutPath(Kind kind) => CutoutFolder + "/" + kind + "Pizza_Cutout.png";

        private static bool IsCutout(string assetPath) =>
            assetPath.Replace('\\', '/').StartsWith(CutoutFolder + "/", System.StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessTexture()
        {
            if (!IsCutout(assetPath)) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;   // RGBA32
            importer.spritePivot = new Vector2(0.5f, 0.5f);

            int w = 0, h = 0;
            try
            {
                Texture2D probe = new Texture2D(2, 2);
                if (probe.LoadImage(File.ReadAllBytes(assetPath))) { w = probe.width; h = probe.height; }
                Object.DestroyImmediate(probe);
            }
            catch { /* size unknown: keep the default PPU */ }
            if (w > 0) importer.spritePixelsPerUnit = Mathf.Max(1f, Mathf.Max(w, h) / PizzaWorldDiameter);
        }

        /// <summary>Writes (or refreshes) the transparent cut-out of every source. True if a file was written.</summary>
        public static bool GenerateCutouts(bool force)
        {
            bool wrote = false;
            foreach (string src in FindArtPaths())
            {
                Kind kind = KindOf(src);
                string dst = CutoutPath(kind);
                if (!force && File.Exists(dst) && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src)) continue;
                byte[] png = MakeCutout(src);
                if (png == null) continue;
                Directory.CreateDirectory(CutoutFolder);
                File.WriteAllBytes(dst, png);
                wrote = true;
            }
            return wrote;
        }

        private static byte[] MakeCutout(string path)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
                int w = tex.width, h = tex.height;
                Color32[] px = tex.GetPixels32();

                bool hasAlpha = false;
                for (int i = 0; i < px.Length && !hasAlpha; i++) hasAlpha = px[i].a < 250;
                if (!hasAlpha) RemoveWhiteBackground(px, w, h);

                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a < 8) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
                if (maxX < 0) return null;
                minX = Mathf.Max(0, minX - 1); minY = Mathf.Max(0, minY - 1);
                maxX = Mathf.Min(w - 1, maxX + 1); maxY = Mathf.Min(h - 1, maxY + 1);

                int cw = maxX - minX + 1, ch = maxY - minY + 1;
                Color32[] crop = new Color32[cw * ch];
                for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    crop[y * cw + x] = px[(y + minY) * w + (x + minX)];

                Texture2D outTex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                outTex.SetPixels32(crop);
                outTex.Apply();
                byte[] png = outTex.EncodeToPNG();
                Object.DestroyImmediate(outTex);
                return png;
            }
            finally { Object.DestroyImmediate(tex); }
        }

        /// <summary>Flood fill from the border through near-white pixels; edge pixels get a soft alpha.</summary>
        private static void RemoveWhiteBackground(Color32[] px, int w, int h)
        {
            const int Solid = 232;      // min(r,g,b) at or above this = background
            const int Edge = 170;       // between Edge and Solid next to the background = anti-aliased rim
            bool[] bg = new bool[px.Length];
            Queue<int> q = new Queue<int>();
            void Seed(int i) { if (!bg[i] && MinRgb(px[i]) >= Solid) { bg[i] = true; q.Enqueue(i); } }
            for (int x = 0; x < w; x++) { Seed(x); Seed((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { Seed(y * w); Seed(y * w + w - 1); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                if (x > 0) Seed(i - 1);
                if (x < w - 1) Seed(i + 1);
                if (y > 0) Seed(i - w);
                if (y < h - 1) Seed(i + w);
            }

            for (int i = 0; i < px.Length; i++)
            {
                if (bg[i]) { px[i] = new Color32(0, 0, 0, 0); continue; }
                int x = i % w, y = i / w;
                bool rim = (x > 0 && bg[i - 1]) || (x < w - 1 && bg[i + 1]) || (y > 0 && bg[i - w]) || (y < h - 1 && bg[i + w]);
                int m = MinRgb(px[i]);
                if (!rim || m < Edge) continue;
                // Blend-against-white undo: colour = (c - 255 * (1 - a)) / a
                float a = Mathf.Clamp01((Solid - m) / (float)(Solid - Edge));
                a = Mathf.Max(a, 0.15f);
                Color32 c = px[i];
                byte Un(byte v) => (byte)Mathf.Clamp(Mathf.RoundToInt((v - 255f * (1f - a)) / a), 0, 255);
                px[i] = new Color32(Un(c.r), Un(c.g), Un(c.b), (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        private static int MinRgb(Color32 c) => Mathf.Min(c.r, Mathf.Min(c.g, c.b));

        // ------------------------------------------------------------ recipe wiring

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => KindOf(p) != Kind.None))
                EditorApplication.delayCall += () =>      // assets are not safe to edit during the import callback
                {
                    if (GenerateCutouts(false)) AssetDatabase.Refresh();
                    WireAll();
                };
        }

        [MenuItem("Meow & Dough/Wire Completed Pizza Art")]
        public static void WireAllFromMenu()
        {
            GenerateCutouts(true);
            AssetDatabase.Refresh();
            foreach (Kind k in new[] { Kind.Olive, Kind.Shrimp, Kind.Leaf, Kind.Cheese })
                if (File.Exists(CutoutPath(k))) AssetDatabase.ImportAsset(CutoutPath(k), ImportAssetOptions.ForceUpdate);
            WireAll();
        }

        /// <summary>Assigns every finished-pizza cut-out found in the project to its recipe. Safe to call repeatedly.</summary>
        public static void WireAll()
        {
            Dictionary<Kind, Sprite> sprites = new Dictionary<Kind, Sprite>();
            foreach (Kind k in new[] { Kind.Olive, Kind.Shrimp, Kind.Leaf, Kind.Cheese })
            {
                Sprite s = AssetDatabase.LoadAllAssetsAtPath(CutoutPath(k)).OfType<Sprite>().FirstOrDefault();
                if (s != null) sprites[k] = s;
            }
            if (sprites.Count == 0) return;

            int wired = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:RecipeData"))
            {
                RecipeData recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (recipe == null || recipe.cookStation != StationType.Bake) continue;
                if (!sprites.TryGetValue(KindOfRecipe(recipe), out Sprite sprite)) continue;
                if (recipe.icon == sprite && recipe.bakedSprite == sprite) continue;
                Undo.RecordObject(recipe, "Wire completed pizza art");
                recipe.icon = sprite;
                recipe.bakedSprite = sprite;
                EditorUtility.SetDirty(recipe);
                wired++;
            }
            if (wired > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[Meow & Dough] Completed pizza art wired to " + wired + " recipe(s): " +
                          string.Join(", ", sprites.Keys));
            }
        }

        private static IEnumerable<string> FindArtPaths() =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => KindOf(p) != Kind.None);

        /// <summary>Which finished pizza a recipe is, from its toppings (Tomato + Cheese + the extra one).</summary>
        public static Kind KindOfRecipe(RecipeData recipe)
        {
            bool Has(params string[] names) => recipe.ingredients.Any(i => i != null &&
                names.Any(n => i.name.ToLowerInvariant().Contains(n) ||
                               (i.displayName ?? "").ToLowerInvariant().Contains(n)));
            if (Has("olive")) return Kind.Olive;
            if (Has("shrimp")) return Kind.Shrimp;
            if (Has("basil", "leaf", "leave")) return Kind.Leaf;
            if (recipe.ingredients.Count == 2 && Has("cheese")) return Kind.Cheese;
            return Kind.None;
        }
    }
}
