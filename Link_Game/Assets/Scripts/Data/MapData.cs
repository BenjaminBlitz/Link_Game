using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Carte de combat dessinée à la main. Une ligne par rangée (de haut en bas) :
    /// '#' = case de sol, '.' = zone noire (trou). Les formes non rectangulaires sont permises (Pi, U, H…).
    /// Astuce : utilise la fenêtre « Link Game > Éditeur de cartes » pour la dessiner et la valider.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Carte", fileName = "Map_New")]
    public class MapData : ScriptableObject
    {
        public string displayName = "Carte";
        [TextArea(4, 12)] public string layout = "#####\n#####\n#####\n#####\n#####\n#####";
    }
}
