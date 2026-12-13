using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MeowAndDough.EditorTools
{
    /// <summary>
    /// Builds the cute rounded Korean font (Jua, OFL) as a dynamic TextMeshPro font asset and makes it the
    /// project-wide default, with no Inspector work:
    ///   - Assets/Resources/Fonts/Jua SDF.asset (dynamic, multi-atlas: every Hangul syllable is added on demand)
    ///   - TMP Settings: default font = Jua, and Jua is a global fallback
    ///   - LiberationSans SDF: Jua added as a fallback, so even old text never shows a box for Korean
    /// At runtime <see cref="KoreanFont"/> also puts Jua on every text object (scene, prefabs, runtime clones).
    /// Runs once automatically when the Editor loads; re-run with  Meow &amp; Dough > Setup Korean Font.
    /// </summary>
    [InitializeOnLoad]
    public static class KoreanFontSetup
    {
        public const string SourceFontPath = "Assets/Fonts/Jua-Regular.ttf";
        public const string FontAssetPath = "Assets/Resources/" + KoreanFont.ResourcePath + ".asset";

        static KoreanFontSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Ensure();
            };
        }

        [MenuItem("Meow & Dough/Setup Korean Font")]
        public static void EnsureFromMenu() => Ensure();

        public static TMP_FontAsset Ensure()
        {
            TMP_FontAsset jua = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (jua == null) jua = Create();
            if (jua == null) return null;
            WireSettings(jua);
            return jua;
        }

        private static TMP_FontAsset Create()
        {
            Font source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogWarning("[Meow & Dough] Korean font missing: " + SourceFontPath);
                return null;
            }

            string dir = System.IO.Path.GetDirectoryName(FontAssetPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Resources", "Fonts");

            TMP_FontAsset jua = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                                                              AtlasPopulationMode.Dynamic, true);
            jua.name = "Jua SDF";
            AssetDatabase.CreateAsset(jua, FontAssetPath);

            jua.atlasTextures[0].name = "Jua SDF Atlas";
            AssetDatabase.AddObjectToAsset(jua.atlasTextures[0], jua);
            jua.material.name = "Jua SDF Material";
            AssetDatabase.AddObjectToAsset(jua.material, jua);

            // Pre-bake the characters every screen uses so the first frame never waits for glyphs.
            jua.TryAddCharacters(KoreanFont.CommonCharacters, out _);

            SerializedObject so = new SerializedObject(jua);
            SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clear != null) { clear.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }

            EditorUtility.SetDirty(jua);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);
            Debug.Log("[Meow & Dough] Created Korean TMP font asset " + FontAssetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        private static void WireSettings(TMP_FontAsset jua)
        {
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings != null)
            {
                SerializedObject so = new SerializedObject(settings);
                bool changed = false;
                SerializedProperty def = so.FindProperty("m_defaultFontAsset");
                if (def != null && def.objectReferenceValue != jua) { def.objectReferenceValue = jua; changed = true; }
                changed |= AddToList(so.FindProperty("m_fallbackFontAssets"), jua);
                if (changed) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(settings); }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (f == null || f == jua) continue;
                if (f.fallbackFontAssetTable == null) f.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (f.fallbackFontAssetTable.Contains(jua)) continue;
                f.fallbackFontAssetTable.Add(jua);
                EditorUtility.SetDirty(f);
            }
            AssetDatabase.SaveAssets();
        }

        private static bool AddToList(SerializedProperty list, Object item)
        {
            if (list == null || !list.isArray) return false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return false;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
            return true;
        }
    }
}
