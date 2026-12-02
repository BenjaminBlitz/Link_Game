using UnityEngine;

namespace LinkGame
{
    /// <summary>Couleur / élément. Chaque héros a une couleur : ses cases de départ et d'arrivée portent cette couleur.</summary>
    public enum LinkColor { Red, Blue, Green, Yellow, Purple }

    /// <summary>
    /// Classe d'un héros. Sert à l'affichage et au tri : le comportement réel en combat
    /// vient des <see cref="AttackPattern"/> attachés au <see cref="HeroData"/>.
    /// Pour ajouter une classe : ajoute une valeur ici + son nom dans <see cref="GameText.ClassName"/>.
    /// </summary>
    public enum HeroClass { Warrior, Mage, Archer, Healer }

    public enum Rarity { Common, Rare, Epic, Legendary }

    /// <summary>Genre du personnage : sert à choisir son sprite (voir <see cref="SpriteLibrary"/>).</summary>
    public enum Gender { Male, Female }

    /// <summary>
    /// Matériaux d'amélioration obtenus surtout dans les donjons.
    /// Toujours ajouter les nouvelles valeurs À LA FIN : la sauvegarde stocke leur numéro.
    /// </summary>
    public enum MaterialType { XpPotion, FireCrystal, WaterCrystal, WindCrystal, LightCrystal, ShadowCrystal, AwakeningStone, TranscendEssence, SummonTicket, EventToken }

    /// <summary>Textes et couleurs d'affichage des énumérations (un seul endroit à modifier / traduire).</summary>
    public static class GameText
    {
        /// <summary>12 345 : séparateur d'espace simple (l'espace insécable fin du français n'existe pas dans la police intégrée).</summary>
        public static string Number(int value) =>
            value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

        public static string ColorName(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return "Feu";
                case LinkColor.Blue: return "Eau";
                case LinkColor.Green: return "Vent";
                case LinkColor.Yellow: return "Lumière";
                default: return "Ombre";
            }
        }

        public static string ClassName(HeroClass c)
        {
            switch (c)
            {
                case HeroClass.Warrior: return "Guerrier";
                case HeroClass.Mage: return "Mage";
                case HeroClass.Archer: return "Archer";
                case HeroClass.Healer: return "Soigneur";
                default: return c.ToString();
            }
        }

        public static string RarityName(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return "Commun";
                case Rarity.Rare: return "Rare";
                case Rarity.Epic: return "Épique";
                default: return "Légendaire";
            }
        }

        public static string MaterialName(MaterialType m)
        {
            switch (m)
            {
                case MaterialType.XpPotion: return "Potion d'XP";
                case MaterialType.FireCrystal: return "Cristal de feu";
                case MaterialType.WaterCrystal: return "Cristal d'eau";
                case MaterialType.WindCrystal: return "Cristal de vent";
                case MaterialType.LightCrystal: return "Cristal de lumière";
                case MaterialType.ShadowCrystal: return "Cristal d'ombre";
                case MaterialType.AwakeningStone: return "Pierre d'éveil";
                case MaterialType.TranscendEssence: return "Essence astrale";
                case MaterialType.SummonTicket: return "Ticket d'invocation";
                case MaterialType.EventToken: return "Jeton d'évènement";
                default: return m.ToString();
            }
        }
    }

    /// <summary>Palette de couleurs du jeu.</summary>
    public static class Palette
    {
        public static readonly Color Background = new Color32(21, 18, 28, 255);
        public static readonly Color Panel = new Color32(35, 29, 43, 255);
        public static readonly Color PanelLight = new Color32(52, 44, 63, 255);
        public static readonly Color FloorA = new Color32(74, 64, 80, 255);
        public static readonly Color FloorB = new Color32(62, 53, 68, 255);
        public static readonly Color Hole = new Color32(8, 6, 10, 255);
        public static readonly Color Text = new Color32(240, 234, 246, 255);
        public static readonly Color MutedText = new Color32(170, 160, 185, 255);
        public static readonly Color Gold = new Color32(255, 214, 90, 255);
        public static readonly Color Gem = new Color32(120, 200, 255, 255);
        public static readonly Color Heal = new Color32(120, 240, 140, 255);
        public static readonly Color Hurt = new Color32(255, 90, 80, 255);
        public static readonly Color Accent = new Color32(72, 92, 200, 255);
        public static readonly Color EnemyBody = new Color32(50, 30, 45, 255);
        /// <summary>Étoiles de transcendance (violettes).</summary>
        public static readonly Color Transcend = new Color32(190, 110, 255, 255);

        public static Color Element(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return new Color32(214, 86, 80, 255);
                case LinkColor.Blue: return new Color32(72, 92, 200, 255);
                case LinkColor.Green: return new Color32(70, 176, 72, 255);
                case LinkColor.Yellow: return new Color32(196, 196, 70, 255);
                default: return new Color32(120, 40, 140, 255);
            }
        }

        public static Color RarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return new Color32(150, 150, 160, 255);
                case Rarity.Rare: return new Color32(70, 140, 230, 255);
                case Rarity.Epic: return new Color32(170, 80, 220, 255);
                default: return new Color32(255, 180, 40, 255);
            }
        }

        public static Color Material(MaterialType m)
        {
            switch (m)
            {
                case MaterialType.XpPotion: return new Color32(120, 220, 160, 255);
                case MaterialType.FireCrystal: return Element(LinkColor.Red);
                case MaterialType.WaterCrystal: return Element(LinkColor.Blue);
                case MaterialType.WindCrystal: return Element(LinkColor.Green);
                case MaterialType.LightCrystal: return Element(LinkColor.Yellow);
                case MaterialType.ShadowCrystal: return Element(LinkColor.Purple);
                case MaterialType.AwakeningStone: return new Color32(255, 150, 230, 255);
                case MaterialType.TranscendEssence: return Transcend;
                case MaterialType.SummonTicket: return new Color32(255, 196, 120, 255);
                case MaterialType.EventToken: return new Color32(255, 120, 170, 255);
                default: return Color.white;
            }
        }

        public static Color Lighten(Color c, float amount = 0.45f) => Color.Lerp(c, Color.white, amount);
        public static Color Darken(Color c, float amount = 0.5f) => Color.Lerp(c, Color.black, amount);
        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
