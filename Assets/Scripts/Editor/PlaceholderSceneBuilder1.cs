// EDITOR ONLY. Lives in a folder called "Editor", so it is never part of a build.
//
// Menu:  Meow & Dough > Build Scene (your art)
// Assembles the game scene from YOUR art in Assets/MeowAndDough/Art (background, kitchen, cats with
// 6 moods each, HUD pieces, dishes), creates the ScriptableObject data, prefabs and wires every Inspector field.
// Layout numbers were measured from your mockup (16:9).

using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MeowAndDough.EditorTools
{
    public static class PlaceholderSceneBuilder
    {
        // ------------------------------------------------------------------ paths
        private const string Root = "Assets/MeowAndDough";
        private const string ArtDir = Root + "/Art";
        private const string NewArtDir = "Assets/Art_MnD";
        private const string Gen = Root + "/Generated";
        private const string SpriteDir = Gen + "/Sprites";
        private const string DataDir = Gen + "/Data";
        private const string PrefabDir = Gen + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const string ScenePath = SceneDir + "/MeowAndDough.unity";
        public const string ScenePathPublic = ScenePath;

        // ------------------------------------------------------------------ layout (measured from the mockup)
        private const float CoreW = 19.2f, CoreH = 10.8f;                  // world units, 16:9
        private const float KPpu = 910f / 19.2f;                           // kitchen strip: pixels per world unit
        private const float BgPpu = 971f / 19.2f;                          // background: pixels per world unit
        private const float CatPpu = 133f;                                 // cat sprites (head = 2.4 world units wide)
        private const float CounterTopY = -0.547f;                         // top edge of the counter strip
        private const float StripTopPx = 282f;                             // strip origin inside the kitchen screenshot
        private const float StripLeftPx = 2f;
        private const float StripW = 910f, StripH = 230f;

        // kitchen screenshot pixel -> world position
        private static Vector2 K(float px, float py) =>
            new Vector2((px - StripLeftPx - StripW / 2f) / KPpu, CounterTopY - (py - StripTopPx) / KPpu);
        // kitchen-strip pixel (0..910, 0..230, y down) -> world position
        private static Vector2 S(float sx, float sy) =>
            new Vector2((sx - StripW / 2f) / KPpu, CounterTopY - sy / KPpu);
        // pixel offset -> world offset
        private static Vector2 Off(float dxPx, float dyPx) => new Vector2(dxPx / KPpu, -dyPx / KPpu);
        private static Vector2 Px(float wPx, float hPx) => new Vector2(wPx / KPpu, hPx / KPpu);

        // ------------------------------------------------------------------ content
        private static readonly string[] IngNames = { "Tomato", "Cheese", "Shrimp", "Basil", "Olive" };   // Tomato = the tomato SAUCE layer
        // Recipe asset names stay the same (GUIDs are kept); "Margherita" is the Leaf Pizza (Basil = the leaf topping).
        private static readonly string[] PizzaAssetNames = { "Margherita", "ShrimpPizza", "OlivePizza" };
        private static readonly string[] PizzaNames = { "Leaf Pizza", "Shrimp Pizza", "Olive Pizza" };
        private static readonly int[][] PizzaIngredients = { new[] { 0, 1, 3 }, new[] { 0, 1, 2 }, new[] { 0, 1, 4 } };
        private static readonly int[] PizzaPrice = { 600, 750, 700 };
        private static readonly string[] LookNames =
            { "Brown cap", "Pink bangs", "Purple fluff", "Blue hood", "Brown sweater", "Scarf cat", "Headphones", "Bow cat" };

        // ------------------------------------------------------------------ sprites
        private static Sprite sRounded, sCircle, sSquare, sBarLeft, sFly;                 // generated helpers
        private static Sprite sBgImg, sBgRows, sKStrip, sKRows, sPill, sSpatula, sBin;     // your art
        private static Sprite sPizzaBurnt, sRingsBurnt;
        private static Sprite[] dish = new Sprite[6];                                      // 0-2 pizzas, 3 rings, 4 juice, 5 cheese pizza
        private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        private static CatLook[] cats;
        private static Sprite sHudBar, sHudDay, sHudSat, sHudMoney, sHudPause;
        private static Sprite sManagerCat;
        private static Sprite sPizzaHolder, sPizzaMakeHolder, sPlate;
        private static Sprite sUncookedDough, sDoughBall;
        private static readonly Dictionary<string, Sprite> layerCache = new Dictionary<string, Sprite>();
        private static ManagerCatController sManagerController;
        private static PizzaLayerView sOvenPizza;
        private static Transform sDoughAnchor;
        private static Transform sHolderAnchor;
        private static ToppingsStation sToppingsStation;
        private static CookingStation sOvenStation;
        private static readonly Dictionary<string, Sprite> artCropCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Vector2> artCropCenterPx = new Dictionary<string, Vector2>();   // crop centre in strip pixels (y down)

        // ------------------------------------------------------------------ measured anchors (strip pixels, y down)
        private static readonly Vector2 StoveMatPx = new Vector2(226f, 163f);     // green mat under the stove (98 x 50 px)
        private static readonly Vector2 OvenMatPx = new Vector2(562f, 154f);      // green mat under the oven (98 x 50 px)
        private static readonly Vector2 MatInnerPx = new Vector2(94f, 46f);       // tap targets stay inside a mat
        private static readonly Vector2 PizzaPx = new Vector2(389f, 152.5f);      // dough base centre on the prep board
        private static readonly Vector2 DoughSlotPx = new Vector2(431.5f, 54f);   // raw dough slot in the topping tray
        private const float OvenPizzaScale = 46f / 72f;                           // 72 px dough fits inside the 50 px mat

        private class GameData
        {
            public IngredientData[] ingredients;
            public RecipeData[] recipes;
            public CustomerData[] customers;
            public LevelData level;
            public UpgradeData trashUpgrade;
            public UpgradeData fasterUpgrade;
            public UpgradeData patienceUpgrade;
            public FlyData flySettings;
            public ArtMnDCatalog artCatalog;
        }

        private static Color Ink => C("#5A4636");

        // ================================================================== ENTRY POINT
        [MenuItem("Meow & Dough/Build Scene (your art)")]
        public static void Build() => Run(true);

        /// <summary>confirm = false skips the "this replaces the generated folder" question (used by the first-open prompt).</summary>
        public static void Run(bool confirm)
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("Meow & Dough",
                    "TextMeshPro needs its essential resources first.\n\n" +
                    "Window > TextMeshPro > Import TMP Essential Resources\n\nThen run this menu again.", "OK");
                return;
            }
            if (!File.Exists(ProjectPath(ArtDir + "/Kitchen/kitchen_strip.png")))
            {
                EditorUtility.DisplayDialog("Meow & Dough",
                    "Your art folder is missing.\n\nCopy the whole folder  Assets/MeowAndDough/Art  from the zip " +
                    "into your project's Assets folder, then run this menu again.", "OK");
                return;
            }
            if (confirm && !EditorUtility.DisplayDialog("Meow & Dough",
                    "This builds the scene, data assets and prefabs from your art.\n\n" +
                    "It REPLACES Assets/MeowAndDough/Generated and the scene Assets/MeowAndDough/Scenes/MeowAndDough.unity " +
                    "(your art in the Art folder is never changed).\n\nContinue?", "Build", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                Progress("Preparing folders...", 0.02f);
                if (AssetDatabase.IsValidFolder(Gen)) AssetDatabase.DeleteAsset(Gen);
                EnsureFolder(SpriteDir);
                EnsureFolder(DataDir);
                EnsureFolder(PrefabDir);
                EnsureFolder(SceneDir);

                Progress("Importing your art...", 0.10f);
                artCropCache.Clear();
                artCropCenterPx.Clear();
                icons.Clear();
                LoadSprites();

                Progress("Creating data assets...", 0.55f);
                GameData data = BuildData();

                Progress("Building the scene...", 0.70f);
                BuildScene(data);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog("Meow & Dough",
                    "Done!\n\nThe scene is open now. Press Play and click START.\nScene: " + ScenePath, "OK");
            }
            catch (Exception e)
            {
                Debug.LogError("Meow & Dough builder failed: " + e);
                EditorUtility.DisplayDialog("Meow & Dough - build failed",
                    e.Message + "\n\nSee the Console for details and send me the red text.", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Meow & Dough/Build Scene (your art)", true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void Progress(string msg, float t) => EditorUtility.DisplayProgressBar("Meow & Dough", msg, t);

        // ================================================================== SMALL HELPER SPRITES (generated)
        private delegate bool Shape(float x, float y);

        private class Layer
        {
            public Shape shape;
            public Color color;
            public Layer(Shape s, Color c) { shape = s; color = c; }
        }

        private static Shape Circle(float cx, float cy, float r) =>
            (x, y) => { float dx = x - cx, dy = y - cy; return dx * dx + dy * dy <= r * r; };

        private static Shape Ellipse(float cx, float cy, float rx, float ry) =>
            (x, y) => { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f; };

        private static Shape Rect(float x0, float y0, float x1, float y1) =>
            (x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        private static Shape RoundRect(float cx, float cy, float hw, float hh, float r) =>
            (x, y) =>
            {
                float qx = Mathf.Abs(x - cx) - (hw - r);
                float qy = Mathf.Abs(y - cy) - (hh - r);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r <= 0f;
            };

        private static Texture2D Render(int size, List<Layer> layers, int ss = 3)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            float inv = 1f / (ss * ss);
            for (int py = 0; py < size; py++)
            {
                for (int pxl = 0; pxl < size; pxl++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    foreach (Layer layer in layers)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < ss; sy++)
                            for (int sx = 0; sx < ss; sx++)
                            {
                                float x = (pxl + (sx + 0.5f) / ss) / size;
                                float y = (py + (sy + 0.5f) / ss) / size;
                                if (layer.shape(x, y)) hits++;
                            }
                        if (hits == 0) continue;
                        float la = hits * inv * layer.color.a;
                        r = layer.color.r * la + r * (1f - la);
                        g = layer.color.g * la + g * (1f - la);
                        b = layer.color.b * la + b * (1f - la);
                        a = la + a * (1f - la);
                    }
                    if (a > 0.0001f) px[py * size + pxl] = new Color(r / a, g / a, b / a, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Sprite SaveGenerated(string name, Texture2D tex, float ppu, Vector4? border = null,
            SpriteAlignment align = SpriteAlignment.Center)
        {
            string assetPath = SpriteDir + "/" + name + ".png";
            File.WriteAllBytes(ProjectPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            ConfigureSprite(assetPath, ppu, align, border);
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void ConfigureSprite(string assetPath, float ppu, SpriteAlignment align, Vector4? border = null)
        {
            TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            TextureImporterSettings st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);

            bool same = imp.textureType == TextureImporterType.Sprite
                        && Mathf.Abs(imp.spritePixelsPerUnit - ppu) < 0.001f
                        && st.spriteAlignment == (int)align
                        && !imp.mipmapEnabled
                        && imp.textureCompression == TextureImporterCompression.Uncompressed
                        && (!border.HasValue || imp.spriteBorder == border.Value);
            if (same) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = 4096;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.ReadTextureSettings(st);
            st.spriteAlignment = (int)align;
            imp.SetTextureSettings(st);
            if (border.HasValue) imp.spriteBorder = border.Value;
            imp.SaveAndReimport();
        }

        // ================================================================== YOUR ART
        private static Sprite Art(string rel, float ppu, SpriteAlignment align = SpriteAlignment.Center)
        {
            string path = ArtDir + "/" + rel;
            if (!File.Exists(ProjectPath(path)))
                throw new Exception("Missing art file: " + path + "\nCopy the whole Assets/MeowAndDough/Art folder from the zip.");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.Default);
            ConfigureSprite(path, ppu, align);
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) throw new Exception("Could not load sprite: " + path);
            return s;
        }

        private static void LoadSprites()
        {
            // helpers drawn in code (rounded boxes for panels/bubbles, plain shapes, the fly)
            sRounded = SaveGenerated("ui_rounded",
                Render(128, new List<Layer> { new Layer(RoundRect(.5f, .5f, .5f, .5f, .42f), Color.white) }),
                128f, new Vector4(56, 56, 56, 56));
            sCircle = SaveGenerated("ui_circle",
                Render(128, new List<Layer> { new Layer(Circle(.5f, .5f, .5f), Color.white) }), 128f);
            sSquare = SaveGenerated("ui_square",
                Render(4, new List<Layer> { new Layer(Rect(0f, 0f, 1f, 1f), Color.white) }, 1), 4f);
            sBarLeft = SaveGenerated("bar_left",
                Render(4, new List<Layer> { new Layer(Rect(0f, 0f, 1f, 1f), Color.white) }, 1), 4f, null, SpriteAlignment.LeftCenter);
            sFly = SaveGenerated("fly", Render(96, new List<Layer>
            {
                new Layer(Ellipse(.33f, .68f, .18f, .25f), new Color(.35f, .3f, .3f, .6f)),
                new Layer(Ellipse(.33f, .68f, .15f, .22f), new Color(1f, 1f, 1f, .85f)),
                new Layer(Ellipse(.67f, .68f, .18f, .25f), new Color(.35f, .3f, .3f, .6f)),
                new Layer(Ellipse(.67f, .68f, .15f, .22f), new Color(1f, 1f, 1f, .85f)),
                new Layer(Circle(.5f, .42f, .24f), Ink),
                new Layer(Circle(.5f, .42f, .21f), C("#3B3B45")),
                new Layer(Circle(.42f, .5f, .05f), C("#E5604D")),
                new Layer(Circle(.58f, .5f, .05f), C("#E5604D")),
            }), 200f);

            // scene
            sBgImg = Art("Background/background.png", BgPpu);
            sBgRows = Art("Background/bg_rows.png", BgPpu);
            sKStrip = ArtFrom(NewArtDir + "/Kitchen_Layout.png", KPpu);
            sKRows = Art("Kitchen/kitchen_rows.png", KPpu);
            sPill = Art("Kitchen/timer_pill.png", KPpu);
            sSpatula = Art("Kitchen/spatula.png", KPpu);
            sBin = Art("Kitchen/bin.png", KPpu, SpriteAlignment.BottomCenter);

            // dishes + topping icons (native size of your kitchen art)
            // finished pizzas: the cooked layers stacked into one icon (order bubbles, tray, hand)
            string[] pizzaBase = { "Uncooked_Dough.png", "Cooked_Dough.png", "Tomato_Sauce.png", "Cheese_On_Pizza.png", "Cooked_Cheese.png" };
            dish[0] = ComposeIcon("Pizza_Margherita", Concat(pizzaBase, "Leaves_On_Pizza.png", "Cooked_Leaves.png"));
            dish[1] = ComposeIcon("Pizza_Shrimp", Concat(pizzaBase, "Cooked_Shrimp_Layer.png"));
            dish[2] = ComposeIcon("Pizza_Olive", Concat(pizzaBase, "Olives_On_Pizza.png"));
            dish[5] = ComposeIcon("Pizza_Cheese", pizzaBase);
            sDoughBall = ArtCrop("Dough_Topping.png", KPpu);
            dish[3] = ArtCrop("Cooked_Onion.png", KPpu);
            dish[4] = ArtCrop("CompletedDrink.png", KPpu);
            sPizzaHolder = ArtCrop("Pizza_Holder.png", KPpu);
            sPizzaMakeHolder = ArtCrop("PizzaMakeHolder.png", KPpu);
            sPlate = ArtCrop("Plate.png", KPpu);
            sUncookedDough = ArtCrop("Uncooked_Dough.png", KPpu);
            sPizzaBurnt = Art("Dishes/dish_pizza_burnt.png", KPpu);
            sRingsBurnt = Art("Dishes/dish_rings_burnt.png", KPpu);
            icons["Tomato"] = ArtCrop("Tomato_Topping.png", KPpu);
            icons["Cheese"] = ArtCrop("Cheese_Topping.png", KPpu);
            icons["Shrimp"] = ArtCrop("Shrimp_Topping.png", KPpu);
            icons["Basil"] = ArtCrop("Leave_Topping.png", KPpu);
            icons["Olive"] = ArtCrop("Olive_Topping.png", KPpu);
            sManagerCat = ArtCrop("cat_manager.png", 150f);

            // the 8 cats x 6 moods
            cats = new CatLook[8];
            for (int i = 0; i < 8; i++)
            {
                cats[i] = new CatLook
                {
                    name = LookNames[i],
                    happy = Art("Cats/cat" + i + "_happy.png", CatPpu),
                    neutral = Art("Cats/cat" + i + "_neutral.png", CatPpu),
                    sad = Art("Cats/cat" + i + "_sad.png", CatPpu),
                    annoyed = Art("Cats/cat" + i + "_annoyed.png", CatPpu),
                    mad = Art("Cats/cat" + i + "_mad.png", CatPpu),
                    madTeeth = Art("Cats/cat" + i + "_madTeeth.png", CatPpu),
                };
            }

            // HUD pieces
            sHudBar = Art("HUD/hud_bar.png", 100f);
            sHudDay = Art("HUD/hud_day.png", 100f);
            sHudSat = Art("HUD/hud_sat.png", 100f);
            sHudMoney = Art("HUD/hud_money.png", 100f);
            sHudPause = Art("HUD/hud_pause.png", 100f);
        }

        private static Sprite ArtFrom(string path, float ppu)
        {
            if (!File.Exists(ProjectPath(path))) throw new Exception("Missing art file: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.Default);
            ConfigureSprite(path, ppu, SpriteAlignment.Center);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new Exception("Could not load sprite: " + path);
            return sprite;
        }

        /// <summary>A full-size (910x230) layer of the kitchen art. Lines up with the strip automatically.</summary>
        private static Sprite FullLayer(string fileName)
        {
            if (layerCache.TryGetValue(fileName, out Sprite cached) && cached != null) return cached;
            Sprite s = ArtFrom(NewArtDir + "/" + fileName, KPpu);
            layerCache[fileName] = s;
            return s;
        }

        private static string[] Concat(string[] a, params string[] more)
        {
            string[] r = new string[a.Length + more.Length];
            Array.Copy(a, r, a.Length);
            Array.Copy(more, 0, r, a.Length, more.Length);
            return r;
        }

        private static Color32 Over(Color32 top, Color32 bottom)
        {
            float ta = top.a / 255f, ba = bottom.a / 255f;
            float oa = ta + ba * (1f - ta);
            if (oa <= 0f) return new Color32(0, 0, 0, 0);
            byte R(float t, float u) => (byte)Mathf.Clamp(Mathf.RoundToInt((t * ta + u * ba * (1f - ta)) / oa), 0, 255);
            return new Color32(R(top.r, bottom.r), R(top.g, bottom.g), R(top.b, bottom.b), (byte)Mathf.RoundToInt(oa * 255f));
        }

        /// <summary>Stacks several full-size layers (bottom first) and saves the cropped result as one sprite.</summary>
        private static Sprite ComposeIcon(string assetName, string[] files)
        {
            Color32[] acc = null;
            int w = 0, h = 0;
            foreach (string f in files)
            {
                string path = NewArtDir + "/" + f;
                if (!File.Exists(ProjectPath(path))) throw new Exception("Missing art file: " + path);
                Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(File.ReadAllBytes(ProjectPath(path)));
                Color32[] px = src.GetPixels32();
                if (acc == null) { w = src.width; h = src.height; acc = new Color32[px.Length]; }
                if (px.Length != acc.Length) { Object.DestroyImmediate(src); throw new Exception("Layer size mismatch: " + f); }
                for (int i = 0; i < px.Length; i++) acc[i] = Over(px[i], acc[i]);
                Object.DestroyImmediate(src);
            }
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (acc[y * w + x].a > 8)
                    { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            if (maxX < minX) throw new Exception("Composite has no visible pixels: " + assetName);
            int cw = maxX - minX + 1, ch = maxY - minY + 1;
            Color32[] outPx = new Color32[cw * ch];
            for (int y = 0; y < ch; y++) Array.Copy(acc, (minY + y) * w + minX, outPx, y * cw, cw);
            Texture2D tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            return SaveGenerated("mnd_" + assetName, tex, KPpu);
        }

        /// <summary>Centre (strip pixels, y down) of a cropped art layer, so the crop lands exactly where it was drawn.</summary>
        private static Vector2 CropCenter(string fileName)
        {
            ArtCrop(fileName, KPpu);
            return artCropCenterPx[fileName];
        }

        private static Sprite ArtCrop(string fileName, float ppu)
        {
            if (artCropCache.TryGetValue(fileName, out Sprite cached)) return cached;
            string sourcePath = NewArtDir + "/" + fileName;
            if (!File.Exists(ProjectPath(sourcePath))) throw new Exception("Missing art file: " + sourcePath);
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            source.LoadImage(File.ReadAllBytes(ProjectPath(sourcePath)));
            Color32[] pixels = source.GetPixels32();
            int minX = source.width, minY = source.height, maxX = -1, maxY = -1;
            for (int y = 0; y < source.height; y++)
                for (int x = 0; x < source.width; x++)
                    if (pixels[y * source.width + x].a > 8)
                    { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            if (maxX < minX || maxY < minY) throw new Exception("Art has no visible pixels: " + sourcePath);
            int w = maxX - minX + 1, h = maxY - minY + 1;
            Color32[] cropped = new Color32[w * h];
            for (int y = 0; y < h; y++) Array.Copy(pixels, (minY + y) * source.width + minX, cropped, y * w, w);
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels32(cropped);
            texture.Apply();
            Sprite result = SaveGenerated("mnd_" + Path.GetFileNameWithoutExtension(fileName), texture, ppu);
            artCropCache[fileName] = result;
            // texture rows are bottom-up; store the centre in top-down strip pixels so it can be placed with S()/Off()
            artCropCenterPx[fileName] = new Vector2((minX + maxX + 1) * 0.5f, source.height - (minY + maxY + 1) * 0.5f);
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(texture);
            return result;
        }

        // ================================================================== DATA ASSETS
        private static T MakeAsset<T>(string name, Action<T> init) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, DataDir + "/" + name + ".asset");
            return asset;
        }

        private static GameData BuildData()
        {
            GameData d = new GameData();

            d.ingredients = new IngredientData[IngNames.Length];
            for (int i = 0; i < IngNames.Length; i++)
            {
                string n = IngNames[i];
                d.ingredients[i] = MakeAsset<IngredientData>("Ingredient_" + n, a =>
                {
                    a.displayName = n == "Basil" ? "Leaf" : n;     // the basil topping is the "Leaf"
                    a.icon = icons[n];
                });
            }

            // 0 Leaf, 1 Shrimp, 2 Olive, 3 Onion Rings, 4 Orange Juice, 5 Cheese (Tomato + Cheese only)
            d.recipes = new RecipeData[6];
            for (int p = 0; p < 3; p++)
            {
                int idx = p;
                d.recipes[p] = MakeAsset<RecipeData>("Recipe_" + PizzaAssetNames[p], a =>
                {
                    a.displayName = PizzaNames[idx];
                    a.unlockId = PizzaAssetNames[idx] == "Margherita" ? "Margherita" : "";   // keeps the saved unlock key
                    a.icon = dish[idx];
                    a.cookStation = StationType.Bake;
                    foreach (int ing in PizzaIngredients[idx]) a.ingredients.Add(d.ingredients[ing]);
                    a.cookTime = 8f;
                    a.burnTime = 12f;
                    a.sellPriceCents = PizzaPrice[idx];
                });
            }
            d.recipes[3] = MakeAsset<RecipeData>("Recipe_OnionRings", a =>
            {
                a.displayName = "Onion Rings";
                a.icon = dish[3];
                a.cookStation = StationType.Fry;
                a.cookTime = 6f;
                a.burnTime = 10f;
                a.sellPriceCents = 450;
            });
            d.recipes[4] = MakeAsset<RecipeData>("Recipe_OrangeJuice", a =>
            {
                a.displayName = "Orange Juice";
                a.icon = dish[4];
                a.cookStation = StationType.JuiceBar;
                a.cookTime = 3f;
                a.burnTime = 0f;
                a.sellPriceCents = 300;
            });

            d.recipes[5] = MakeAsset<RecipeData>("Recipe_CheesePizza", a =>
            {
                a.displayName = "Cheese Pizza";
                a.unlockId = "CheesePizza";
                a.icon = dish[5];
                a.cookStation = StationType.Bake;
                a.ingredients.Add(d.ingredients[0]);
                a.ingredients.Add(d.ingredients[1]);
                a.cookTime = 8f;
                a.burnTime = 12f;
                a.sellPriceCents = 500;
            });
            global::MeowAndDough.EditorTools.CompletedPizzaArt.WireAll();   // finished-pizza PNGs (if present) -> icon + bakedSprite

            d.customers = new CustomerData[2];
            d.customers[0] = MakeAsset<CustomerData>("Customer_RegularCat", a =>
            {
                a.displayName = "Regular Cat";
                a.looks = new[] { cats[0], cats[1], cats[4], cats[6] };
                a.maxPatienceSeconds = 50f;
                a.complaintThreshold = 0.5f;
                a.complaintLines = new[] { "음...", "언제 나와?..", "배고파요..." };
                a.minItems = 1;
                a.maxItems = 2;
                a.tipMultiplier = 1f;
                a.spawnWeight = 3f;
            });
            d.customers[1] = MakeAsset<CustomerData>("Customer_PickyCat", a =>
            {
                a.displayName = "Picky Cat";
                a.looks = new[] { cats[2], cats[3], cats[5], cats[7] };
                a.maxPatienceSeconds = 35f;
                a.complaintThreshold = 0.5f;
                a.complaintLines = new[] { "하...", "여기 한국 아닌가?.." };
                a.minItems = 1;
                a.maxItems = 2;
                a.tipMultiplier = 1.5f;
                a.spawnWeight = 1f;
            });

            d.level = MakeAsset<LevelData>("Level_01", a =>
            {
                a.dayLengthSeconds = 240f;
                a.spawnIntervalMin = 8f;
                a.spawnIntervalMax = 14f;
                a.patienceMultiplier = 1f;
                a.overflowGraceSeconds = 20f;
                a.menu = new List<RecipeData>(OrderedMenu(d));
                a.customerTypes = new List<CustomerData>(d.customers);
            });

            d.trashUpgrade = MakeAsset<UpgradeData>("Upgrade_TrashCapacity", a =>
            {
                a.id = "trash_capacity";
                a.displayName = "쓰레기통 확장";
                a.levels = new[]
                {
                    new UpgradeData.Level { value = 3, priceCents = 0 },     // bin is full (shake + flies) at 3 items
                    new UpgradeData.Level { value = 5, priceCents = 500 },
                    new UpgradeData.Level { value = 7, priceCents = 1200 },
                };
            });

            int[] upgradePrices = { 0, 300, 600, 1000, 1500, 2100 };   // level 0 = base, levels 1..5 can be bought
            d.fasterUpgrade = MakeAsset<UpgradeData>("Upgrade_FasterCooking", a =>
            {
                a.id = ShopManager.FasterCookingId;
                a.displayName = "조리 및 오븐 속도 강화";
                a.levels = new UpgradeData.Level[upgradePrices.Length];
                for (int i = 0; i < upgradePrices.Length; i++)
                    a.levels[i] = new UpgradeData.Level { value = i * 8, priceCents = upgradePrices[i] };   // % faster
            });
            d.patienceUpgrade = MakeAsset<UpgradeData>("Upgrade_PatienceBoost", a =>
            {
                a.id = ShopManager.PatienceBoostId;
                a.displayName = "손님 인내심 증가";
                a.levels = new UpgradeData.Level[upgradePrices.Length];
                for (int i = 0; i < upgradePrices.Length; i++)
                    a.levels[i] = new UpgradeData.Level { value = i * 5, priceCents = upgradePrices[i] };   // tenths of a second
            });

            d.flySettings = MakeAsset<FlyData>("FlySettings", a => { });
            string[] artLabels = {
                "Uncooked_Dough", "Cooked_Dough", "Tomato_Sauce", "Cheese_Topping", "Shrimp_Topping",
                "Olive_Topping", "Leave_Topping", "Cooked_Cheese", "Cooked_Leaves", "Cooked_Onion",
                "Cooked_Shrimp_Layer", "Leaves_On_Pizza", "Olives_On_Pizza", "Shrimp_On_Pizza",
                "Cheese_On_Pizza", "Orange_Drink", "Orange_Drink_Topper", "CompletedDrink", "Cup",
                "Boiling_Onion", "Dough_Topping", "Tomato_Topping", "Pizza_Holder", "PizzaMakeHolder",
                "Plate", "Kitchen_Layout", "Kitchen_Layout 2", "cat_manager"
            };
            Sprite[] artSprites = new Sprite[artLabels.Length];
            for (int i = 0; i < artLabels.Length; i++)
            {
                string label = artLabels[i];
                artSprites[i] = label == "Kitchen_Layout" || label == "Kitchen_Layout 2"
                    ? ArtFrom(NewArtDir + "/" + label + ".png", KPpu)
                    : ArtCrop(label + ".png", label == "cat_manager" ? 150f : KPpu);
            }
            d.artCatalog = MakeAsset<ArtMnDCatalog>("Art_MnD_Catalog", a =>
            {
                a.labels = artLabels;
                a.sprites = artSprites;
            });
            return d;
        }

        // ================================================================== SERIALIZED-FIELD HELPERS
        private static SerializedProperty Prop(SerializedObject so, string name)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) Debug.LogError("Builder: field '" + name + "' not found on " + so.targetObject.GetType().Name);
            return p;
        }

        private static void Set(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetArray(Object target, string field, params Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float v)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.floatValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetInt(Object target, string field, int v)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.intValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetBool(Object target, string field, bool v)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.boolValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetString(Object target, string field, string v)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.stringValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetVec2(Object target, string field, Vector2 v)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Prop(so, field);
            if (p != null) { p.vector2Value = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // ================================================================== SCENE OBJECT HELPERS
        private static Color C(string hex, float alpha = 1f)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            c.a = alpha;
            return c;
        }

        private static string ProjectPath(string assetPath) =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static GameObject GO(string name, Transform parent, Vector3 localPos)
        {
            GameObject g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            return g;
        }

        /// <summary>Sprite child. Sliced = rounded 9-slice at the given size; otherwise the transform is scaled by "size".</summary>
        private static SpriteRenderer Block(Transform parent, string name, Sprite sprite, Color color,
            Vector2 pos, Vector2 size, int order, bool sliced = false)
        {
            GameObject g = GO(name, parent, pos);
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            if (sliced)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = size;
            }
            else g.transform.localScale = new Vector3(size.x, size.y, 1f);
            return sr;
        }

        private static TextMeshPro WorldText(Transform parent, string name, string text, Vector2 pos,
            float fontSize, Color color, int order, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject g = GO(name, parent, pos);
            TextMeshPro t = g.AddComponent<TextMeshPro>();
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.fontStyle = FontStyles.Bold;
            t.alignment = align;
            t.rectTransform.sizeDelta = box;
            g.GetComponent<MeshRenderer>().sortingOrder = order;
            return t;
        }

        /// <summary>Full-size art layer as a child of the layers root (positioned at the strip centre).</summary>
        private static SpriteRenderer LayerSR(Transform parent, string name, string file, int order, bool enabled)
        {
            SpriteRenderer sr = Block(parent, name, FullLayer(file), Color.white, Vector2.zero, Vector2.one, order);
            sr.enabled = enabled;
            return sr;
        }

        /// <summary>
        /// One pizza as stacked layers (raw: dough, sauce, cheese, toppings; baked: + cooked rings).
        /// The root sits on the CENTRE of the dough base ("pos"); each layer is its cropped art placed at the offset
        /// where it was drawn, so the view can be put on any holder and scaled to fit it.
        /// </summary>
        private static PizzaLayerView BuildPizzaView(Transform parent, string name, Vector2 pos, float scale, GameData data)
        {
            GameObject root = GO(name, parent, pos);
            root.transform.localScale = new Vector3(scale, scale, 1f);
            PizzaLayerView view = root.AddComponent<PizzaLayerView>();

            SpriteRenderer Layer(string layerName, string file, int order)
            {
                Vector2 c = CropCenter(file);
                SpriteRenderer sr = Block(root.transform, layerName, ArtCrop(file, KPpu), Color.white,
                    Off(c.x - PizzaPx.x, c.y - PizzaPx.y), Vector2.one, order);
                sr.enabled = false;
                return sr;
            }

            SpriteRenderer dough = Layer("UncookedDough", "Uncooked_Dough.png", 8);
            SpriteRenderer cookedDough = Layer("CookedDough", "Cooked_Dough.png", 9);

            IngredientData Ing(string n) => data.ingredients[Array.IndexOf(IngNames, n)];
            PizzaLayerView.ToppingLayer T(string ing, string raw, int rawOrder, string cooked, int cookedOrder, bool replaces) =>
                new PizzaLayerView.ToppingLayer
                {
                    ingredient = Ing(ing),
                    raw = Layer(ing + "_Raw", raw, rawOrder),
                    cooked = cooked == null ? null : Layer(ing + "_Cooked", cooked, cookedOrder),
                    cookedReplacesRaw = replaces
                };

            view.Configure(dough, cookedDough, new[]
            {
                T("Tomato", "Tomato_Sauce.png", 10, null, 0, false),
                T("Cheese", "Cheese_On_Pizza.png", 11, "Cooked_Cheese.png", 12, false),
                T("Shrimp", "Shrimp_On_Pizza.png", 13, "Cooked_Shrimp_Layer.png", 14, true),
                T("Olive", "Olives_On_Pizza.png", 15, null, 0, false),
                T("Basil", "Leaves_On_Pizza.png", 16, "Cooked_Leaves.png", 17, false),
            });
            return view;
        }

        private const float BarFullWidth = 99f / KPpu;      // progress bar inside the timer pill (99 px in your art)

        /// <summary>The "BAKING · 00:08" pill from your art, with a text label and a progress bar.</summary>
        private static TextMeshPro MakeTimer(Transform parent, Vector2 localPos, string prefix, out Transform fill)
        {
            TextMeshPro t = WorldText(parent, "TimerLabel", prefix, localPos, 2.4f, Ink, 17,
                Px(114f, 21f), TextAlignmentOptions.Top);
            Block(t.transform, "Pill", sPill, Color.white, Vector2.zero, Vector2.one, 14);
            Block(t.transform, "BarTrack", sBarLeft, C("#E6D7B4"), new Vector2(-BarFullWidth / 2f, -4.8f / KPpu),
                new Vector2(BarFullWidth, 4f / KPpu), 15);
            SpriteRenderer f = Block(t.transform, "BarFill", sBarLeft, C("#91B99D"), new Vector2(-BarFullWidth / 2f, -4.8f / KPpu),
                new Vector2(0.0001f, 4f / KPpu), 16);
            fill = f.transform;
            return t;
        }

        // ---- UI (RectTransform) helpers ----
        private static RectTransform UIObj(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)g.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform UIC(Transform parent, string name, Vector2 pos, Vector2 size) =>
            UIObj(parent, name, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), pos, size);

        private static RectTransform Stretch(Transform parent, string name, float inset)
        {
            RectTransform rt = UIObj(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        private static Image UIImage(RectTransform rt, Sprite sprite, Color color, bool sliced = true)
        {
            Image im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.color = color;
            im.raycastTarget = false;
            if (sliced) im.type = Image.Type.Sliced;
            return im;
        }

        /// <summary>Menu order: Olive (0), Shrimp (1), Leaf (2), Cheese (3) pizzas, then Onion Rings and Orange Juice.</summary>
        private static RecipeData[] OrderedMenu(GameData d) =>
            new[] { d.recipes[2], d.recipes[1], d.recipes[0], d.recipes[5], d.recipes[3], d.recipes[4] };

        private static TextMeshProUGUI UIText(Transform parent, string name, string text, float size, Color color,
            Vector2 pos, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
        {
            RectTransform rt = UIC(parent, name, pos, box);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            if (bold) t.fontStyle = FontStyles.Bold;
            return t;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, Color fill)
        {
            RectTransform rt = UIObj(parent, name, anchor, anchor, pivot, pos, size);
            UIImage(rt, sRounded, Ink);
            RectTransform f = Stretch(rt, "Fill", 5f);
            UIImage(f, sRounded, fill);
            return rt;
        }

        private static Button MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
            Color fill, float fontSize, UnityAction onClick)
        {
            RectTransform rt = UIC(parent, name, pos, size);
            Image outline = UIImage(rt, sRounded, Ink);
            outline.raycastTarget = true;
            RectTransform f = Stretch(rt, "Fill", 5f);
            UIImage(f, sRounded, fill);
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = outline;
            UIText(rt, "Label", label, fontSize, Ink, Vector2.zero, size, TextAlignmentOptions.Center, true);
            if (onClick != null) UnityEventTools.AddVoidPersistentListener(btn.onClick, onClick);
            return btn;
        }

        // ================================================================== PREFABS
        private static OrderBubbleView BuildBubble(Transform parent)
        {
            GameObject g = new GameObject("Bubble");
            g.transform.SetParent(parent, false);
            Canvas canvas = g.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            RectTransform rt = (RectTransform)g.transform;
            rt.sizeDelta = new Vector2(574f, 172f);
            rt.localScale = Vector3.one * 0.01f;
            rt.localPosition = new Vector3(0f, 2.31f, 0f);

            OrderBubbleView view = g.AddComponent<OrderBubbleView>();
            RectTransform content = Stretch(rt, "Content", 0f);

            // little tail pointing at the cat (a rotated square, half hidden behind the bubble)
            RectTransform tailOut = UIC(content, "TailOutline", new Vector2(0f, -84f), new Vector2(40f, 40f));
            tailOut.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image tailOutImg = UIImage(tailOut, sSquare, C("#8DB89A"), false);
            RectTransform outline = Stretch(content, "Outline", 0f);
            Image outlineImg = UIImage(outline, sRounded, C("#8DB89A"));
            RectTransform tailFill = UIC(content, "TailFill", new Vector2(0f, -80f), new Vector2(28f, 28f));
            tailFill.localRotation = Quaternion.Euler(0f, 0f, 45f);
            UIImage(tailFill, sSquare, C("#FFF9EA"), false);
            UIImage(Stretch(content, "Fill", 6f), sRounded, C("#FFF9EA"));

            Image[] items = new Image[2];
            GameObject[] marks = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform item = UIC(content, "Item" + (i + 1), new Vector2(-200f + i * 112f, 26f), new Vector2(104f, 74f));
                items[i] = UIImage(item, null, Color.white, false);
                items[i].preserveAspect = true;

                RectTransform done = UIC(item, "Done", new Vector2(40f, 28f), new Vector2(32f, 32f));
                UIImage(done, sCircle, C("#6FAF72"), false);
                done.gameObject.SetActive(false);
                marks[i] = done.gameObject;
            }

            TextMeshProUGUI complaint = UIText(content, "Complaint", "", 32f, Ink, new Vector2(110f, 26f),
                new Vector2(250f, 72f), TextAlignmentOptions.Left, true);
            complaint.gameObject.SetActive(false);

            RectTransform barBg = UIC(content, "BarBg", new Vector2(-40f, -50f), new Vector2(420f, 24f));
            UIImage(barBg, sRounded, C("#E8DFCF"));
            RectTransform barFill = UIC(barBg, "Fill", Vector2.zero, new Vector2(408f, 14f));
            Image fillImg = UIImage(barFill, sSquare, C("#8DB89A"), false);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 1f;

            TextMeshProUGUI percent = UIText(content, "Percent", "100%", 30f, Ink, new Vector2(205f, -50f),
                new Vector2(120f, 40f), TextAlignmentOptions.Center, true);

            Set(view, "root", content.gameObject);
            SetArray(view, "itemIcons", items[0], items[1]);
            SetArray(view, "doneMarks", marks[0], marks[1]);
            Set(view, "patienceFill", fillImg);
            Set(view, "percentLabel", percent);
            Set(view, "complaintLabel", complaint);
            SetArray(view, "outlines", outlineImg, tailOutImg);
            return view;
        }

        private static Customer BuildCustomerPrefab()
        {
            GameObject root = new GameObject("Customer");

            SpriteRenderer highlight = Block(root.transform, "Highlight", sRounded, new Color(1f, .93f, .55f, .55f),
                new Vector2(0f, .1f), new Vector2(3.1f, 3.3f), -1, true);

            // root sits at the cat's head; the sprite is placed so its head is centred here
            SpriteRenderer body = Block(root.transform, "Visual", cats[0].happy, Color.white,
                new Vector2(0f, -1.327f), Vector2.one, 0);

            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.offset = new Vector2(0f, 1.1f);
            box.size = new Vector2(3.2f, 4.2f);

            OrderBubbleView bubble = BuildBubble(root.transform);

            Customer customer = root.AddComponent<Customer>();
            CustomerDropZone zone = root.AddComponent<CustomerDropZone>();

            Set(customer, "visual", body.transform);
            Set(customer, "bodyRenderer", body);
            Set(customer, "bubble", bubble);
            Set(zone, "customer", customer);
            Set(zone, "highlight", highlight);
            Set(zone, "bounceTarget", body.transform);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Customer.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Customer>();
        }

        private static Fly BuildFlyPrefab()
        {
            GameObject root = new GameObject("Fly");
            CircleCollider2D col = root.AddComponent<CircleCollider2D>();
            col.radius = 0.35f;

            GameObject visual = GO("Visual", root.transform, Vector3.zero);
            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sFly;
            sr.sortingOrder = 50;

            Fly fly = root.AddComponent<Fly>();
            Set(fly, "sprite", sr);
            Set(fly, "visual", visual.transform);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Fly.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Fly>();
        }

        // ================================================================== SCENE
        private static void BuildScene(GameData data)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Customer customerPrefab = BuildCustomerPrefab();
            Fly flyPrefab = BuildFlyPrefab();

            // ---------------------------------------------------------------- camera
            GameObject camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.transform.position = new Vector3(0f, 0f, -10f);
            Camera cam = camGO.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CoreH / 2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = C("#F8EEDA");
            camGO.AddComponent<AudioListener>();
            ScreenFitter fitter = camGO.AddComponent<ScreenFitter>();
            SetVec2(fitter, "coreAreaSize", new Vector2(CoreW, CoreH));
            SetVec2(fitter, "hudReferenceResolution", new Vector2(1920f, 1080f));

            // ---------------------------------------------------------------- background (your art + colour bands for wider screens)
            Transform bg = GO("Background", null, Vector3.zero).transform;
            float bgH = 544f / BgPpu;
            Block(bg, "TopFill", sSquare, C("#F8EEDA"), new Vector2(0f, bgH / 2f + 15f), new Vector2(80f, 30f), -23);
            Block(bg, "BgBands", sBgRows, Color.white, Vector2.zero, new Vector2(80f * BgPpu, 1f), -22);
            Block(bg, "Background", sBgImg, Color.white, Vector2.zero, Vector2.one, -20);

            // player card text (the card itself is part of your background art)
            TextMeshPro nameText = WorldText(bg, "PlayerName", "요리사", new Vector2(0f, 1.196f), 3f, Ink, -19, new Vector2(2.8f, 0.5f));
            TextMeshPro bioText = WorldText(bg, "PlayerBio", "아늑한 고양이 요리사", new Vector2(0f, 0.83f), 1.9f, Ink, -19, new Vector2(2.8f, 0.4f));
            bioText.fontStyle = FontStyles.Normal;

            // ---------------------------------------------------------------- kitchen strip (in FRONT of the cats)
            Transform kitchen = GO("Kitchen", null, Vector3.zero).transform;
            float stripCenterY = CounterTopY - (StripH / KPpu) / 2f;
            Block(kitchen, "BottomFill", sSquare, C("#D7B18A"), new Vector2(0f, -CoreH / 2f - 15f), new Vector2(80f, 30f), 4);
            Block(kitchen, "KitchenBands", sKRows, Color.white, new Vector2(0f, stripCenterY), new Vector2(80f * KPpu, 1f), 4);
            SpriteRenderer kitchenBackground = Block(kitchen, "KitchenStrip", sKStrip, Color.white, new Vector2(0f, stripCenterY), Vector2.one, 5);

            // ---------------------------------------------------------------- art layers (full-size, aligned with the strip)
            // Every Procreate layer is 910x230 like the strip, so it is placed at the strip centre and lines up by itself.
            // They live outside the stations so a station "pop" never moves them.
            Vector2 stripCenter = new Vector2(0f, stripCenterY);
            Transform layers = GO("KitchenLayers", kitchen, stripCenter).transform;
            // Holders (cropped art, sorting 7: above the strip, below food):
            //   prep board directly below the topping tray, and the landing peel scaled to fit INSIDE the oven's green mat.
            Block(kitchen, "PrepHolder_Board", ArtCrop("PizzaMakeHolder.png", KPpu), Color.white,
                S(CropCenter("PizzaMakeHolder.png").x, CropCenter("PizzaMakeHolder.png").y), Vector2.one, 7);
            Block(kitchen, "OvenLandingHolder_Peel", ArtCrop("Pizza_Holder.png", KPpu), Color.white,
                S(CropCenter("Pizza_Holder.png").x, CropCenter("Pizza_Holder.png").y), new Vector2(0.8f, 0.8f), 7);

            // ---------------------------------------------------------------- customer slots (where the "ORDER" labels are)
            float headY = 0.83f;
            float[] slotX = { -3.99f, 3.88f };
            string[] slotNames = { "CustomerSlot_Left", "CustomerSlot_Right" };
            CustomerSlot[] slots = new CustomerSlot[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject sg = GO(slotNames[i], null, new Vector3(slotX[i], headY, 0f));
                slots[i] = sg.AddComponent<CustomerSlot>();     // labels are already drawn in your art
            }

            // ---------------------------------------------------------------- flies
            GameObject flyGO = GO("FlyEvent", null, new Vector3(0f, -2.95f, 0f));
            BoxCollider2D flyArea = flyGO.AddComponent<BoxCollider2D>();
            flyArea.isTrigger = true;
            flyArea.size = new Vector2(17.5f, 3.3f);
            FlyEventManager flyMgr = flyGO.AddComponent<FlyEventManager>();
            Set(flyMgr, "flyPrefab", flyPrefab);
            Set(flyMgr, "flyData", data.flySettings);
            Set(flyMgr, "flyArea", flyArea);

            // ---------------------------------------------------------------- stations (invisible colliders on top of your art + live dish sprites)
            ToppingsStation toppings;

            // Juice bar
            {
                GameObject r = GO("JuiceBar", kitchen, K(93f, 396f));
                r.AddComponent<BoxCollider2D>().size = Px(110f, 156f);
                SpriteRenderer d = LayerSR(layers, "Juice_Cup", "Cup.png", 12, true);
                SpriteRenderer liquid = LayerSR(layers, "Juice_Liquid", "Orange_Drink.png", 13, false);
                Transform fill;
                TextMeshPro timer = MakeTimer(r.transform, K(92f, 346f) - K(93f, 396f), "섞는 중", out fill);
                CookingStation st = r.AddComponent<CookingStation>();
                Set(st, "autoRecipe", data.recipes[4]);
                Set(st, "dishRenderer", d);
                Set(st, "emptySprite", FullLayer("Cup.png"));                 // empty cup stays visible
                Set(st, "cookingSprite", FullLayer("Cup.png"));
                Set(st, "doneSprite", FullLayer("CompletedDrink.png"));       // glass + drink + orange slice
                Set(st, "overlayRenderer", liquid);
                Set(st, "overlayCookingSprite", FullLayer("Orange_Drink.png"));
                Set(st, "progressTrack", timer.transform.Find("BarTrack").gameObject);
                Set(st, "timerLabel", timer);
                SetString(st, "timerPrefix", "섞는 중");
                Set(st, "progressBar", fill);
                SetFloat(st, "progressBarFullWidth", BarFullWidth);
            }

            // Fry pan
            {
                Vector2 fryPos = K(224f, 410f);                                 // strip (222, 128)
                Vector2 fryPx = new Vector2(222f, 128f);
                GameObject r = GO("Fry", kitchen, fryPos);
                BoxCollider2D panTarget = r.AddComponent<BoxCollider2D>();     // pan + burner only, NOT the knob panel
                panTarget.offset = Off(227f - fryPx.x, 63f - fryPx.y);
                panTarget.size = Px(90f, 66f);
                // The plate (and its tap target) sit centred INSIDE the green mat below the stove.
                SpriteRenderer d = Block(r.transform, "Dish", sPlate, Color.white,
                    Off(StoveMatPx.x - fryPx.x, StoveMatPx.y - fryPx.y), Vector2.one, 12);
                d.gameObject.AddComponent<BoxCollider2D>().size = Px(MatInnerPx.x, MatInnerPx.y);
                SpriteRenderer onion = Block(d.transform, "Overlay", null, Color.white, Vector2.zero, Vector2.one, 13);
                onion.enabled = false;
                Transform fill;
                TextMeshPro timer = MakeTimer(r.transform, K(224f, 331f) - K(224f, 410f), "튀기는 중", out fill);
                CookingStation st = r.AddComponent<CookingStation>();
                Set(st, "autoRecipe", data.recipes[3]);
                Set(st, "dishRenderer", d);
                Set(st, "emptySprite", sPlate);                                 // plate on the mat stays visible
                Set(st, "overlayRenderer", onion);
                Set(st, "overlayCookingSprite", ArtCrop("Boiling_Onion.png", KPpu));   // onion boiling in the pan
                Set(st, "overlayDoneSprite", ArtCrop("Cooked_Onion.png", KPpu));       // finished rings on the plate
                SetBool(st, "overrideOverlayPositions", true);
                SetBool(st, "useOutputMat", true);      // cooked onion stays in the pan until clicked onto the plate
                Vector2 onionPx = CropCenter("Boiling_Onion.png");
                SetVec2(st, "overlayCookingPosition", Off(onionPx.x - fryPx.x, onionPx.y - fryPx.y));
                SetVec2(st, "overlayDonePosition", Off(StoveMatPx.x - fryPx.x, StoveMatPx.y - 3f - fryPx.y));
                Set(st, "progressTrack", timer.transform.Find("BarTrack").gameObject);
                Set(st, "burntSprite", sRingsBurnt);
                Set(st, "timerLabel", timer);
                SetString(st, "timerPrefix", "튀기는 중");
                Set(st, "progressBar", fill);
                SetFloat(st, "progressBarFullWidth", BarFullWidth);
            }

            // Toppings tray: the preview pill above the tray shows chosen toppings (tap it to throw them away)
            {
                Vector2 previewPos = K(392f, 402f);
                GameObject r = GO("Toppings", kitchen, previewPos);
                toppings = r.AddComponent<ToppingsStation>();

                // The pill sits ABOVE the tray, so it never covers the dough/pizza on the prep board below the tray.
                GameObject preview = GO("Preview", r.transform, S(388f, 24f) - previewPos);
                preview.AddComponent<BoxCollider2D>().size = Px(114f, 21f);
                Block(preview.transform, "Pill", sPill, Color.white, Vector2.zero, Vector2.one, 14);
                SpriteRenderer[] slotsSr = new SpriteRenderer[3];
                float[] sx = { -26f, 0f, 26f };
                for (int i = 0; i < 3; i++)
                    slotsSr[i] = Block(preview.transform, "Preview" + (i + 1), null, Color.white, Off(sx[i], 0f), new Vector2(.42f, .42f), 16);

                // bowl centres = centres of your topping layers (strip pixels)
                string[] bowlName = { "Shrimp", "Tomato", "Basil", "Cheese", "Olive" };
                Vector2[] bowlPx = { new Vector2(349f, 58f), new Vector2(387.5f, 58.5f), new Vector2(347.5f, 88.5f),
                                     new Vector2(389f, 88.5f), new Vector2(429.5f, 89.5f) };
                for (int i = 0; i < bowlName.Length; i++)
                {
                    int ingIndex = Array.IndexOf(IngNames, bowlName[i]);
                    GameObject bowl = GO("Bowl_" + bowlName[i], kitchen, S(bowlPx[i].x, bowlPx[i].y));
                    bowl.AddComponent<CircleCollider2D>().radius = 14.2f / KPpu;   // stays inside its own slot (no overlap)
                    Block(bowl.transform, "IngredientIcon", icons[bowlName[i]], Color.white, Vector2.zero, Vector2.one, 10);
                    ToppingBowl tb = bowl.AddComponent<ToppingBowl>();
                    Set(tb, "ingredient", data.ingredients[ingIndex]);
                    Set(tb, "station", toppings);
                }

                // Anchors followed by the EventSystem UI drag layer:
                //  source = the raw dough ball in the tray, holder = the CUTTING BOARD in the middle (not the oven mat).
                sHolderAnchor = GO("DoughHolderAnchor", kitchen, S(PizzaPx.x, PizzaPx.y)).transform;
                sDoughAnchor = GO("DoughSourceAnchor", kitchen, S(DoughSlotPx.x, DoughSlotPx.y)).transform;
                sToppingsStation = toppings;

                // Drop area for dragged toppings = the dough base itself (never reaches the tray above it).
                GameObject dropArea = GO("PizzaBoardDropArea", kitchen, S(PizzaPx.x, PizzaPx.y));
                dropArea.AddComponent<BoxCollider2D>().size = Px(72f, 71f);

                // pizza layer stacks: raw on the prep board, baked on the landing mat below the oven (scaled to fit inside it)
                PizzaLayerView boardView = BuildPizzaView(kitchen, "BoardPizza", S(PizzaPx.x, PizzaPx.y), 1f, data);
                PizzaLayerView ovenView = BuildPizzaView(kitchen, "OvenPizza", S(OvenMatPx.x, OvenMatPx.y), OvenPizzaScale, data);
                sOvenPizza = ovenView;
                Set(toppings, "boardPizza", boardView);
                Set(toppings, "boardDropArea", dropArea.GetComponent<Collider2D>());
                Set(toppings, "boardCenter", sHolderAnchor);
                SetVec2(toppings, "boardWorldSize", Px(72f, 71f));

                // Index 0 Olive, 1 Shrimp, 2 Leaf, 3 Cheese. Matching is by unordered topping set.
                SetArray(toppings, "pizzaRecipes", data.recipes[2], data.recipes[1], data.recipes[0], data.recipes[5]);
                SetArray(toppings, "previewSlots", slotsSr[0], slotsSr[1], slotsSr[2]);
            }

            // Oven
            {
                Vector2 ovenPx = new Vector2(563f, 126f);                    // K(565, 408)
                GameObject r = GO("Oven", kitchen, K(565f, 408f));
                // Drop target = oven dome/opening only (above the control knobs, away from the landing mat).
                BoxCollider2D ovenTarget = r.AddComponent<BoxCollider2D>();
                ovenTarget.offset = Off(556f - ovenPx.x, 48f - ovenPx.y);
                ovenTarget.size = Px(100f, 80f);
                // Landing holder: centred in the green mat below the oven; its collider is the "pick up" tap target.
                SpriteRenderer dish = Block(r.transform, "Dish", null, Color.white,
                    Off(OvenMatPx.x - ovenPx.x, OvenMatPx.y - ovenPx.y), Vector2.one, 12);
                dish.gameObject.AddComponent<BoxCollider2D>().size = Px(MatInnerPx.x, MatInnerPx.y);
                // Finished pizza art sits ON the mat: child of the landing holder, drawn above the mat (strip 5),
                // the peel (7) and the layered pizza (8-17).
                SpriteRenderer bakedPizza = Block(dish.transform, "BakedPizza", null, Color.white, Vector2.zero, Vector2.one, 18);
                bakedPizza.transform.localScale = new Vector3(OvenPizzaScale, OvenPizzaScale, 1f);
                bakedPizza.enabled = false;
                Transform fill;
                TextMeshPro timer = MakeTimer(r.transform, K(569f, 330.5f) - K(565f, 408f), "굽는 중", out fill);
                CookingStation st = r.AddComponent<CookingStation>();
                sOvenStation = st;
                Set(st, "toppingsSource", toppings);
                Set(toppings, "ovenDropArea", ovenTarget);
                Set(st, "outputHolder", dish.transform);
                Set(st, "dishRenderer", dish);                              // burnt pizza / fallback icon on the mat
                Set(st, "donePizzaView", sOvenPizza);                       // baked pizza layers on the landing mat
                Set(st, "bakedPizzaRenderer", bakedPizza);                  // finished pizza PNG (RecipeData.bakedSprite)
                Set(st, "progressTrack", timer.transform.Find("BarTrack").gameObject);
                Set(st, "burntSprite", sPizzaBurnt);
                Set(st, "timerLabel", timer);
                SetString(st, "timerPrefix", "굽는 중");
                Set(st, "progressBar", fill);
                SetFloat(st, "progressBarFullWidth", BarFullWidth);
            }

            // Serve tray: dishes on the plates; drag them onto a customer
            {
                Vector2 origin = K(714f, 423f);
                GameObject r = GO("ServeTray", kitchen, origin);
                r.AddComponent<BoxCollider2D>().size = Px(148f, 102f);
                ServeTray tray = r.AddComponent<ServeTray>();            // before DraggablePlate (it requires it)
                DraggablePlate drag = r.AddComponent<DraggablePlate>();

                GameObject dv = GO("DragVisual", r.transform, Vector3.zero);
                SpriteRenderer plateSprite = Block(dv.transform, "ServingPlate", sPlate, Color.white,
                    Vector2.zero, new Vector2(1.4f, 1.4f), 12);        // fills the serving mat like your drawing
                plateSprite.enabled = false;
                SpriteRenderer[] slotsSr = new SpriteRenderer[3];
                // Item1 sits centred on the white oval plate (the plate holds ONE dish).
                Vector2[] sp = { origin + new Vector2(0f, 0.06f), K(713f, 402f), K(766f, 430f) };
                float[] scale = { 1f, 1f, .85f };
                for (int i = 0; i < 3; i++)
                    slotsSr[i] = Block(dv.transform, "Item" + (i + 1), null, Color.white, sp[i] - origin, new Vector2(scale[i], scale[i]), 14);

                SetInt(tray, "capacity", 1);
                SetArray(tray, "itemSlots", slotsSr[0], slotsSr[1], slotsSr[2]);
                Set(tray, "plateRenderer", plateSprite);
                Set(drag, "dragVisual", dv.transform);

                GameObject plateStackGO = GO("PlateStack", kitchen, K(700f, 327f));
                plateStackGO.AddComponent<BoxCollider2D>().size = Px(120f, 78f);
                PlateStack plateStack = plateStackGO.AddComponent<PlateStack>();
                Set(plateStack, "servingArea", tray);
            }

            // Trash bin (cut out of your art so it can shake)
            {
                GameObject r = GO("TrashBin", kitchen, K(843f, 427.5f));
                r.AddComponent<BoxCollider2D>().size = Px(50f, 83f);
                GameObject v = GO("Visual", r.transform, K(843f, 469f) - K(843f, 427.5f));   // pivot = bottom centre
                SpriteRenderer sr = v.AddComponent<SpriteRenderer>();
                sr.sprite = sBin;
                sr.sortingOrder = 6;
                TrashBin bin = r.AddComponent<TrashBin>();
                Set(bin, "visual", v.transform);
            }

            // Spatula (the fly swatter) resting next to the bin
            {
                GameObject r = GO("Spatula", kitchen, K(845.5f, 337f));
                r.AddComponent<BoxCollider2D>().size = Px(92f, 46f);
                GameObject v = GO("Visual", r.transform, Vector3.zero);
                SpriteRenderer sr = v.AddComponent<SpriteRenderer>();
                sr.sprite = sSpatula;
                sr.sortingOrder = 90;
                FlySwatController swat = r.AddComponent<FlySwatController>();
                Set(swat, "flyEvents", flyMgr);
                Set(swat, "spatulaVisual", v.transform);
            }

            // Held dish icon (follows the pointer)
            GameObject handGO = GO("Hand", null, Vector3.zero);
            HandSlot hand = handGO.AddComponent<HandSlot>();
            SpriteRenderer heldIcon = Block(handGO.transform, "HeldIcon", null, Color.white, Vector2.zero, Vector2.one, 100);
            Set(hand, "heldIcon", heldIcon);

            // ---------------------------------------------------------------- managers
            GameObject mgr = GO("Managers", null, Vector3.zero);
            GameManager gm = mgr.AddComponent<GameManager>();
            SetArray(gm, "levels", data.level);
            PerformanceTracker tracker = mgr.AddComponent<PerformanceTracker>();
            Set(gm, "performanceTracker", tracker);
            InputRouter input = mgr.AddComponent<InputRouter>();
            Set(input, "worldCamera", cam);
            mgr.AddComponent<OrderManager>();
            CustomerManager cm = mgr.AddComponent<CustomerManager>();
            Set(cm, "customerPrefab", customerPrefab);
            SetArray(cm, "slots", slots[0], slots[1]);
            mgr.AddComponent<TrashManager>();
            ShopManager shop = mgr.AddComponent<ShopManager>();
            SetArray(shop, "upgrades", data.trashUpgrade, data.fasterUpgrade, data.patienceUpgrade);
            SetArray(shop, "recipes", OrderedMenu(data));
            DayLightingManager lighting = mgr.AddComponent<DayLightingManager>();
            SetArray(lighting, "backgroundRenderers", kitchenBackground);

            GameObject managerCenter = GO("ManagerCenterPoint", null, new Vector3(0f, 0.2f, 0f));
            GameObject managerGO = GO("CatManager", null, new Vector3(-12f, 0.2f, 0f));
            GameObject managerVisual = GO("Visual", managerGO.transform, Vector3.zero);
            SpriteRenderer managerRenderer = managerVisual.AddComponent<SpriteRenderer>();
            managerRenderer.sprite = sManagerCat;
            // Behind the counter (KitchenStrip = 5) AND behind the customers (0) and their drop highlight (-1);
            // still in front of the wall/background (-20 and lower).
            managerRenderer.sortingOrder = -2;
            // Native size (cat_manager crop at 150 ppu = 3.1 x 4.5 units), the same scale as the customer cats.
            managerVisual.transform.localScale = Vector3.one;
            sManagerController = managerGO.AddComponent<ManagerCatController>();
            Set(sManagerController, "body", managerRenderer);
            Set(sManagerController, "walkVisual", managerVisual.transform);
            Set(sManagerController, "centerPoint", managerCenter.transform);
            SetArray(sManagerController, "hideWhileManagerOnScreen", nameText.gameObject, bioText.gameObject);
            Set(sManagerController, "reactionBubbleSprite", sRounded);   // "really?" speech bubble

            // ---------------------------------------------------------------- HUD
            BuildHud(fitter, nameText, bioText, lighting, sManagerController);

            // ---------------------------------------------------------------- save
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }

        // Text inside one of your HUD panels, positioned from pixel measurements of the original art.
        private static TextMeshProUGUI PanelText(RectTransform panel, string name, string text, float font,
            float leftPx, float centerYPx, float boxWPx, float boxHPx, float panelWPx, float panelHPx, float s)
        {
            Vector2 pos = new Vector2((leftPx + boxWPx / 2f - panelWPx / 2f) * s, -(centerYPx - panelHPx / 2f) * s);
            return UIText(panel, name, text, font, Ink, pos, new Vector2(boxWPx * s, boxHPx * s), TextAlignmentOptions.Left, true);
        }

        private static void BuildHud(ScreenFitter fitter, TextMeshPro nameText, TextMeshPro bioText,
            DayLightingManager lighting, ManagerCatController manager)
        {
            // Event system (needed for button clicks)
            GameObject es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif

            GameObject canvasGO = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            Set(fitter, "hudScaler", scaler);

            UIManager ui = canvasGO.AddComponent<UIManager>();

            RectTransform night = Stretch(canvasGO.transform, "NightOverlay", 0f);
            UIImage(night, null, new Color(0.04f, 0.05f, 0.12f, 1f), false).raycastTarget = false;   // plain full-screen fill
            CanvasGroup nightGroup = night.gameObject.AddComponent<CanvasGroup>();
            Set(lighting, "nightOverlay", nightGroup);
            night.SetAsFirstSibling();

            // EventSystem drag controls sit over the artwork but do not alter the kitchen.
            RectTransform interactionLayer = Stretch(canvasGO.transform, "KitchenInteractionLayer", 0f);
            Image layerImage = UIImage(interactionLayer, sSquare, new Color(1f, 1f, 1f, 0f), false);
            layerImage.raycastTarget = false;
            RectTransform doughRect = UIC(interactionLayer, "DoughItem", Vector2.zero, new Vector2(110f, 110f));
            Image doughImage = UIImage(doughRect, sDoughBall, Color.white, false);   // the small raw dough ball from the tray
            doughImage.preserveAspect = true;
            doughImage.raycastTarget = true;
            DoughItemUI doughDrag = doughRect.gameObject.AddComponent<DoughItemUI>();
            RectTransform holderRect = UIC(interactionLayer, "PizzaPlateDropTarget", Vector2.zero, new Vector2(196f, 154f));
            Image holderHit = UIImage(holderRect, sSquare, new Color(1f, 1f, 1f, 0f), false);
            holderHit.raycastTarget = false;
            PizzaPlateUI plateDrop = holderRect.gameObject.AddComponent<PizzaPlateUI>();
            TutorialManager tutorialManager = canvasGO.AddComponent<TutorialManager>();
            tutorialManager.Configure(canvas, Camera.main, sDoughAnchor, sHolderAnchor, sToppingsStation,
                doughRect, doughDrag, holderRect, plateDrop, sUncookedDough);
            SetVec2(tutorialManager, "holderWorldSize", new Vector2(1.85f, 1.6f));
            SetFloat(tutorialManager, "doughGrabPaddingWorld", 0.12f);
            Set(manager, "tutorialManager", tutorialManager);

            // Manager dialogue card. The manager walks into the kitchen before this appears.
            RectTransform managerDialogue = Stretch(canvasGO.transform, "ManagerDialogue", 0f);
            UIImage(managerDialogue, sSquare, new Color(0f, 0f, 0f, 0f), false).raycastTarget = false;
            // bottom-right corner so the kitchen stays visible (TutorialManager re-applies this layout at runtime)
            RectTransform managerCard = Panel(managerDialogue, "DialogueCard", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(480f, 216f), C("#FFF6E3"));
            managerCard.anchorMin = new Vector2(0.70f, 0.15f);
            managerCard.anchorMax = new Vector2(0.95f, 0.35f);
            managerCard.offsetMin = Vector2.zero;
            managerCard.offsetMax = Vector2.zero;
            Image managerCardImage = managerCard.GetComponent<Image>();
            if (managerCardImage != null) managerCardImage.raycastTarget = false;
            TextMeshProUGUI managerText = UIText(managerCard, "DialogueText", "어서 와요!", 34f, Ink,
                new Vector2(0f, 35f), new Vector2(900f, 105f), TextAlignmentOptions.Center, true);
            managerText.raycastTarget = false;
            Button managerContinue = MakeButton(managerCard, "ContinueButton", "계속", new Vector2(0f, -64f),
                new Vector2(310f, 70f), C("#D5E6D0"), 32f, new UnityAction(manager.OnContinueButtonClicked));
            tutorialManager.ConfigureDialogue(managerCard, managerDialogue.GetComponent<Image>(), night.GetComponentInChildren<Image>());
            Set(manager, "dialogueRoot", managerDialogue.gameObject);
            Set(manager, "dialogueText", managerText);
            Set(manager, "continueButton", managerContinue);
            managerDialogue.gameObject.SetActive(false);

            const float s = 1920f / 914f;      // your tracker-bar art is 914 px wide -> canvas pixels
            Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f);

            // the beige bar across the top (stretches to any screen width)
            RectTransform hudRoot = UIObj(canvas.transform, "HUD", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            RectTransform bar = UIObj(hudRoot, "HudBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(.5f, 1f), Vector2.zero, new Vector2(0f, 63f * s));
            UIImage(bar, sHudBar, Color.white, false);

            RectTransform safe = UIObj(hudRoot, "SafeArea", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Set(fitter, "safeAreaRoot", safe);

            // ---- day + clock (top-left)
            RectTransform day = UIObj(safe, "DayPanel", TL, TL, TL, new Vector2(19f * s, -12f * s), new Vector2(166f * s, 40f * s));
            UIImage(day, sHudDay, Color.white, false);
            TextMeshProUGUI dayLabel = PanelText(day, "DayLabel", "1일차", 21f, 50f, 10f, 100f, 14f, 166f, 40f, s);
            TextMeshProUGUI clockLabel = PanelText(day, "ClockLabel", "오전 9:00", 32f, 50f, 26.5f, 112f, 20f, 166f, 40f, s);

            // ---- satisfaction, money, pause (top-right)
            RectTransform sat = UIObj(safe, "SatisfactionPanel", TR, TR, TR, new Vector2(-(914f - 692f) * s, -12f * s), new Vector2(139f * s, 40f * s));
            UIImage(sat, sHudSat, Color.white, false);
            TextMeshProUGUI satLabel = PanelText(sat, "SatisfactionLabel", "100%", 36f, 44f, 19f, 90f, 24f, 139f, 40f, s);

            RectTransform money = UIObj(safe, "MoneyPanel", TR, TR, TR, new Vector2(-(914f - 858f) * s, -12f * s), new Vector2(145f * s, 40f * s));
            UIImage(money, sHudMoney, Color.white, false);
            TextMeshProUGUI coinsLabel = PanelText(money, "CoinsLabel", "0원", 36f, 51f, 19f, 92f, 24f, 145f, 40f, s);

            RectTransform pause = UIObj(safe, "PauseButton", TR, TR, TR, new Vector2(-(914f - 900f) * s, -15f * s), new Vector2(30f * s, 34f * s));
            Image pauseImg = UIImage(pause, sHudPause, Color.white, false);
            pauseImg.raycastTarget = true;
            Button pauseBtn = pause.gameObject.AddComponent<Button>();
            pauseBtn.targetGraphic = pauseImg;
            UnityEventTools.AddVoidPersistentListener(pauseBtn.onClick, new UnityAction(ui.OnPausePressed));

            // ---- Title panel
            RectTransform titlePanel = Stretch(canvas.transform, "TitlePanel", 0f);
            UIImage(titlePanel, sSquare, C("#F8EEDA", .97f), false).raycastTarget = true;
            UIText(titlePanel, "Title", "Meow & Dough", 140f, Ink, new Vector2(0f, 150f), new Vector2(1500f, 220f), TextAlignmentOptions.Center, true);
            UIText(titlePanel, "Subtitle", "아늑한 작은 주방", 48f, Ink, new Vector2(0f, 20f), new Vector2(1000f, 70f), TextAlignmentOptions.Center);
            // CONTINUE and QUIT (title) and SAVE PROGRESS and QUIT (pause) are added by UIManager at runtime.
            MakeButton(titlePanel, "StartButton", "시작하기", new Vector2(0f, -150f), new Vector2(480f, 130f), C("#D5E6D0"), 64f, new UnityAction(ui.OnStartPressed));

            // ---- Pause panel
            RectTransform pausePanelRoot = Stretch(canvas.transform, "PausePanel", 0f);
            UIImage(pausePanelRoot, sSquare, new Color(0f, 0f, 0f, .45f), false).raycastTarget = true;
            RectTransform pauseCard = Panel(pausePanelRoot, "Card", new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(720f, 440f), C("#FFF6E3"));
            UIText(pauseCard, "Title", "일시정지", 92f, Ink, new Vector2(0f, 90f), new Vector2(660f, 130f), TextAlignmentOptions.Center, true);
            MakeButton(pauseCard, "ResumeButton", "재개", new Vector2(0f, -100f), new Vector2(420f, 110f), C("#D5E6D0"), 52f, new UnityAction(ui.OnPausePressed));
            pausePanelRoot.gameObject.SetActive(false);

            // ---- Results panel (with the shop row)
            RectTransform resultsRoot = Stretch(canvas.transform, "ResultsPanel", 0f);
            UIImage(resultsRoot, sSquare, new Color(0f, 0f, 0f, .45f), false).raycastTarget = true;
            RectTransform resultsCard = Panel(resultsRoot, "Card", new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(920f, 800f), C("#FFF6E3"));
            TextMeshProUGUI resultsText = UIText(resultsCard, "ResultsText", "하루 종료!", 50f, Ink, new Vector2(0f, 215f), new Vector2(820f, 300f), TextAlignmentOptions.Center, true);
            resultsText.enableAutoSizing = true;
            resultsText.fontSizeMin = 22f;
            resultsText.fontSizeMax = 50f;

            // First shop row; ShopManager stacks a copy of it (98 units lower each) for every other upgrade.
            RectTransform shopRow = UIC(resultsCard, "ShopRow_TrashBin", new Vector2(0f, 5f), new Vector2(780f, 88f));
            Image shopOutline = UIImage(shopRow, sRounded, Ink);
            shopOutline.raycastTarget = true;
            UIImage(Stretch(shopRow, "Fill", 5f), sRounded, C("#D5E6D0"));
            Button shopBtn = shopRow.gameObject.AddComponent<Button>();
            shopBtn.targetGraphic = shopOutline;
            TextMeshProUGUI shopName = UIText(shopRow, "Name", "쓰레기통 확장", 40f, Ink, new Vector2(-150f, 20f), new Vector2(430f, 50f), TextAlignmentOptions.Left, true);
            TextMeshProUGUI shopLevel = UIText(shopRow, "Level", "레벨 1", 28f, Ink, new Vector2(-150f, -26f), new Vector2(430f, 40f), TextAlignmentOptions.Left);
            TextMeshProUGUI shopPrice = UIText(shopRow, "Price", "5,000원", 46f, Ink, new Vector2(270f, 0f), new Vector2(200f, 60f), TextAlignmentOptions.Center, true);
            ShopItemButton shopItem = shopRow.gameObject.AddComponent<ShopItemButton>();
            SetString(shopItem, "upgradeId", "trash_capacity");
            Set(shopItem, "nameLabel", shopName);
            Set(shopItem, "levelLabel", shopLevel);
            Set(shopItem, "priceLabel", shopPrice);

            MakeButton(resultsCard, "NextDayButton", "[ 다음 날 ]", new Vector2(0f, -300f), new Vector2(460f, 120f), C("#D5E6D0"), 56f, new UnityAction(ui.OnNextDayPressed));
            resultsRoot.gameObject.SetActive(false);

            // Fired screen
            RectTransform firedRoot = Stretch(canvas.transform, "GameOverPanel", 0f);
            UIImage(firedRoot, sSquare, new Color(.08f, .02f, .03f, .82f), false).raycastTarget = true;
            RectTransform firedCard = Panel(firedRoot, "FiredCard", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(940f, 680f), C("#FFF0E8"));
            UIText(firedCard, "FiredTitle", "해고", 112f, C("#C82532"), new Vector2(0f, 170f),
                new Vector2(800f, 160f), TextAlignmentOptions.Center, true);
            TextMeshProUGUI firedText = UIText(firedCard, "GameOverMessage", "게임 오버", 52f, Ink,
                new Vector2(0f, 45f), new Vector2(800f, 90f), TextAlignmentOptions.Center, true);
            Button startAgain = MakeButton(firedCard, "StartAgainButton", "다시 시작", new Vector2(0f, -150f),
                new Vector2(560f, 120f), C("#E9B9A8"), 54f, null);
            GameOverUI gameOver = canvasGO.AddComponent<GameOverUI>();
            Set(gameOver, "root", firedRoot.gameObject);
            Set(gameOver, "message", firedText);
            Set(gameOver, "firedTitle", firedCard.Find("FiredTitle").GetComponent<TMP_Text>());
            Set(gameOver, "startAgainButton", startAgain);
            Set(manager, "gameOverUI", gameOver);
            firedRoot.gameObject.SetActive(false);

            RectTransform inputBlocker = Stretch(canvas.transform, "TutorialInputBlocker", 0f);
            UIImage(inputBlocker, sSquare, new Color(0f, 0f, 0f, 0f), false).raycastTarget = true;
            inputBlocker.gameObject.AddComponent<UIInputBlocker>();
            // Blocker sits directly BELOW the dialogue (and below pause/results/game-over), so CONTINUE stays clickable.
            inputBlocker.SetSiblingIndex(managerDialogue.GetSiblingIndex());
            UIManager.ApplyCanvasLayerOrder(canvas.transform);   // night overlay above HUD, dialogue above both
            Set(manager, "tutorialUiBlocker", inputBlocker.gameObject);
            inputBlocker.gameObject.SetActive(false);

            // ---- wire UIManager
            Set(ui, "hudRoot", hudRoot.gameObject);
            Set(ui, "dayLabel", dayLabel);
            Set(ui, "clockLabel", clockLabel);
            Set(ui, "satisfactionLabel", satLabel);
            Set(ui, "coinsLabel", coinsLabel);
            Set(ui, "playerNameLabel", nameText);
            Set(ui, "playerBioLabel", bioText);
            Set(ui, "titlePanel", titlePanel.gameObject);
            Set(ui, "pausePanel", pausePanelRoot.gameObject);
            Set(ui, "resultsPanel", resultsRoot.gameObject);
            Set(ui, "resultsText", resultsText);
        }
    }
}
