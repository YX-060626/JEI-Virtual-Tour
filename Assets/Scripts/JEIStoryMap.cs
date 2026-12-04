using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>North-up floor maps made from the existing structural wall colliders.</summary>
public sealed class JEIStoryMap : MonoBehaviour
{
    sealed class FloorData
    {
        public readonly List<Rect> Walls = new();
        public readonly List<(string number, Vector2 position)> Rooms = new();
    }

    readonly FloorData[] floors = new FloorData[7];
    readonly List<GameObject> roomLabels = new();
    JEIStructureView view;
    Func<int, Vector3[]> objectives;
    Canvas canvas;
    GameObject miniRoot, fullRoot;
    MapGraphic miniGraphic, fullGraphic;
    TextMeshProUGUI miniFloor, fullFloor;
    TextMeshProUGUI objectiveTitle, objectiveDetail;
    CanvasGroup objectiveRow;
    Material objectiveTextMaterial;
    RectTransform fullPlan;
    Sprite circle;
    Texture2D circleTexture;
    int currentFloor = 1, selectedFloor = 1;
    bool hudEnabled;
    float nextRefresh;
    int objectiveKey = -1, shownObjectiveKey = -1;
    string objectiveHeading, objectiveMetadata;

    public bool IsOpen => fullRoot && fullRoot.activeSelf;
    public int CurrentFloor => currentFloor;
    public event Action OnClosed;

    public void Initialize(JEIStructureView building, Func<int, Vector3[]> currentObjectives)
    {
        if (canvas) throw new InvalidOperationException("The story map is already initialized.");
        if (!building || !building.walkPlayer || building.floors == null || building.floors.Length != 6)
            throw new ArgumentException("A six-floor structure and walking player are required.", nameof(building));
        view = building;
        objectives = currentObjectives;
        for (int i = 0; i < floors.Length; i++) floors[i] = new FloorData();
        BuildFloorGeometry();
        BuildInterface();
        ShowHUD(false);
    }

    public void ShowHUD(bool visible)
    {
        hudEnabled = visible;
        if (miniRoot) miniRoot.SetActive(visible && !IsOpen);
    }

    internal void PresentObjective(int key, string heading = null, string detail = null)
    {
        objectiveKey = key;
        objectiveHeading = heading;
        objectiveMetadata = detail;
    }

    public void OpenMap()
    {
        if (!fullRoot || IsOpen) return;
        UpdateCurrentFloor(true);
        selectedFloor = currentFloor;
        fullRoot.SetActive(true);
        miniRoot.SetActive(false);
        RefreshFullFloor();
    }

    public void CloseMap()
    {
        if (!IsOpen) return;
        fullRoot.SetActive(false);
        miniRoot.SetActive(hudEnabled);
        OnClosed?.Invoke();
    }

    void LateUpdate()
    {
        if (!canvas || !view || !view.walkPlayer) return;
        AnimateObjective();
        UpdateCurrentFloor(false);
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .1f;
        if (miniRoot.activeInHierarchy)
        {
            miniFloor.text = currentFloor == 0 ? "OUTSIDE" : currentFloor + "F";
            miniGraphic.Refresh();
        }
        if (IsOpen) fullGraphic.Refresh();
    }

    void OnDestroy()
    {
        if (circle) Destroy(circle);
        if (circleTexture) Destroy(circleTexture);
        if (objectiveTextMaterial) Destroy(objectiveTextMaterial);
    }

    void UpdateCurrentFloor(bool immediate)
    {
        Vector3 point = view.floors[0].InverseTransformPoint(view.walkPlayer.transform.position);
        bool outside = Mathf.Abs(point.x) > 18.15f || Mathf.Abs(point.z) > 13.15f;
        if (outside && point.y < 2.7f)
        {
            currentFloor = 0;
            return;
        }
        float height = view.walkPlayer.transform.position.y;
        int best = 1;
        float distance = float.MaxValue;
        for (int i = 0; i < view.floors.Length; i++)
        {
            float candidate = Mathf.Abs(view.floors[i].position.y - height);
            if (candidate < distance) { distance = candidate; best = i + 1; }
        }
        // Hold the current level near a stair midpoint to prevent rapid flicker.
        if (!immediate && currentFloor > 0 && currentFloor != best)
        {
            float oldDistance = Mathf.Abs(view.floors[currentFloor - 1].position.y - height);
            if (oldDistance < distance + .55f) return;
        }
        currentFloor = best;
    }

    void BuildFloorGeometry()
    {
        for (int index = 0; index < 6; index++)
        {
            Transform floor = view.floors[index];
            FloorData result = floors[index + 1];
            foreach (BoxCollider box in floor.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!box.enabled || box.isTrigger || !IsStructuralWall(box.transform)) continue;
                Bounds bounds = BoundsInFloor(floor, box);
                if (bounds.min.y > 1.6f || bounds.max.y < .8f || bounds.size.y < .45f) continue;
                if (bounds.size.x < .025f || bounds.size.z < .025f) continue;
                result.Walls.Add(Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z));
            }
            Transform plaques = floor.Find("07_Room_Number_Plaques");
            if (!plaques) continue;
            foreach (Transform plaque in plaques)
            {
                string name = plaque.name;
                int separator = name.IndexOf("__", StringComparison.Ordinal);
                if (separator <= 0 || !char.IsDigit(name[0])) continue;
                Vector3 point = floor.InverseTransformPoint(plaque.position);
                // Labels on the corridor side of the plaque are displaced toward their room.
                point.z += point.z >= 0 ? 1.15f : -1.15f;
                result.Rooms.Add((name.Substring(0, separator), new Vector2(point.x, point.z)));
            }
        }
    }

    static bool IsStructuralWall(Transform part)
    {
        if (part.name is "Wall" or "West stairwell wall" or "East stairwell wall" or "North stairwell wall") return true;
        if (part.name is "Limestone sill wall" or "Limestone pier" or "Internal solid sill" or
            "Lower ball-resistant wall" or "Upper wall fascia" or "Full-height glazed side" or
            "Privacy wall" or "Interior rear wall" or "Privacy return behind entrance" or
            "Slatted entry screen" or "Shower partition") return true;
        return false;
    }

    static Bounds BoundsInFloor(Transform floor, BoxCollider box)
    {
        Matrix4x4 matrix = floor.worldToLocalMatrix * box.transform.localToWorldMatrix;
        Vector3 half = box.size * .5f;
        Bounds result = new(matrix.MultiplyPoint3x4(box.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 sign = new((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            result.Encapsulate(matrix.MultiplyPoint3x4(box.center + Vector3.Scale(sign, half)));
        }
        return result;
    }

    void BuildInterface()
    {
        var root = new GameObject("Story maps", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        JEICinematicUI.ConfigureScaler(root.GetComponent<CanvasScaler>());

        const int diameter = 256;
        const float radius = diameter * .5f;
        circleTexture = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false)
        {
            name = "Minimap circle",
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[diameter * diameter];
        for (int y = 0; y < diameter; y++) for (int x = 0; x < diameter; x++)
        {
            float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * radius);
            pixels[y * diameter + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance));
        }
        circleTexture.SetPixels32(pixels);
        circleTexture.Apply(false, true);
        circle = Sprite.Create(circleTexture, new Rect(0, 0, diameter, diameter), Vector2.one * .5f);

        var mini = RectChild(root.transform, "Minimap", new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -38), new Vector2(264, 264));
        miniRoot = mini.gameObject;
        var border = Image(mini, JEICinematicUI.Divider);
        border.sprite = circle;
        var clipped = RectChild(mini, "Round map", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(261, 261));
        var backdrop = Image(clipped, new Color32(27, 32, 37, 255));
        backdrop.sprite = circle;
        // Fit the entire exterior diagram inside the circle without a stencil dependency.
        var miniPlan = RectChild(clipped, "Map geometry", Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 4), new Vector2(208, 166));
        miniGraphic = miniPlan.gameObject.AddComponent<MapGraphic>();
        miniGraphic.owner = this;
        miniGraphic.mini = true;
        var north = Text(mini, "N", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(40, 30), 19, TextAlignmentOptions.Center);
        north.color = JEICinematicUI.Secondary;
        miniFloor = Text(mini, "1F", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(114, 42), 27, TextAlignmentOptions.Center);
        miniFloor.fontWeight = FontWeight.SemiBold;
        BuildObjective(mini);

        var full = RectChild(root.transform, "Full map", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.offsetMin = full.offsetMax = Vector2.zero;
        fullRoot = full.gameObject;
        Image(full, JEICinematicUI.Background);
        var mapTitle = Text(full, "BUILDING MAP", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(820, 68), 42, TextAlignmentOptions.Center);
        mapTitle.characterSpacing = 4;
        fullFloor = Text(full, "1F", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -115), new Vector2(400, 40), 23, TextAlignmentOptions.Center);
        fullFloor.color = JEICinematicUI.Accent;
        fullPlan = RectChild(full, "Floor plan", Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, -14), new Vector2(1200, 740));
        fullGraphic = fullPlan.gameObject.AddComponent<MapGraphic>();
        fullGraphic.owner = this;
        Text(full, "N", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 342), new Vector2(50, 38), 25, TextAlignmentOptions.Center);
        for (int i = 0; i <= 6; i++)
        {
            int floor = i;
            Button(full, i == 0 ? "OUTSIDE" : i + "F", new Vector2(-450 + i * 150, 55),
                i == 0 ? 136 : 100, () => { selectedFloor = floor; RefreshFullFloor(); });
        }
        Button(full, "CLOSE", Vector2.zero, 132, CloseMap, Vector2.one, Vector2.one, new Vector2(-35, -34), playClick: false);
        fullRoot.SetActive(false);
    }

    void BuildObjective(RectTransform mini)
    {
        var row = RectChild(mini, "Current objective", Vector2.zero, new Vector2(0, 1), new Vector2(0, -25), new Vector2(542, 118));
        objectiveRow = row.gameObject.AddComponent<CanvasGroup>();
        objectiveRow.alpha = 0;
        objectiveRow.blocksRaycasts = false;
        objectiveRow.interactable = false;
        var topLeft = new Vector2(0, 1);
        var dot = Text(row, "•", topLeft, topLeft, new Vector2(0, -1), new Vector2(20, 36), 28, TextAlignmentOptions.TopLeft);
        dot.color = JEICinematicUI.Accent;
        objectiveTitle = Text(row, "", topLeft, topLeft, new Vector2(24, 0), new Vector2(514, 76), 31, TextAlignmentOptions.TopLeft);
        objectiveTitle.fontWeight = FontWeight.SemiBold;
        objectiveDetail = Text(row, "", topLeft, topLeft, new Vector2(24, -42), new Vector2(514, 32), 25, TextAlignmentOptions.TopLeft);
        objectiveDetail.color = JEICinematicUI.Secondary;
        objectiveTextMaterial = new Material(objectiveTitle.fontSharedMaterial) { name = "Objective text outline" };
        objectiveTextMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, .9f));
        objectiveTextMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .18f);
        dot.fontSharedMaterial = objectiveTitle.fontSharedMaterial = objectiveDetail.fontSharedMaterial = objectiveTextMaterial;
    }

    void AnimateObjective()
    {
        bool changing = shownObjectiveKey != objectiveKey;
        float alpha = !changing && objectiveKey >= 0 ? 1f : 0f;
        objectiveRow.alpha = Mathf.MoveTowards(objectiveRow.alpha, alpha, Time.unscaledDeltaTime / .16f);
        if (changing && objectiveRow.alpha > 0f) return;
        if (changing)
        {
            shownObjectiveKey = objectiveKey;
            objectiveTitle.text = objectiveHeading ?? "";
            float height = objectiveTitle.GetPreferredValues(objectiveTitle.text, objectiveTitle.rectTransform.rect.width, Mathf.Infinity).y;
            objectiveDetail.rectTransform.anchoredPosition = new Vector2(24, -Mathf.Ceil(height) - 5);
        }
        if (objectiveDetail.text != objectiveMetadata) objectiveDetail.text = objectiveMetadata ?? "";
    }

    void RefreshFullFloor()
    {
        fullFloor.text = selectedFloor == 0 ? "CAMPUS GROUNDS" : $"FLOOR {selectedFloor}";
        foreach (var label in roomLabels) Destroy(label);
        roomLabels.Clear();
        if (selectedFloor is >= 1 and <= 3)
        {
            foreach (var room in floors[selectedFloor].Rooms)
            {
                Vector2 point = MapGraphic.ToLocal(fullPlan.rect, room.position, selectedFloor);
                var label = Text(fullPlan, room.number, Vector2.one * .5f, Vector2.one * .5f, point,
                    new Vector2(112, 26), 15, TextAlignmentOptions.Center);
                label.color = JEICinematicUI.Text;
                roomLabels.Add(label.gameObject);
            }
        }
        if (selectedFloor > 0)
        {
            AddMapLabel("STAIRS", new Vector2(-15.5f, 0));
            AddMapLabel("STAIRS", new Vector2(15.5f, 0));
            AddMapLabel("LIFT", new Vector2(10.9f, 1.6f));
        }
        if (selectedFloor == 4) AddMapLabel("READING AREA", new Vector2(5.5f, -10f));
        if (selectedFloor == 5)
        {
            AddMapLabel("SPORTS HALL", new Vector2(-3f, 0f));
            AddMapLabel("CHANGING", new Vector2(11f, -9.5f));
        }
        if (selectedFloor == 6) AddMapLabel("ARCHIVE ROOM", new Vector2(0f, -8f));
        fullGraphic.Refresh(true);
    }

    void AddMapLabel(string value, Vector2 point)
    {
        var label = Text(fullPlan, value, Vector2.one * .5f, Vector2.one * .5f,
            MapGraphic.ToLocal(fullPlan.rect, point, selectedFloor), new Vector2(122, 26), 14, TextAlignmentOptions.Center);
        label.color = JEICinematicUI.Secondary;
        roomLabels.Add(label.gameObject);
    }

    static RectTransform RectChild(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static Image Image(RectTransform parent, Color color)
    {
        var image = parent.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI Text(Transform parent, string value, Vector2 anchor, Vector2 pivot,
        Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        var rect = RectChild(parent, value, anchor, pivot, position, size);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = JEICinematicUI.Font;
        label.text = value;
        label.color = JEICinematicUI.Text;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    static void Button(Transform parent, string value, Vector2 pos, float width, Action action,
        Vector2? anchor = null, Vector2? pivot = null, Vector2? overridePosition = null, bool playClick = true)
    {
        var rect = RectChild(parent, value, anchor ?? new Vector2(.5f, 0), pivot ?? new Vector2(.5f, 0),
            overridePosition ?? pos, new Vector2(width, 48));
        var image = Image(rect, Color.clear);
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        var label = Text(rect, value, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero,
            new Vector2(width, 48), 20, TextAlignmentOptions.Center);
        label.characterSpacing = 2f;
        button.targetGraphic = label;
        var colors = button.colors;
        colors.highlightedColor = JEICinematicUI.Accent;
        colors.selectedColor = JEICinematicUI.Accent;
        colors.pressedColor = JEICinematicUI.Secondary;
        button.colors = colors;
        JEIAudioUI.Bind(button, playClick);
        button.onClick.AddListener(() => action());
    }

    /// <summary>A cached floor-plan texture plus ordinary UI markers.</summary>
    sealed class MapGraphic : MonoBehaviour
    {
        public JEIStoryMap owner;
        public bool mini;
        public RectTransform rectTransform => (RectTransform)transform;
        readonly Texture2D[] floorTextures = new Texture2D[7];
        readonly List<RectTransform> markers = new();
        RawImage background;
        Image playerMarker;
        Texture2D diamondTexture, arrowTexture;
        Sprite diamondSprite, arrowSprite;
        int renderedLevel = -1;

        void Awake()
        {
            background = gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;
            diamondTexture = MakeIcon(false);
            arrowTexture = MakeIcon(true);
            diamondSprite = Sprite.Create(diamondTexture, new Rect(0, 0, 32, 32), Vector2.one * .5f);
            arrowSprite = Sprite.Create(arrowTexture, new Rect(0, 0, 32, 32), Vector2.one * .5f);
        }

        void OnDestroy()
        {
            foreach (var texture in floorTextures) if (texture) Destroy(texture);
            if (diamondSprite) Destroy(diamondSprite);
            if (arrowSprite) Destroy(arrowSprite);
            if (diamondTexture) Destroy(diamondTexture);
            if (arrowTexture) Destroy(arrowTexture);
        }

        public void Refresh(bool force = false)
        {
            if (!owner || !owner.view) return;
            int level = mini ? owner.currentFloor : owner.selectedFloor;
            if (!floorTextures[level]) floorTextures[level] = BuildTexture(level);
            if (force || level != renderedLevel)
            {
                background.texture = floorTextures[level];
                renderedLevel = level;
            }

            Vector3[] targets = owner.objectives?.Invoke(level) ?? Array.Empty<Vector3>();
            while (markers.Count < targets.Length)
            {
                var icon = CreateIcon("Objective marker", diamondSprite, JEICinematicUI.Accent);
                markers.Add((RectTransform)icon.transform);
            }
            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].gameObject.SetActive(i < targets.Length);
                if (i >= targets.Length) continue;
                Vector3 point = owner.view.floors[0].InverseTransformPoint(targets[i]);
                markers[i].anchoredPosition = ToLocal(rectTransform.rect, new Vector2(point.x, point.z), level);
                markers[i].sizeDelta = Vector2.one * (mini ? 15 : 23);
            }

            if (!playerMarker) playerMarker = CreateIcon("Player direction", arrowSprite, JEICinematicUI.Text);
            bool showPlayer = level == owner.currentFloor && owner.view.walkPlayer.activeInHierarchy;
            playerMarker.gameObject.SetActive(showPlayer);
            if (!showPlayer) return;
            var player = owner.view.walkPlayer.transform;
            Vector3 playerPosition = owner.view.floors[0].InverseTransformPoint(player.position);
            Vector3 heading = owner.view.floors[0].InverseTransformDirection(player.forward);
            var playerRect = (RectTransform)playerMarker.transform;
            playerRect.anchoredPosition = ToLocal(rectTransform.rect, new Vector2(playerPosition.x, playerPosition.z), level);
            playerRect.sizeDelta = Vector2.one * (mini ? 24 : 28);
            playerRect.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg);
            playerRect.SetAsLastSibling();
        }

        Image CreateIcon(string name, Sprite sprite, Color color)
        {
            var rect = RectChild(transform, name, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.one * 16);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Texture2D MakeIcon(bool arrow)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = arrow ? "Map player arrow" : "Map objective diamond" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + .5f - 16f) / 15f);
                float dy = (y + .5f - 16f) / 15f;
                bool inside = arrow ? dy >= -.75f && dy <= .9f && dx <= (.9f - dy) * .52f : dx + Mathf.Abs(dy) <= .9f;
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        Texture2D BuildTexture(int level)
        {
            int width = mini ? 416 : 1200;
            int height = mini ? 332 : 740;
            var pixels = new Color32[width * height];
            var area = new Rect(0, 0, width, height);
            Color32 floor = new(48, 55, 61, 255);
            Color32 wall = JEICinematicUI.Secondary;
            if (level == 0)
            {
                Paint(pixels, width, height, area, Rect.MinMaxRect(-26f, -24.5f, 26f, 21f), level, new Color32(49, 66, 57, 255));
                Paint(pixels, width, height, area, Rect.MinMaxRect(-18f, -13f, 18f, 13f), level, new Color32(112, 103, 98, 255));
                Outline(pixels, width, height, area, Rect.MinMaxRect(-26f, -24.5f, 26f, 21f), level, wall);
            }
            else
            {
                Paint(pixels, width, height, area, Rect.MinMaxRect(-18f, -13f, 18f, 13f), level, floor);
                Outline(pixels, width, height, area, Rect.MinMaxRect(-18f, -13f, 18f, 13f), level, wall);
                foreach (var line in owner.floors[level].Walls) Paint(pixels, width, height, area, line, level, wall);
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = (mini ? "Minimap " : "Full map ") + level,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static void Paint(Color32[] pixels, int width, int height, Rect area, Rect bounds, int level, Color32 color)
        {
            Vector2 a = ToLocal(area, bounds.min, level), b = ToLocal(area, bounds.max, level);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(width * .5f + a.x), 0, width - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(height * .5f + a.y), 0, height - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(width * .5f + b.x), x0 + 1, width);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(height * .5f + b.y), y0 + 1, height);
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) pixels[y * width + x] = color;
        }

        static void Outline(Color32[] pixels, int width, int height, Rect area, Rect bounds, int level, Color32 color)
        {
            const float t = .12f;
            Paint(pixels, width, height, area, Rect.MinMaxRect(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMin + t), level, color);
            Paint(pixels, width, height, area, Rect.MinMaxRect(bounds.xMin, bounds.yMax - t, bounds.xMax, bounds.yMax), level, color);
            Paint(pixels, width, height, area, Rect.MinMaxRect(bounds.xMin, bounds.yMin, bounds.xMin + t, bounds.yMax), level, color);
            Paint(pixels, width, height, area, Rect.MinMaxRect(bounds.xMax - t, bounds.yMin, bounds.xMax, bounds.yMax), level, color);
        }

        public static Vector2 ToLocal(Rect rect, Vector2 point, int level)
        {
            float width = level == 0 ? 57f : 40f;
            float depth = level == 0 ? 49f : 29f;
            float scale = Mathf.Min(rect.width / width, rect.height / depth);
            return new Vector2(point.x * scale, (point.y + (level == 0 ? 1.75f : 0f)) * scale);
        }
    }
}
