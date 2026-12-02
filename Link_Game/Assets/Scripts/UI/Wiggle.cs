using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Petite oscillation (rotation) pour attirer l'œil : héros sélectionné, cartes à choisir…
    /// Ajouter le composant suffit ; le désactiver remet la rotation à zéro.
    /// </summary>
    public class Wiggle : MonoBehaviour
    {
        public float amplitude = 4f;   // degrés
        public float speed = 13f;      // radians / seconde
        float phase;

        void Awake() => phase = Random.value * Mathf.PI * 2f; // désynchronise les cartes entre elles

        void Update()
        {
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * speed + phase) * amplitude);
        }

        void OnDisable() => transform.localRotation = Quaternion.identity;
    }
}
