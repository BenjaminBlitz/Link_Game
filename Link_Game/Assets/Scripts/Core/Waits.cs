using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Cache de <see cref="WaitForSeconds"/> : évite une allocation (et du travail pour le GC) à chaque attente.</summary>
    public static class Waits
    {
        static readonly Dictionary<int, WaitForSeconds> cache = new Dictionary<int, WaitForSeconds>();

        public static WaitForSeconds Seconds(float seconds)
        {
            int key = Mathf.RoundToInt(seconds * 1000f);
            if (!cache.TryGetValue(key, out var wait))
            {
                wait = new WaitForSeconds(key / 1000f);
                cache[key] = wait;
            }
            return wait;
        }
    }
}
