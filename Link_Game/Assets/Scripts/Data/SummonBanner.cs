using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Famille d'invocation (affichage et règles par défaut).</summary>
    public enum SummonKind { Classic, Event, Element }

    /// <summary>
    /// Une invocation (bannière) : contenu, taux, prix, garantie et durée.
    ///  - Classique : tous les héros, payée en tickets d'invocation (en priorité) puis en gemmes.
    ///  - Évènement : limitée dans le temps, taux augmentés pour certains héros (aucun héros exclusif :
    ///    tous restent obtenables partout), payée en gemmes ou en jetons d'évènement.
    ///  - Élément : uniquement les héros d'un élément (Lumière et Ombre, plus rares, partagent une bannière plus chère).
    /// Créer : clic droit > Create > Link Game > Invocation, puis l'ajouter à la liste « banners » de la GameDatabase.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Invocation", fileName = "Banner_New")]
    public class SummonBanner : ScriptableObject
    {
        public string id;
        public string displayName = "Invocation";
        [TextArea(2, 4)] public string description;
        public SummonKind kind = SummonKind.Classic;
        [Tooltip("Couleur d'ambiance (onglet, rayon d'invocation).")]
        public LinkColor theme = LinkColor.Blue;

        [Header("Contenu")]
        [Tooltip("Ne contient que les héros des éléments ci-dessous (ex. Lumière + Ombre ensemble).")]
        public bool elementOnly;
        public List<LinkColor> elements = new List<LinkColor>();
        [Tooltip("Héros mis en avant (taux augmentés). Les autres restent obtenables.")]
        public List<HeroData> rateUp = new List<HeroData>();
        [Tooltip("Quand la rareté tirée est celle d'un héros mis en avant : chance qu'il sorte (sinon tirage normal, lui compris).")]
        [Range(0f, 1f)] public float rateUpShare = 0.5f;

        [Header("Taux (sinon ceux de la GameDatabase)")]
        public bool customRates;
        public float commonRate = 60f, rareRate = 28f, epicRate = 10f, legendaryRate = 2f;

        [Header("Prix")]
        [Tooltip("Gemmes pour x1 (0 = pas payable en gemmes).")]
        [Min(0)] public int gemSingle = 100;
        [Tooltip("Gemmes pour la multi (x10 + bonus).")]
        [Min(0)] public int gemMulti = 1000;
        [Tooltip("Les tickets d'invocation sont utilisés en priorité, les gemmes complètent.")]
        public bool acceptsTickets;
        [Tooltip("Payable aussi avec un matériau (ex. jetons d'évènement).")]
        public bool acceptsMaterial;
        public MaterialType material = MaterialType.EventToken;
        [Min(1)] public int materialSingle = 1;
        [Min(1)] public int materialMulti = 10;
        [Min(2)] public int multiCount = 10;
        [Tooltip("Héros offerts en plus avec la multi (10 + 1).")]
        [Min(0)] public int multiBonus = 1;

        [Header("Garantie")]
        [Tooltip("Un Légendaire tous les N tirages (le compteur repart à 0 à chaque fois, même si un Légendaire est sorti avant). 0 = aucune.")]
        [Min(0)] public int pity = 60;
        public bool multiGuaranteesRare = true;

        [Header("Durée (vide = permanente) — format AAAA-MM-JJ")]
        public string startDate;
        public string endDate;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public int MultiTotal => multiCount + multiBonus;
        public bool Limited => !string.IsNullOrEmpty(endDate);

        public float Rate(Rarity r, GachaConfig fallback)
        {
            if (!customRates) return fallback.Rate(r);
            switch (r)
            {
                case Rarity.Common: return commonRate;
                case Rarity.Rare: return rareRate;
                case Rarity.Epic: return epicRate;
                default: return legendaryRate;
            }
        }

        public float TotalRate(GachaConfig fallback) =>
            Rate(Rarity.Common, fallback) + Rate(Rarity.Rare, fallback) + Rate(Rarity.Epic, fallback) + Rate(Rarity.Legendary, fallback);

        /// <summary>Le héros fait-il partie de cette invocation ?</summary>
        public bool Contains(HeroData h) => h != null && h.summonable && (!elementOnly || elements.Contains(h.element));

        /// <summary>« Feu », « Lumière / Ombre »…</summary>
        public string ElementsLabel()
        {
            var names = new List<string>();
            foreach (var e in elements) names.Add(GameText.ColorName(e));
            return string.Join(" / ", names);
        }

        public bool IsActive(DateTime now)
        {
            if (TryParse(startDate, out var start) && now < start) return false;
            if (TryParse(endDate, out var end) && now >= end.AddDays(1)) return false; // jour de fin inclus
            return true;
        }

        /// <summary>Temps restant avant la fin (null = permanente).</summary>
        public TimeSpan? Remaining(DateTime now)
        {
            if (!TryParse(endDate, out var end)) return null;
            var left = end.AddDays(1) - now;
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }

        static bool TryParse(string s, out DateTime date) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
