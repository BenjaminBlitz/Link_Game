using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    public enum DialogueSide { Left, Right }

    /// <summary>
    /// Une réplique. Le personnage qui parle peut être :
    ///  - un héros (<see cref="hero"/>) ou un monstre (<see cref="enemy"/>) : nom et sprite repris automatiquement ;
    ///  - n'importe qui d'autre : renseigne <see cref="speakerName"/> et <see cref="portrait"/>.
    /// Nom / portrait renseignés à la main restent prioritaires (ex. « ??? » pour un héros encore inconnu).
    /// </summary>
    [Serializable]
    public class DialogueLine
    {
        [Tooltip("Place du personnage à l'écran.")]
        public DialogueSide side = DialogueSide.Left;
        public HeroData hero;
        public EnemyData enemy;
        [Tooltip("Optionnel : remplace le nom du héros / monstre.")]
        public string speakerName;
        [Tooltip("Optionnel : remplace le sprite du héros / monstre.")]
        public Sprite portrait;
        [TextArea(2, 5)] public string text;

        public string Name =>
            !string.IsNullOrEmpty(speakerName) ? speakerName :
            hero != null ? hero.displayName :
            enemy != null ? enemy.displayName : "";

        public Sprite Portrait =>
            portrait != null ? portrait :
            hero != null ? hero.Portrait :
            enemy != null ? enemy.sprite : null;
    }

    /// <summary>
    /// Dialogue (asset) : une suite de répliques jouées en bas de l'écran, avec un personnage à gauche et un à droite.
    /// Créer : clic droit > Create > Link Game > Dialogue. Brancher : champs « Dialogue avant / après » d'un niveau.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Dialogue", fileName = "Dialogue_New")]
    public class DialogueData : ScriptableObject
    {
        public List<DialogueLine> lines = new List<DialogueLine>();

        /// <summary>Raccourci pour écrire des dialogues par code.</summary>
        public DialogueData Say(DialogueSide side, HeroData hero, string text)
        {
            lines.Add(new DialogueLine { side = side, hero = hero, text = text });
            return this;
        }

        public DialogueData Say(DialogueSide side, EnemyData enemy, string text)
        {
            lines.Add(new DialogueLine { side = side, enemy = enemy, text = text });
            return this;
        }
    }
}
