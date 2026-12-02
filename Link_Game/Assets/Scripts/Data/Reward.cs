using System;
using System.Collections.Generic;
using System.Text;

namespace LinkGame
{
    [Serializable]
    public struct MaterialAmount
    {
        public MaterialType type;
        public int amount;
        public MaterialAmount(MaterialType type, int amount) { this.type = type; this.amount = amount; }
    }

    /// <summary>Lot de récompenses (or, gemmes, matériaux).</summary>
    [Serializable]
    public class Reward
    {
        public int gold;
        public int gems;
        public List<MaterialAmount> materials = new List<MaterialAmount>();

        public bool IsEmpty => gold <= 0 && gems <= 0 && materials.Count == 0;

        public Reward AddMaterial(MaterialType type, int amount)
        {
            if (amount <= 0) return this;
            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i].type != type) continue;
                materials[i] = new MaterialAmount(type, materials[i].amount + amount);
                return this;
            }
            materials.Add(new MaterialAmount(type, amount));
            return this;
        }

        public void Add(Reward other)
        {
            if (other == null) return;
            gold += other.gold;
            gems += other.gems;
            foreach (var m in other.materials) AddMaterial(m.type, m.amount);
        }

        public Reward Clone()
        {
            var r = new Reward();
            r.Add(this);
            return r;
        }

        public string Describe(string separator = "   ")
        {
            var sb = new StringBuilder();
            if (gold > 0) sb.Append($"<color=#FFD65A>{gold} or</color>");
            if (gems > 0) { if (sb.Length > 0) sb.Append(separator); sb.Append($"<color=#78C8FF>{gems} gemmes</color>"); }
            foreach (var m in materials)
            {
                if (sb.Length > 0) sb.Append(separator);
                sb.Append($"{m.amount} {GameText.MaterialName(m.type)}");
            }
            return sb.Length == 0 ? "Aucune" : sb.ToString();
        }
    }
}
