using System.Text;
using UnityEditor;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>
    /// Éditeur de cartes : clique sur les cases pour alterner sol / zone noire, génère des formes,
    /// valide la carte (remplissable avec N héros) et enregistre un asset <see cref="MapData"/>.
    /// Menu : Link Game > Éditeur de cartes.
    /// </summary>
    public class LinkMapEditorWindow : EditorWindow
    {
        const int MaxSize = 9;

        int width = 6, height = 6;
        bool[,] floor = new bool[MaxSize, MaxSize];
        int heroCount = 4, enemyCount = 3;
        string mapName = "Nouvelle carte";
        MapData target;
        string validation = "";
        bool valid;
        MapGenerator.Shape shape = MapGenerator.Shape.Pi;
        Vector2 scroll;
        bool painting, paintValue;

        [MenuItem("Link Game/Éditeur de cartes", priority = 0)]
        public static void Open()
        {
            var w = GetWindow<LinkMapEditorWindow>("Cartes Link");
            w.minSize = new Vector2(420, 640);
            if (w.target == null) w.Fill(true);
        }

        void OnEnable()
        {
            if (Selection.activeObject is MapData m) Load(m);
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Carte", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                target = (MapData)EditorGUILayout.ObjectField("Asset", target, typeof(MapData), false);
                if (GUILayout.Button("Charger", GUILayout.Width(80)) && target != null) Load(target);
            }
            mapName = EditorGUILayout.TextField("Nom affiché", mapName);

            EditorGUI.BeginChangeCheck();
            width = EditorGUILayout.IntSlider("Largeur", width, 2, MaxSize);
            height = EditorGUILayout.IntSlider("Hauteur", height, 2, MaxSize);
            if (EditorGUI.EndChangeCheck()) Validate();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tout remplir")) Fill(true);
                if (GUILayout.Button("Tout vider")) Fill(false);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                shape = (MapGenerator.Shape)EditorGUILayout.EnumPopup("Forme", shape);
                if (GUILayout.Button("Générer", GUILayout.Width(80))) FromLayout(MapGenerator.Build(shape, new System.Random()));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Clique / glisse pour peindre : vert = case, noir = zone noire", EditorStyles.miniLabel);
            DrawGrid();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            heroCount = EditorGUILayout.IntSlider("Héros dans l'équipe", heroCount, 1, Progression.TeamSize);
            enemyCount = EditorGUILayout.IntSlider("Ennemis max par vague", enemyCount, 0, 8);
            if (EditorGUI.EndChangeCheck()) Validate();
            EditorGUILayout.HelpBox(validation, valid ? MessageType.Info : MessageType.Error);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = target != null;
                if (GUILayout.Button("Enregistrer dans l'asset")) Save(target);
                GUI.enabled = true;
                if (GUILayout.Button("Enregistrer sous…")) SaveAs();
            }
            EditorGUILayout.LabelField("Texte de la carte :", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(ToLayout(), EditorStyles.textArea, GUILayout.Height(18 * height + 8));
            EditorGUILayout.EndScrollView();
        }

        void DrawGrid()
        {
            float cell = Mathf.Min(40f, (position.width - 40f) / width);
            var rect = GUILayoutUtility.GetRect(cell * width, cell * height, GUILayout.ExpandWidth(false));
            rect.x += 10;
            var e = Event.current;
            for (int row = 0; row < height; row++)
                for (int x = 0; x < width; x++)
                {
                    var r = new Rect(rect.x + x * cell, rect.y + row * cell, cell - 2, cell - 2);
                    EditorGUI.DrawRect(r, floor[x, row] ? new Color(0.35f, 0.65f, 0.35f) : new Color(0.08f, 0.06f, 0.1f));
                    if (!r.Contains(e.mousePosition)) continue;
                    if (e.type == EventType.MouseDown && e.button == 0)
                    {
                        painting = true;
                        paintValue = !floor[x, row];
                        floor[x, row] = paintValue;
                        Validate();
                        e.Use();
                    }
                    else if (e.type == EventType.MouseDrag && painting && floor[x, row] != paintValue)
                    {
                        floor[x, row] = paintValue;
                        Validate();
                        e.Use();
                    }
                }
            if (e.type == EventType.MouseUp) painting = false;
            if (painting) Repaint();
        }

        void Fill(bool value)
        {
            for (int x = 0; x < MaxSize; x++)
                for (int y = 0; y < MaxSize; y++)
                    floor[x, y] = value;
            Validate();
        }

        string ToLayout()
        {
            var sb = new StringBuilder();
            for (int row = 0; row < height; row++)
            {
                for (int x = 0; x < width; x++) sb.Append(floor[x, row] ? '#' : '.');
                if (row < height - 1) sb.Append('\n');
            }
            return sb.ToString();
        }

        void FromLayout(string layout)
        {
            var lines = LinkBoard.ParseLines(layout);
            height = Mathf.Clamp(lines.Count, 2, MaxSize);
            width = 2;
            foreach (var l in lines) width = Mathf.Clamp(Mathf.Max(width, l.Length), 2, MaxSize);
            floor = new bool[MaxSize, MaxSize];
            for (int row = 0; row < height; row++)
                for (int x = 0; x < width && x < lines[row].Length; x++)
                    floor[x, row] = LinkBoard.IsFloorChar(lines[row][x]);
            Validate();
        }

        void Load(MapData m)
        {
            target = m;
            mapName = m.displayName;
            FromLayout(m.layout);
        }

        void Validate()
        {
            valid = LinkPuzzleGenerator.ValidateLayout(ToLayout(), heroCount, enemyCount, out var error);
            int cells = new LinkBoard(ToLayout(), 1).FloorCount;
            validation = valid ? $"Carte valide : {cells} cases, remplissable avec {heroCount} héros (au moins un lien possible)." : error;
            Repaint();
        }

        void Save(MapData m)
        {
            Undo.RecordObject(m, "Modifier la carte");
            m.displayName = mapName;
            m.layout = ToLayout();
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            if (!valid) Debug.LogWarning($"[Cartes] « {mapName} » enregistrée mais invalide : {validation}");
        }

        void SaveAs()
        {
            string path = EditorUtility.SaveFilePanelInProject("Enregistrer la carte", "Map_" + mapName.Replace(' ', '_'), "asset", "Choisis où enregistrer la carte", "Assets/GameData/Maps");
            if (string.IsNullOrEmpty(path)) return;
            var m = CreateInstance<MapData>();
            AssetDatabase.CreateAsset(m, path);
            Save(m);
            target = m;
            Selection.activeObject = m;
        }
    }
}
