using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Stats d'un héros pour UN combat (calculées depuis HeroData + niveau + étoiles).</summary>
    public class BattleHeroSpec
    {
        public string Id;
        public string Name;
        public LinkColor Element;
        public HeroClass Class;
        public int Attack;
        public int MaxHp;
        /// <summary>Dégâts élémentaires ajoutés à chaque coup (seule partie modifiée par l'avantage d'élément).</summary>
        public int ElementDamage;
        /// <summary>Chance de critique (0-100).</summary>
        public int Crit;
        /// <summary>Chance d'appliquer l'effet de l'élément (0-100).</summary>
        public int EffectChance;
        public IReadOnlyList<AttackPattern> Attacks;
        public UltimateData Ultimate;
        public Sprite Sprite;

        public static BattleHeroSpec From(HeroData data, int level, int stars, int transcend = 0) => new BattleHeroSpec
        {
            Ultimate = data.ultimate,
            Id = data.Id,
            Name = data.displayName,
            Element = data.element,
            Class = data.heroClass,
            Attack = data.AttackAt(level, stars, transcend),
            MaxHp = data.HpAt(level, stars, transcend),
            ElementDamage = data.ElementAt(level, stars, transcend),
            Crit = data.critChance,
            EffectChance = data.effectChance,
            Attacks = data.attacks,
            Sprite = data.boardSprite,
        };
    }

    /// <summary>Stats d'un ennemi pour UN combat (monstre, ou héros adverse en arène).</summary>
    public class EnemySpec
    {
        public string Name;
        public int Level = 1;
        public LinkColor Element;
        public int MaxHp;
        public int Attack;
        public int AttackEvery;
        public bool IsBoss;
        public Sprite Sprite;
        /// <summary>Côté en cases : 1 = normal, 2 = boss géant qui occupe 2×2 cases.</summary>
        public int Size = 1;
        /// <summary>Frappe toute l'équipe (dégâts × <see cref="LinkRules.AoeAttackRatio"/>) au lieu d'un héros.</summary>
        public bool AttackAll;

        /// <summary>Transforme en boss géant (2×2) : beaucoup plus de PV, frappe plus fort.</summary>
        public EnemySpec MakeGiant()
        {
            Size = 2;
            IsBoss = true;
            MaxHp = Mathf.RoundToInt(MaxHp * LinkRules.GiantHpMultiplier);
            Attack = Mathf.RoundToInt(Attack * LinkRules.GiantAttackMultiplier);
            return this;
        }

        public static EnemySpec From(EnemyData data, int level)
        {
            float m = EnemyData.LevelMultiplier(level);
            return new EnemySpec
            {
                Name = data.displayName,
                Level = level,
                AttackAll = data.attackAllHeroes,
                Element = data.element,
                MaxHp = Mathf.RoundToInt(data.baseHp * m),
                Attack = Mathf.RoundToInt(data.baseAttack * m),
                AttackEvery = data.attackEvery,
                IsBoss = data.isBoss,
                Sprite = data.sprite,
            };
        }

        /// <summary>Héros adverse (arène) converti en ennemi sur le plateau.</summary>
        public static EnemySpec FromHero(HeroData data, int level, int stars) => new EnemySpec
        {
            Name = data.displayName,
            Level = level,
            Element = data.element,
            MaxHp = data.HpAt(level, stars) * 2,
            Attack = Mathf.RoundToInt(data.AttackAt(level, stars) * 1.6f),
            AttackEvery = 2,
            Sprite = data.boardSprite,
        };
    }

    /// <summary>Héros sur le plateau : il se tient sur sa case de départ et doit rejoindre son cercle (Goal).</summary>
    public class HeroUnit
    {
        public readonly BattleHeroSpec Spec;
        public readonly int Index;
        public Vector2Int Start;
        public Vector2Int Goal;
        public bool Done;

        /// <summary>
        /// Couleur de LIEN sur le plateau (départ, cercle, trait). Unique dans l'équipe pour éviter toute confusion :
        /// si deux héros ont le même élément, l'un reçoit une autre couleur libre. Voir <see cref="AssignColors"/>.
        /// </summary>
        public LinkColor Color;
        /// <summary>Élément réel du héros : sert aux avantages élémentaires, jamais modifié.</summary>
        public LinkColor Element => Spec.Element;

        /// <summary>Points de vie propres au héros. À 0 il est K.O. : il ne joue plus du combat.</summary>
        public int Hp;
        public int MaxHp => Spec.MaxHp;
        public bool IsDead;

        /// <summary>Jauge d'ultime (0 → <see cref="LinkRules.UltimateCharge"/>), gardée entre les rounds et les vagues.</summary>
        public int Charge;
        public bool UltimateReady => !IsDead && Spec.Ultimate != null && Charge >= LinkRules.UltimateCharge;

        /// <summary>Chemin solution de ce round (dans l'ordre de la couverture, pas forcément départ → cercle). Sert au mode auto.</summary>
        public List<Vector2Int> Solution;

        public HeroUnit(BattleHeroSpec spec, int index) { Spec = spec; Index = index; Color = spec.Element; Hp = spec.MaxHp; }

        /// <summary>Donne à chaque héros une couleur différente : son élément si libre, sinon la première couleur restante.</summary>
        public static void AssignColors(IList<HeroUnit> heroes)
        {
            var used = new HashSet<LinkColor>();
            var pending = new List<HeroUnit>();
            foreach (var h in heroes)
            {
                if (used.Add(h.Spec.Element)) h.Color = h.Spec.Element;
                else pending.Add(h);
            }
            foreach (var h in pending)
            {
                foreach (LinkColor c in System.Enum.GetValues(typeof(LinkColor)))
                {
                    if (!used.Add(c)) continue;
                    h.Color = c;
                    break;
                }
            }
        }
        public bool IsEndpoint(Vector2Int p) => p == Start || p == Goal;
        public Vector2Int OtherEnd(Vector2Int p) => p == Start ? Goal : Start;
    }

    public class EnemyUnit
    {
        public readonly EnemySpec Spec;
        /// <summary>Case en bas à gauche de l'ennemi (il occupe Size × Size cases à partir d'ici).</summary>
        public Vector2Int Pos;
        public int Size = 1;
        public int Hp;
        public int Countdown;
        public bool IsDead => Hp <= 0;

        // --- Effets d'élément (voir LinkRules.EffectOf)
        /// <summary>Brûlure : tours restants et dégâts par tour.</summary>
        public int BurnTurns, BurnDamage;
        /// <summary>Étourdi (Vent) / gelé (Eau) : l'ennemi ne joue pas pendant ce nombre de tours.</summary>
        public int StunTurns, FreezeTurns;
        /// <summary>Tours pendant lesquels étourdissement / gel ne peuvent plus s'appliquer (évite de bloquer un ennemi en boucle).</summary>
        public int ControlImmunity;
        /// <summary>Marque d'Ombre : subit plus de dégâts jusqu'au prochain tour.</summary>
        public bool DarkMark;
        /// <summary>Marque de Lumière : les héros qui le frappent sont soignés jusqu'au prochain tour.</summary>
        public bool LightMark;
        public bool Controlled => StunTurns > 0 || FreezeTurns > 0;

        public EnemyUnit(EnemySpec spec)
        {
            Spec = spec;
            Size = Mathf.Max(1, spec.Size);
            Hp = spec.MaxHp;
            Countdown = spec.AttackEvery;
        }

        public bool Occupies(Vector2Int p) => p.x >= Pos.x && p.y >= Pos.y && p.x < Pos.x + Size && p.y < Pos.y + Size;
        public bool InRow(int y) => y >= Pos.y && y < Pos.y + Size;
        public bool InColumn(int x) => x >= Pos.x && x < Pos.x + Size;

        /// <summary>Toutes les cases occupées.</summary>
        public IEnumerable<Vector2Int> Cells()
        {
            for (int dx = 0; dx < Size; dx++)
                for (int dy = 0; dy < Size; dy++)
                    yield return new Vector2Int(Pos.x + dx, Pos.y + dy);
        }
    }

    public class Cell
    {
        public bool Floor;
        /// <summary>Index du héros dont le chemin occupe la case, -1 si libre.</summary>
        public int FillOwner = -1;
        public EnemyUnit Enemy;
        public bool Heart;
    }

    /// <summary>Règles chiffrées du combat (équilibrage).</summary>
    public static class LinkRules
    {
        public const float BonusPerCell = 0.10f;
        /// <summary>Multiplicateur de chaîne (héros liés en un seul trait) : index = nombre de héros.</summary>
        static readonly float[] ChainMultipliers = { 1f, 1f, 1.1f, 1.3f, 1.5f, 2f };
        /// <summary>Multiplicateurs appliqués aux DÉGÂTS ÉLÉMENTAIRES seulement (pas à la partie ATK).</summary>
        public const float AdvantageMultiplier = 1.5f;
        public const float DisadvantageMultiplier = 0.5f;

        // ------------------------------------------------------------------ critiques et effets d'élément

        public const float CritMultiplier = 1.5f;
        /// <summary>Brûlure (Feu) : dégâts par tour en fraction des PV max de la cible, pendant 2 tours.</summary>
        public const float BurnRatio = 0.05f;
        public const int BurnTurns = 2;
        /// <summary>Étourdi (Vent) / gel (Eau) : 1 tour sans jouer, puis 1 tour d'immunité.</summary>
        public const int ControlTurns = 1;
        public const int ControlImmunityTurns = 1;
        /// <summary>Marque d'Ombre : dégâts subis +25 % jusqu'au prochain tour.</summary>
        public const float DarkMarkBonus = 0.25f;
        /// <summary>Marque de Lumière : le héros qui frappe récupère 15 % des dégâts infligés.</summary>
        public const float LightMarkHeal = 0.15f;
        /// <summary>Boss : chance d'effet divisée par 2.</summary>
        public const float BossEffectResist = 0.5f;

        public enum ElementEffect { Burn, Stun, Freeze, DarkMark, LightMark }

        /// <summary>Feu : brûlure • Vent : étourdi • Eau : gel • Ombre : marque de dégâts • Lumière : marque de soin.</summary>
        public static ElementEffect EffectOf(LinkColor element)
        {
            switch (element)
            {
                case LinkColor.Red: return ElementEffect.Burn;
                case LinkColor.Green: return ElementEffect.Stun;
                case LinkColor.Blue: return ElementEffect.Freeze;
                case LinkColor.Purple: return ElementEffect.DarkMark;
                default: return ElementEffect.LightMark;
            }
        }

        public static string EffectName(ElementEffect e)
        {
            switch (e)
            {
                case ElementEffect.Burn: return "Brûlure";
                case ElementEffect.Stun: return "Étourdi";
                case ElementEffect.Freeze: return "Gelé";
                case ElementEffect.DarkMark: return "Marque d'ombre";
                default: return "Marque de lumière";
            }
        }

        public static string EffectDescription(LinkColor element)
        {
            switch (EffectOf(element))
            {
                case ElementEffect.Burn: return $"brûlure : {Mathf.RoundToInt(BurnRatio * 100)} % des PV max par tour pendant {BurnTurns} tours";
                case ElementEffect.Stun: return $"étourdi : ne joue pas pendant {ControlTurns} tour";
                case ElementEffect.Freeze: return $"gel : ne joue pas pendant {ControlTurns} tour";
                case ElementEffect.DarkMark: return $"marque d'ombre : +{Mathf.RoundToInt(DarkMarkBonus * 100)} % de dégâts subis jusqu'au prochain tour";
                default: return $"marque de lumière : les héros qui le frappent récupèrent {Mathf.RoundToInt(LightMarkHeal * 100)} % des dégâts jusqu'au prochain tour";
            }
        }
        /// <summary>Cœur ramassé : soigne chaque héros de cette fraction de SES PV max.</summary>
        public const float HeartHealRatio = 0.15f;
        /// <summary>Attaque de zone d'un ennemi : chaque héros reçoit cette fraction de l'attaque.</summary>
        public const float AoeAttackRatio = 0.5f;

        /// <summary>Boss géant (2×2) : multiplicateurs appliqués aux stats du boss normal.</summary>
        public const float GiantHpMultiplier = 3f;
        public const float GiantAttackMultiplier = 1.6f;

        /// <summary>Taille de la jauge d'ultime (identique pour tous les héros).</summary>
        public const int UltimateCharge = 24;
        /// <summary>Charge gagnée par case parcourue.</summary>
        public const int ChargePerCell = 1;
        /// <summary>Charge gagnée par TOUS les héros à chaque fin de round (même ceux qui n'ont pas bougé).</summary>
        public const int ChargePerRound = 3;

        public static float LengthMultiplier(int cells) => 1f + BonusPerCell * Mathf.Max(0, cells - 1);
        /// <summary>Chaîne de 2 : ×1,1 • 3 : ×1,3 • 4 : ×1,5 • 5 : ×2.</summary>
        public static float LinkMultiplier(int heroCount) => ChainMultipliers[Mathf.Clamp(heroCount, 0, ChainMultipliers.Length - 1)];

        // ------------------------------------------------------------------ coup final (carte entièrement remplie)

        /// <summary>Puissance des coups finaux, en fraction de l'ATK cumulée des héros debout.</summary>
        public const float SmallStrike = 0.4f, MediumStrike = 0.6f, BigStrike = 3.5f;

        /// <summary>Coup final selon la plus longue chaîne du round.</summary>
        public struct FinalStrike
        {
            public int Hits;          // nombre de coups
            public float Power;       // fraction de l'ATK d'équipe par coup
            public bool SingleTarget; // true = un seul ennemi au hasard, sinon tous
            public string Label;
        }

        /// <summary>
        /// 1 : petit coup à tous • 2 : 2 coups moyens à tous • 3 : 5 coups moyens à tous
        /// • 4 : 1 gros coup à tous • 5 : 5 gros coups sur UN ennemi au hasard.
        /// </summary>
        public static FinalStrike FinalStrikeFor(int maxChain)
        {
            switch (Mathf.Clamp(maxChain, 1, 5))
            {
                case 1: return new FinalStrike { Hits = 1, Power = SmallStrike, Label = "Petit coup" };
                case 2: return new FinalStrike { Hits = 2, Power = MediumStrike, Label = "2 coups" };
                case 3: return new FinalStrike { Hits = 5, Power = MediumStrike, Label = "5 coups" };
                case 4: return new FinalStrike { Hits = 1, Power = BigStrike, Label = "Coup massif" };
                default: return new FinalStrike { Hits = 5, Power = BigStrike, SingleTarget = true, Label = "Exécution x5" };
            }
        }

        public static float ElementMultiplier(LinkColor attacker, LinkColor defender)
        {
            if (Beats(attacker, defender)) return AdvantageMultiplier;
            if (Beats(defender, attacker)) return DisadvantageMultiplier;
            return 1f;
        }

        /// <summary>Feu > Vent > Eau > Feu ; Lumière et Ombre se battent mutuellement (avantage des deux côtés).</summary>
        static bool Beats(LinkColor a, LinkColor b) =>
            (a == LinkColor.Red && b == LinkColor.Green) ||
            (a == LinkColor.Green && b == LinkColor.Blue) ||
            (a == LinkColor.Blue && b == LinkColor.Red) ||
            (a == LinkColor.Yellow && b == LinkColor.Purple) ||
            (a == LinkColor.Purple && b == LinkColor.Yellow);

        public static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }
}
