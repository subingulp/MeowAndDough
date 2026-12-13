using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MeowAndDough
{
    /// <summary>
    /// Puts the rounded Korean font (Jua SDF, built by the editor tool KoreanFontSetup) on every TextMeshPro text:
    /// everything in a loaded scene, plus anything spawned later via <see cref="Apply(GameObject)"/>.
    /// The font asset is dynamic, so any Hangul syllable is rendered on demand; if the asset is somehow missing
    /// the texts keep their font (LiberationSans has Jua as a fallback, so Korean still renders).
    /// </summary>
    public static class KoreanFont
    {
        public const string ResourcePath = "Fonts/Jua SDF";

        /// <summary>Characters pre-baked into the atlas when the asset is built (all fixed UI strings).</summary>
        public const string CommonCharacters =
            "0123456789.,:;!?%/+-()[]<>~'\"·…원일차레벨 " +
            "시작하기이어종료진행상황저장된게임없습니다일시정지재개완료되었수익서빙놓친손님만족도실수참잘했어요아쉽네다음날점" +
            "쓰레기통확장조리및오븐속도강화인내심증가최대굽는중완성탔음레시피아님사용진짜정말고생벌셨오늘좀많해고입하언제나와여기한국닌가" +
            "주문빨리배고파요리사환영합니다반죽토마토치즈올리브새우잎피자어니언링오렌지주스접시파리뒤집개오전오후";

        private static TMP_FontAsset font;
        private static bool loaded;

        public static TMP_FontAsset Font
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    font = Resources.Load<TMP_FontAsset>(ResourcePath);
                }
                return font;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            ApplyAll();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyAll();

        /// <summary>Every text in every loaded scene, active or not.</summary>
        public static void ApplyAll()
        {
            if (Font == null) return;
            foreach (TMP_Text t in Object.FindObjectsOfType<TMP_Text>(true)) Apply(t);
        }

        /// <summary>Every text under a spawned object (customers, runtime-built panels...).</summary>
        public static void Apply(GameObject root)
        {
            if (root == null || Font == null) return;
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true)) Apply(t);
        }

        public static void Apply(TMP_Text text)
        {
            if (text == null || Font == null || text.font == Font) return;
            text.font = Font;
            text.fontSharedMaterial = Font.material;
        }
    }
}
