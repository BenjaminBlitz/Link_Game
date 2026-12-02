using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Animation d'invocation plein écran :
    ///  1. portail : cercle magique qui tourne, rayon de lumière qui tombe (couleur = meilleure rareté obtenue), éclair ;
    ///  2. scène circulaire : les héros apparaissent en silhouettes noires sur des socles (le héros offert de la
    ///     multi au centre, plus grand). Les Épiques / Légendaires ont une aura qui trahit leur rareté ;
    ///  3. on touche les silhouettes pour les révéler (ou « Tout révéler ») : flash, étoiles, nom, « NOUVEAU »,
    ///     gerbe d'étoiles pour les Épiques, colonne de lumière + secousse pour les Légendaires ;
    ///  4. panneau « Résultats de l'invocation » avec OK / Encore.
    /// Toucher l'écran pendant le portail le passe.
    /// </summary>
    public class SummonCinematic : MonoBehaviour
    {
        class Slot
        {
            public SummonResult Result;
            public RectTransform Root, Body, Stars, Glow;
            public Image Silhouette;
            public Text Name;
            public GameObject NewBadge;
            public bool Revealed;
            public float Scale;
        }

        SummonBanner banner;
        List<SummonResult> results;
        Func<SummonPrice> againPrice;
        Action again, closed;

        RectTransform root, portal, stage, ui;
        CanvasGroup portalGroup, stageGroup;
        Image flash;
        Text ribbonText;
        Button revealAllButton;
        readonly List<Slot> slots = new List<Slot>();
        bool skipPortal, revealingAll, resultsShown;

        public static void Play(SummonBanner banner, List<SummonResult> results, Func<SummonPrice> againPrice, Action again, Action closed)
        {
            var rt = LinkUI.NewRect("SummonCinematic", Game.Popups.transform);
            LinkUI.Stretch(rt);
            rt.SetAsLastSibling();
            var c = rt.gameObject.AddComponent<SummonCinematic>();
            c.banner = banner;
            c.results = results;
            c.againPrice = againPrice;
            c.again = again;
            c.closed = closed;
            c.root = rt;
            c.Build();
            c.StartCoroutine(c.Run());
        }

        // ------------------------------------------------------------------ construction

        void Build()
        {
            // Fond noir qui bloque tout ; toucher = passer le portail.
            var bg = LinkUI.NewImage("Background", root, LinkUI.Square, Color.black, raycast: true);
            LinkUI.Stretch(bg.rectTransform);
            var skip = bg.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => skipPortal = true);

            portal = LinkUI.NewRect("Portal", root);
            LinkUI.Stretch(portal);
            portalGroup = portal.gameObject.AddComponent<CanvasGroup>();
            portalGroup.blocksRaycasts = false;

            stage = LinkUI.NewRect("Stage", root);
            LinkUI.Stretch(stage);
            stageGroup = stage.gameObject.AddComponent<CanvasGroup>();
            stageGroup.alpha = 0f;

            ui = LinkUI.NewRect("UI", root);
            LinkUI.Stretch(ui);

            flash = LinkUI.NewImage("Flash", root, LinkUI.Square, new Color(1, 1, 1, 0));
            LinkUI.Stretch(flash.rectTransform);
        }

        /// <summary>Couleur du rayon : annonce la meilleure rareté obtenue.</summary>
        Color BeamColor()
        {
            var best = Rarity.Common;
            foreach (var r in results) if (r.Hero.rarity > best) best = r.Hero.rarity;
            if (best >= Rarity.Epic) return Palette.RarityColor(best);
            return Palette.Lighten(Palette.Element(banner != null ? banner.theme : LinkColor.Blue), 0.2f);
        }

        // ------------------------------------------------------------------ déroulé

        IEnumerator Run()
        {
            yield return Portal();
            yield return Fade(portalGroup, 0f, 0.25f);
            portal.gameObject.SetActive(false);
            BuildStage();
            yield return Fade(stageGroup, 1f, 0.35f);
            // Les silhouettes apparaissent une par une.
            foreach (var s in slots)
            {
                StartCoroutine(Pop(s.Root, s.Scale, 0.18f));
                yield return Wait(0.05f);
            }
        }

        IEnumerator Portal()
        {
            var beamColor = BeamColor();
            var circleColor = Palette.Lighten(Palette.Element(banner != null ? banner.theme : LinkColor.Blue), 0.15f);
            var center = new Vector2(0.5f, 0.5f);

            var outer = LinkUI.NewImage("Outer", portal, LinkUI.Ring, Palette.WithAlpha(circleColor, 0.9f));
            LinkUI.Place(outer.rectTransform, center, new Vector2(0, -80), Vector2.one * 640f);
            var inner = LinkUI.NewImage("Inner", portal, LinkUI.Ring, Palette.WithAlpha(Palette.Lighten(circleColor, 0.4f), 0.9f));
            LinkUI.Place(inner.rectTransform, center, new Vector2(0, -80), Vector2.one * 420f);
            var core = LinkUI.NewImage("Core", portal, LinkUI.Circle, Palette.WithAlpha(circleColor, 0.35f));
            LinkUI.Place(core.rectTransform, center, new Vector2(0, -80), Vector2.one * 380f);
            // Runes (losanges) qui tournent autour du cercle.
            var runes = LinkUI.NewRect("Runes", portal);
            LinkUI.Place(runes, center, new Vector2(0, -80), Vector2.one * 640f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var rune = LinkUI.NewImage("Rune", runes, LinkUI.Diamond, Palette.Lighten(circleColor, 0.5f));
                LinkUI.Place(rune.rectTransform, center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 270f, Vector2.one * 46f);
            }

            var beam = LinkUI.NewImage("Beam", portal, LinkUI.Square, Palette.WithAlpha(beamColor, 0.85f));
            var beamCore = LinkUI.NewImage("BeamCore", beam.rectTransform, LinkUI.Square, new Color(1, 1, 1, 0.9f));
            var brt = beam.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = new Vector2(90f, 0f);
            var crt = beamCore.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 1f);
            crt.sizeDelta = new Vector2(30f, 0f);

            float beamLength = Mathf.Max(400f, root.rect.height * 0.5f + 80f);
            float t = 0f, duration = 1.8f;
            while (t < duration && !skipPortal)
            {
                t += Time.unscaledDeltaTime;
                float grow = Mathf.Clamp01(t / 0.5f);
                float s = Mathf.Lerp(0.3f, 1f, Ease(grow));
                outer.rectTransform.localScale = Vector3.one * s;
                inner.rectTransform.localScale = Vector3.one * s;
                runes.localScale = Vector3.one * s;
                outer.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 40f);
                inner.rectTransform.localRotation = Quaternion.Euler(0, 0, -t * 70f);
                runes.localRotation = Quaternion.Euler(0, 0, t * 25f);
                core.color = Palette.WithAlpha(circleColor, 0.25f + 0.15f * Mathf.Sin(t * 10f));
                portalGroup.alpha = grow;

                // Le rayon tombe du ciel puis frappe le centre.
                float b = Mathf.Clamp01((t - 0.7f) / 0.35f);
                brt.sizeDelta = new Vector2(90f + 30f * Mathf.Sin(t * 30f), beamLength * Ease(b));
                if (t >= 1.05f && flash.color.a <= 0f && t < 1.2f) StartCoroutine(Flash(Color.white, 0.45f));
                yield return null;
            }
            if (skipPortal) StartCoroutine(Flash(Color.white, 0.3f));
        }

        void BuildStage()
        {
            var center = new Vector2(0.5f, 0.5f);
            // Salle : mur sombre, gradins, sol circulaire.
            var wall = LinkUI.NewImage("Wall", stage, LinkUI.Square, new Color32(22, 24, 44, 255));
            LinkUI.Stretch(wall.rectTransform);
            var rim = LinkUI.NewImage("Rim", stage, LinkUI.Circle, new Color32(68, 60, 78, 255));
            LinkUI.Place(rim.rectTransform, center, new Vector2(0, -60), new Vector2(1260, 1240));
            var floor = LinkUI.NewImage("Floor", stage, LinkUI.Circle, new Color32(36, 56, 108, 255));
            LinkUI.Place(floor.rectTransform, center, new Vector2(0, -40), new Vector2(1120, 1120));
            var floorRing = LinkUI.NewImage("FloorRing", stage, LinkUI.Ring, new Color(0.55f, 0.7f, 1f, 0.35f));
            LinkUI.Place(floorRing.rectTransform, center, new Vector2(0, -40), new Vector2(1060, 1060));
            var innerRing = LinkUI.NewImage("InnerRing", stage, LinkUI.Ring, new Color(0.55f, 0.7f, 1f, 0.25f));
            LinkUI.Place(innerRing.rectTransform, center, new Vector2(0, -40), new Vector2(380, 380));

            // Bandeau du haut.
            var ribbon = LinkUI.NewImage("Ribbon", ui, LinkUI.Rounded, Palette.Gold);
            LinkUI.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(920, 86));
            ribbonText = LinkUI.NewText("Text", ribbon.rectTransform, "Touche les silhouettes pour les révéler", 34, new Color32(70, 40, 10, 255), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            LinkUI.Stretch(ribbonText.rectTransform, 10f);

            revealAllButton = LinkUI.NewButton("RevealAll", ui, "Tout révéler", Palette.Accent, () => StartCoroutine(RevealAll()), 36);
            LinkUI.Place((RectTransform)revealAllButton.transform, new Vector2(0.5f, 0f), new Vector2(0, 170), new Vector2(460, 110));

            // Socles et silhouettes : du moins rare (bout de la spirale) au plus rare (au centre).
            // « Tout révéler » suit cet ordre : la meilleure invocation est révélée en dernier.
            var ordered = new List<SummonResult>(results);
            for (int i = 1; i < ordered.Count; i++) // tri par insertion = stable (garde l'ordre de tirage à rareté égale)
            {
                var item = ordered[i];
                int j = i - 1;
                while (j >= 0 && ordered[j].Hero.rarity > item.Hero.rarity) { ordered[j + 1] = ordered[j]; j--; }
                ordered[j + 1] = item;
            }
            var positions = Layout(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
                slots.Add(CreateSlot(ordered[i], positions[i].pos, positions[i].scale));

            // Les héros plus bas à l'écran passent devant (perspective).
            var byDepth = new List<Slot>(slots);
            byDepth.Sort((a, b) => b.Root.anchoredPosition.y.CompareTo(a.Root.anchoredPosition.y));
            foreach (var s in byDepth) s.Root.SetAsLastSibling();
        }

        /// <summary>
        /// Positions des socles le long d'une spirale arrondie (dans le sens inverse des aiguilles d'une montre) :
        /// elle part de la droite, passe en haut, à gauche, en bas, puis s'enroule jusqu'au centre.
        /// Index 0 = bout extérieur, dernier index = centre (plus grand). Points espacés régulièrement le long de la courbe.
        /// </summary>
        static List<(Vector2 pos, float scale)> Layout(int n)
        {
            var list = new List<(Vector2, float)>();
            var center = new Vector2(0f, -40f);
            if (n == 1) { list.Add((center, 1.6f)); return list; }

            const float turns = 1.2f;                   // un peu plus d'un tour
            const float radiusX = 410f, radiusY = 540f; // plus haute que large (écran portrait)
            const float innerRadius = 0.4f;             // la spirale s'arrête avant le centre : place pour le héros central
            float thetaMax = turns * 2f * Mathf.PI;
            Vector2 Point(float theta)
            {
                float r = innerRadius + (1f - innerRadius) * (1f - theta / thetaMax); // rayon qui diminue vers le centre
                return center + new Vector2(Mathf.Cos(theta) * radiusX, Mathf.Sin(theta) * radiusY) * r;
            }

            // Longueur d'arc cumulée (échantillonnée) pour espacer les héros régulièrement.
            const int samples = 400;
            var lengths = new float[samples + 1];
            var prev = Point(0f);
            for (int i = 1; i <= samples; i++)
            {
                var p = Point(thetaMax * i / samples);
                lengths[i] = lengths[i - 1] + Vector2.Distance(prev, p);
                prev = p;
            }

            // Les n-1 premiers héros sont répartis sur toute la spirale, le dernier (le plus rare) est au centre.
            float usable = lengths[samples];
            int sample = 0;
            for (int k = 0; k < n - 1; k++)
            {
                float target = usable * k / Mathf.Max(1, n - 2);
                while (sample < samples && lengths[sample] < target) sample++;
                float t = k / (float)Mathf.Max(1, n - 2);
                list.Add((Point(thetaMax * sample / samples), Mathf.Lerp(0.85f, 1.05f, t)));
            }
            list.Add((center, 1.35f));
            return list;
        }

        Slot CreateSlot(SummonResult result, Vector2 pos, float scale)
        {
            var hero = result.Hero;
            var rarityColor = Palette.RarityColor(hero.rarity);
            var slot = new Slot { Result = result, Scale = scale };
            var center = new Vector2(0.5f, 0.5f);

            slot.Root = LinkUI.NewRect("Slot " + hero.displayName, stage);
            LinkUI.Place(slot.Root, center, pos, new Vector2(220, 260));
            slot.Root.localScale = Vector3.zero;

            // Socle (ellipse).
            var pedestal = LinkUI.NewImage("Pedestal", slot.Root, LinkUI.Circle, new Color32(18, 22, 44, 255));
            LinkUI.Place(pedestal.rectTransform, center, new Vector2(0, -40), new Vector2(170, 62));
            var pedestalRing = LinkUI.NewImage("PedestalRing", slot.Root, LinkUI.Ring, new Color(0.6f, 0.75f, 1f, 0.55f));
            LinkUI.Place(pedestalRing.rectTransform, center, new Vector2(0, -40), new Vector2(170, 62));

            // Aura des Épiques / Légendaires (avant révélation : on devine qu'il y a quelque chose).
            if (hero.rarity >= Rarity.Epic)
            {
                var glow = LinkUI.NewImage("Glow", slot.Root, LinkUI.Circle, Palette.WithAlpha(rarityColor, 0.3f));
                LinkUI.Place(glow.rectTransform, center, new Vector2(0, 30), new Vector2(190, 190));
                slot.Glow = glow.rectTransform;
                StartCoroutine(Pulse(glow, rarityColor));
            }

            // Silhouette : le sprite du héros teinté en noir, debout sur le socle.
            slot.Body = LinkUI.NewRect("Body", slot.Root);
            slot.Body.anchorMin = slot.Body.anchorMax = center;
            slot.Body.pivot = new Vector2(0.5f, 0f);
            slot.Body.anchoredPosition = new Vector2(0, -50);
            slot.Body.sizeDelta = new Vector2(170, 170);
            slot.Silhouette = LinkUI.NewImage("Silhouette", slot.Body, hero.Portrait != null ? hero.Portrait : LinkUI.Circle, new Color(0, 0, 0, 0.95f), raycast: true);
            slot.Silhouette.preserveAspect = true;
            LinkUI.Stretch(slot.Silhouette.rectTransform);
            var button = slot.Silhouette.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { if (!slot.Revealed) StartCoroutine(Reveal(slot)); });

            // Étoiles + nom (cachés jusqu'à la révélation).
            slot.Stars = LinkUI.Stars(slot.Root, Progression.BaseStars(hero.rarity), 30f, rarityColor);
            slot.Stars.anchorMin = slot.Stars.anchorMax = center;
            slot.Stars.anchoredPosition = new Vector2(0, -88);
            slot.Stars.gameObject.SetActive(false);
            slot.Name = LinkUI.NewText("Name", slot.Root, hero.displayName, 26, Color.white);
            LinkUI.Place(slot.Name.rectTransform, center, new Vector2(0, -122), new Vector2(230, 36));
            slot.Name.gameObject.SetActive(false);

            if (result.IsNew)
            {
                var badge = LinkUI.NewImage("New", slot.Root, LinkUI.Rounded, Palette.Hurt);
                LinkUI.Place(badge.rectTransform, center, new Vector2(0, 140), new Vector2(130, 36));
                var bt = LinkUI.NewText("Text", badge.rectTransform, "NOUVEAU", 22, Color.white);
                LinkUI.Stretch(bt.rectTransform);
                slot.NewBadge = badge.gameObject;
                badge.gameObject.SetActive(false);
            }
            return slot;
        }

        // ------------------------------------------------------------------ révélation

        IEnumerator Reveal(Slot s)
        {
            if (s.Revealed) yield break;
            s.Revealed = true;
            var hero = s.Result.Hero;
            var rarityColor = Palette.RarityColor(hero.rarity);

            StartCoroutine(Burst(s.Root, rarityColor, hero.rarity >= Rarity.Epic ? 2.6f : 1.8f));
            if (hero.rarity >= Rarity.Epic) StartCoroutine(Sparkles(s.Root, rarityColor, hero.rarity >= Rarity.Legendary ? 18 : 10));
            if (hero.rarity >= Rarity.Legendary)
            {
                StartCoroutine(Pillar(s.Root, rarityColor));
                StartCoroutine(Flash(Palette.WithAlpha(rarityColor, 0.55f), 0.5f));
                StartCoroutine(Shake(stage, 14f, 0.35f));
            }
            if (s.Glow != null) s.Glow.gameObject.SetActive(false);

            // Noir → couleurs, avec un petit rebond.
            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.28f);
                s.Silhouette.color = Color.Lerp(new Color(0, 0, 0, 0.95f), Color.white, k);
                s.Body.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            s.Silhouette.color = Color.white;
            s.Body.localScale = Vector3.one;
            s.Stars.gameObject.SetActive(true);
            s.Name.gameObject.SetActive(true);
            StartCoroutine(Pop(s.Stars, 1f, 0.15f));
            if (s.NewBadge != null)
            {
                s.NewBadge.SetActive(true);
                StartCoroutine(Pop((RectTransform)s.NewBadge.transform, 1f, 0.15f));
            }

            // Plusieurs révélations peuvent finir en même temps : le drapeau est posé AVANT l'attente,
            // sinon chacune affichait son propre panneau de résultats (panneau en double).
            if (!resultsShown && slots.TrueForAll(x => x.Revealed))
            {
                resultsShown = true;
                yield return Wait(0.5f);
                ShowResults();
            }
        }

        IEnumerator RevealAll()
        {
            if (revealingAll) yield break;
            revealingAll = true;
            revealAllButton.gameObject.SetActive(false);
            foreach (var s in slots)
            {
                if (s.Revealed) continue;
                StartCoroutine(Reveal(s));
                yield return Wait(s.Result.Hero.rarity >= Rarity.Epic ? 0.45f : 0.15f);
            }
        }

        // ------------------------------------------------------------------ résultats

        void ShowResults()
        {
            revealAllButton.gameObject.SetActive(false);
            ribbonText.text = "Invocation terminée !";

            var panel = LinkUI.NewImage("Results", ui, LinkUI.Rounded, new Color32(58, 40, 28, 245), raycast: true);
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.sizeDelta = new Vector2(1020, 470);
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.Gold;
            outline.effectDistance = new Vector2(4, -4);

            var title = LinkUI.NewText("Title", prt, "Résultats de l'invocation", 44, Palette.Gold);
            LinkUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -45), new Vector2(980, 60));
            var count = LinkUI.NewText("Count", prt, $"{results.Count} héros", 28, Palette.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(count.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -92), new Vector2(980, 36));

            var sb = new StringBuilder();
            var sorted = new List<SummonResult>(results);
            sorted.Sort((a, b) => b.Hero.rarity.CompareTo(a.Hero.rarity));
            foreach (var r in sorted)
            {
                if (sb.Length > 0) sb.Append(",  ");
                string color = ColorUtility.ToHtmlStringRGB(Palette.RarityColor(r.Hero.rarity));
                sb.Append($"<color=#{color}>{Progression.BaseStars(r.Hero.rarity)}* {r.Hero.displayName}</color>");
                if (r.IsNew) sb.Append(" <color=#FF5A50>(nouveau)</color>");
                if (r.FromPity) sb.Append(" <color=#FFD65A>(garantie)</color>");
            }
            var list = LinkUI.NewParagraph("List", prt, sb.ToString(), 28, Palette.Text, TextAnchor.UpperCenter);
            LinkUI.Stretch(list.rectTransform, 30f, 140f, 30f, 120f);

            var ok = LinkUI.NewButton("OK", prt, "OK", Palette.Darken(Palette.Gold, 0.15f), Close, 38);
            LinkUI.Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(-240, 70), new Vector2(420, 100));
            ((Text)ok.GetComponentInChildren<Text>()).color = new Color32(60, 35, 10, 255);

            var price = againPrice != null ? againPrice() : default;
            var more = LinkUI.NewButton("Again", prt, $"Encore\n<size=24>{price.Describe()}</size>", Palette.Accent, () =>
            {
                Close();
                again?.Invoke();
            }, 32);
            LinkUI.Place((RectTransform)more.transform, new Vector2(0.5f, 0f), new Vector2(240, 70), new Vector2(420, 100));
            more.interactable = again != null && price.Affordable;

            StartCoroutine(SlideUp(prt));
        }

        void Close()
        {
            Destroy(gameObject);
            closed?.Invoke();
        }

        // ------------------------------------------------------------------ effets

        static float Ease(float t) => 1f - (1f - t) * (1f - t);

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        static IEnumerator Fade(CanvasGroup g, float to, float duration)
        {
            float from = g.alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            g.alpha = to;
        }

        static IEnumerator Pop(RectTransform rt, float scale, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                rt.localScale = Vector3.one * scale * (k < 0.7f ? Mathf.Lerp(0f, 1.15f, k / 0.7f) : Mathf.Lerp(1.15f, 1f, (k - 0.7f) / 0.3f));
                yield return null;
            }
            rt.localScale = Vector3.one * scale;
        }

        IEnumerator Flash(Color color, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                flash.color = Palette.WithAlpha(color, color.a * (1f - t / duration));
                yield return null;
            }
            flash.color = new Color(1, 1, 1, 0);
        }

        static IEnumerator Pulse(Image glow, Color color)
        {
            while (glow != null && glow.gameObject.activeInHierarchy)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                glow.color = Palette.WithAlpha(color, Mathf.Lerp(0.12f, 0.45f, k));
                glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.1f, k);
                yield return null;
            }
        }

        /// <summary>Anneau de lumière qui s'agrandit et disparaît.</summary>
        IEnumerator Burst(RectTransform at, Color color, float maxScale)
        {
            var ring = LinkUI.NewImage("Burst", stage, LinkUI.Ring, color);
            LinkUI.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), at.anchoredPosition + new Vector2(0, 40) * at.localScale.x, Vector2.one * 160f);
            for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.45f;
                ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, maxScale, Ease(k));
                ring.color = Palette.WithAlpha(color, 1f - k);
                yield return null;
            }
            Destroy(ring.gameObject);
        }

        /// <summary>Gerbe de petites étoiles (Épique et plus).</summary>
        IEnumerator Sparkles(RectTransform at, Color color, int count)
        {
            var parts = new List<(RectTransform rt, Vector2 dir, float spin)>();
            Vector2 origin = at.anchoredPosition + new Vector2(0, 50) * at.localScale.x;
            for (int i = 0; i < count; i++)
            {
                var star = LinkUI.NewImage("Sparkle", stage, LinkUI.Star, Palette.Lighten(color, 0.3f));
                LinkUI.Place(star.rectTransform, new Vector2(0.5f, 0.5f), origin, Vector2.one * UnityEngine.Random.Range(18f, 34f));
                float a = UnityEngine.Random.value * Mathf.PI * 2f;
                parts.Add((star.rectTransform, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(140f, 260f), UnityEngine.Random.Range(-360f, 360f)));
            }
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.7f;
                foreach (var p in parts)
                {
                    p.rt.anchoredPosition = origin + p.dir * Ease(k);
                    p.rt.localRotation = Quaternion.Euler(0, 0, p.spin * k);
                    p.rt.GetComponent<Image>().color = Palette.WithAlpha(Palette.Lighten(color, 0.3f), 1f - k);
                }
                yield return null;
            }
            foreach (var p in parts) Destroy(p.rt.gameObject);
        }

        /// <summary>Colonne de lumière sur le héros (Légendaire).</summary>
        IEnumerator Pillar(RectTransform at, Color color)
        {
            var pillar = LinkUI.NewImage("Pillar", stage, LinkUI.Square, Palette.WithAlpha(color, 0.6f));
            var rt = pillar.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = at.anchoredPosition + new Vector2(0, -40);
            rt.sizeDelta = new Vector2(150f * at.localScale.x, 2000f);
            pillar.transform.SetSiblingIndex(at.GetSiblingIndex()); // derrière le héros
            for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.9f;
                rt.sizeDelta = new Vector2(150f * at.localScale.x * (1f - 0.6f * k), 2000f);
                pillar.color = Palette.WithAlpha(color, 0.6f * (1f - k));
                yield return null;
            }
            Destroy(pillar.gameObject);
        }

        static IEnumerator Shake(RectTransform rt, float amplitude, float duration)
        {
            var start = rt.anchoredPosition;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float a = amplitude * (1f - t / duration);
                rt.anchoredPosition = start + new Vector2(UnityEngine.Random.Range(-a, a), UnityEngine.Random.Range(-a, a));
                yield return null;
            }
            rt.anchoredPosition = start;
        }

        static IEnumerator SlideUp(RectTransform rt)
        {
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = new Vector2(0, Mathf.Lerp(-rt.sizeDelta.y, 30f, Ease(t / 0.3f)));
                yield return null;
            }
            rt.anchoredPosition = new Vector2(0, 30f);
        }
    }
}
