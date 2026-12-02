using UnityEngine;

namespace LinkGame
{
    /// <summary>Adapte un RectTransform à la zone sûre de l'écran (encoches, barre de gestes des téléphones).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        Rect applied;
        Vector2Int screenSize;

        void Update()
        {
            // Vérification très légère : on ne recalcule que si l'écran ou la zone sûre change (rotation, etc.).
            if (applied != Screen.safeArea || screenSize.x != Screen.width || screenSize.y != Screen.height) Apply();
        }

        void Apply()
        {
            applied = Screen.safeArea;
            screenSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(applied.xMin / Screen.width, applied.yMin / Screen.height);
            rt.anchorMax = new Vector2(applied.xMax / Screen.width, applied.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
