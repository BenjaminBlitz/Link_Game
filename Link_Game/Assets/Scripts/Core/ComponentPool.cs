using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Pool d'objets générique : on réactive des objets existants au lieu d'en créer/détruire
    /// (Instantiate/Destroy coûtent cher et fragmentent la mémoire sur mobile).
    /// </summary>
    public class ComponentPool<T> where T : Component
    {
        readonly Func<T> factory;
        readonly Stack<T> free = new Stack<T>();
        readonly List<T> active = new List<T>();

        public ComponentPool(Func<T> factory, int prewarm = 0)
        {
            this.factory = factory;
            for (int i = 0; i < prewarm; i++)
            {
                var item = factory();
                item.gameObject.SetActive(false);
                free.Push(item);
            }
        }

        public T Get()
        {
            var item = free.Count > 0 ? free.Pop() : factory();
            item.gameObject.SetActive(true);
            active.Add(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !active.Remove(item)) return;
            item.gameObject.SetActive(false);
            free.Push(item);
        }

        public void ReleaseAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var item = active[i];
                if (item == null) continue;
                item.gameObject.SetActive(false);
                free.Push(item);
            }
            active.Clear();
        }
    }
}
