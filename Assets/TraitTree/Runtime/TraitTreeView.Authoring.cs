#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SkillTree.Traits
{
    public sealed partial class TraitTreeView
    {
        [SerializeField, HideInInspector] private Sprite authoringRoundedSprite;
        [SerializeField, HideInInspector] private Text authoringEmptyMap;
        [SerializeField, HideInInspector] private string authoringSignature;
        private Font authoringFont;

        /// <summary>Lay out the editable Canvas once when authoring a new Trait Atlas prefab.</summary>
        public void BuildSceneUI(TraitCatalog source, Sprite roundedSprite)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (canvas != null) throw new InvalidOperationException("The Trait Atlas Canvas is already placed.");
            authoringRoundedSprite = roundedSprite;
            LoadAuthoringFont();

            RectTransform stage = Box(transform, "Canvas");
            stage.sizeDelta = new Vector2(1440, 900);
            canvas = stage.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = stage.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;
            stage.gameObject.AddComponent<GraphicRaycaster>();
            RectTransform backdrop = Fill(stage, "Background", Background);
            Stretch(backdrop);

            BuildHeader(backdrop);
            BuildMap(backdrop);
            BuildDetails(backdrop);
            SyncSceneUI(source);
        }

        /// <summary>Apply catalog changes to placed nodes while preserving layout and object identity.</summary>
        public bool SyncSceneUI(TraitCatalog source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (mapRoot == null) throw new InvalidOperationException("Place Trait Atlas UI before synchronizing.");
            if (catalog == source && authoringSignature == MakeAuthoringSignature(source)) return false;

            catalog = source;
            LoadAuthoringFont();
            TraitProgress preview = new(source);
            Dictionary<string, Tile> previous = new(StringComparer.OrdinalIgnoreCase);
            foreach (Tile tile in tileBindings)
                if (tile?.Root != null && !string.IsNullOrEmpty(tile.Id))
                    previous.TryAdd(tile.Id, tile);

            TraitNode initial = null;
            Dictionary<string, Tile> current = new(StringComparer.OrdinalIgnoreCase);
            List<Tile> ordered = new();
            bool fitPreview = false;
            foreach (TraitNode node in preview.Nodes)
            {
                if (!previous.TryGetValue(node.Id, out Tile tile))
                {
                    tile = CreateAuthoredTile(node);
                    fitPreview = true;
                }
                else if (tile.DataPosition != node.Position)
                {
                    // Preserve a manual move unless the same trait's data coordinates changed.
                    tile.DataPosition = node.Position;
                    tile.Root.anchoredPosition = node.Position;
                    fitPreview = true;
                }

                tile.Id = node.Id;
                tile.Root.name = node.Id;
                tile.Caption.text = NodeName(node);
                tile.Icon.SetStaticIcon(IconFor(node), 15);
                current.Add(node.Id, tile);
                ordered.Add(tile);
                if (initial == null || ((initial.Prerequisites?.Count ?? 0) > 0 && (node.Prerequisites?.Count ?? 0) == 0))
                    initial = node;
            }

            // Only remove former managed tiles. Custom hierarchy children stay in place.
            foreach (Tile tile in tileBindings)
                if (tile?.Root != null && (!current.TryGetValue(tile.Id ?? "", out Tile retained) || tile != retained))
                {
                    DestroyImmediate(tile.Root.gameObject);
                    fitPreview = true;
                }
            tileBindings = ordered;
            authoringEmptyMap.gameObject.SetActive(ordered.Count == 0);

            List<TraitMapGraphic.StaticLink> placedLinks = new();
            foreach (TraitNode node in preview.Nodes)
            {
                Tile tile = current[node.Id];
                ApplyTilePreview(tile, node, preview.GetState(node), node == initial);
                if (node.Prerequisites == null) continue;
                foreach (string id in node.Prerequisites)
                    if (id != null && current.TryGetValue(id, out Tile parent))
                        placedLinks.Add(new TraitMapGraphic.StaticLink(parent.Center, tile.Center));
            }

            links.SetStaticLinks(placedLinks);
            ExpandMapGraphicBounds();
            if (fitPreview) FitMapPreview();
            SyncPreviewStatistics(source, preview);
            ApplyDetailsPreview(preview, initial);
            authoringSignature = MakeAuthoringSignature(source);
            return true;
        }

        private void ExpandMapGraphicBounds()
        {
            Vector2 requiredSize = mapRoot.sizeDelta;
            foreach (Tile tile in tileBindings)
            {
                Vector2 position = tile.Center;
                requiredSize.x = Mathf.Max(requiredSize.x, (Mathf.Abs(position.x) + 72) * 2);
                requiredSize.y = Mathf.Max(requiredSize.y, (Mathf.Abs(position.y) + 52) * 2);
            }
            mapRoot.sizeDelta = requiredSize;
        }

        private void FitMapPreview()
        {
            if (tileBindings.Count == 0) return;
            Vector2 low = tileBindings[0].Center;
            Vector2 high = low;
            foreach (Tile tile in tileBindings)
            {
                low = Vector2.Min(low, tile.Center);
                high = Vector2.Max(high, tile.Center);
            }

            Vector2 span = high - low;
            Vector2 center = (low + high) * 0.5f;
            // A prefab's screen-space Canvas follows the editor window, which is tiny in batch mode.
            // Use the reference viewport so the saved graph preview is independent of the machine.
            Vector2 viewportSize = new(1037, 605);
            float scale = Mathf.Min(viewportSize.x / (span.x + 144), viewportSize.y / (span.y + 100), 1.2f);
            mapRoot.localScale = new Vector3(scale, scale, 1);
            mapRoot.anchoredPosition = -center * scale + new Vector2(0, 8);
        }

        private void LoadAuthoringFont()
        {
            if (authoringFont == null)
                authoringFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private string MakeAuthoringSignature(TraitCatalog source)
        {
            StringBuilder signature = new(JsonUtility.ToJson(source));
            foreach (Tile tile in tileBindings)
            {
                if (tile?.Root == null)
                {
                    signature.Append("|missing");
                    continue;
                }

                Vector2 position = tile.Center;
                signature.Append('|').Append(tile.Id)
                    .Append('|').Append(position.x.ToString("R", CultureInfo.InvariantCulture))
                    .Append('|').Append(position.y.ToString("R", CultureInfo.InvariantCulture));
            }
            return Hash128.Compute(signature.ToString()).ToString();
        }

        private void SyncPreviewStatistics(TraitCatalog source, TraitProgress preview)
        {
            List<string> stats = new(DefaultStats);
            foreach (TraitNode node in preview.Nodes)
                if (!string.IsNullOrWhiteSpace(node.Stat) &&
                    !stats.Exists(stat => string.Equals(stat, node.Stat, StringComparison.OrdinalIgnoreCase)))
                    stats.Add(node.Stat);

            foreach (string stat in stats)
            {
                StatBinding binding = statBindings.Find(item =>
                    item?.Value != null && string.Equals(item.Key, stat, StringComparison.OrdinalIgnoreCase));
                if (binding == null)
                {
                    float rowTop = 41 + statBindings.Count * 26;
                    RectTransform row = At(totals, stat, 0, rowTop, 292, 24);
                    if (statBindings.Count % 2 == 0) Surface(row, Graph);
                    PlaceText(row, stat, 13, Muted, 9, 1, 144, 22);
                    Text value = PlaceText(row, "", 13, Ink, 155, 1, 127, 22, FontStyle.Bold, TextAnchor.MiddleRight);
                    value.name = "Current value";
                    binding = new StatBinding { Key = stat, Value = value };
                    statBindings.Add(binding);
                }
                binding.Value.text = source.GetBaseStat(stat).ToString("0.##", CultureInfo.InvariantCulture);
            }

            // Respect an existing manually resized details area. Grow it only when adding rows.
            float requiredRows = 41 + statBindings.Count * 26;
            if (totals.sizeDelta.y < requiredRows)
                totals.sizeDelta = new Vector2(totals.sizeDelta.x, requiredRows);
            detailsHeight = Mathf.Max(detailsHeight, -totals.anchoredPosition.y + totals.sizeDelta.y + 3);
            detailContent.sizeDelta = new Vector2(detailContent.sizeDelta.x, Mathf.Max(detailContent.sizeDelta.y, detailsHeight));
        }

        private static void ApplyTilePreview(Tile tile, TraitNode node, TraitState state, bool focused)
        {
            Color branch = BranchTint(node.Branch);
            tile.Frame.color = focused ? Ink : state == TraitState.Ready ? branch : Rule;
            tile.Fill.color = Color.Lerp(Graph, branch, state == TraitState.Ready ? 0.20f : 0.055f);
            tile.Mark.color = state == TraitState.Ready ? Gold : Faint;
            tile.Caption.color = focused || state == TraitState.Ready ? Ink : Muted;
            tile.Icon.color = state == TraitState.Ready ? branch : Color.Lerp(Faint, branch, 0.28f);
        }

        private void ApplyDetailsPreview(TraitProgress preview, TraitNode node)
        {
            pointValue.text = preview.Points.ToString(CultureInfo.InvariantCulture);
            acquiredCount.text = $"0 / {preview.Nodes.Count} acquired";

            int cost = node == null ? 0 : Mathf.Max(0, node.Cost);
            bool meetsPrerequisites = preview.GetState(node) == TraitState.Ready;
            bool canUnlock = meetsPrerequisites && preview.Points >= cost;
            Color branch = BranchTint(node?.Branch);
            detailIconFrame.color = Color.Lerp(Graph, branch, 0.22f);
            detailGlyph.color = branch;
            detailGlyph.SetStaticIcon(node == null ? "" : IconFor(node), node == null ? 0 : 18);
            detailBranch.color = branch;
            detailBranch.text = node == null ? "" :
                string.IsNullOrWhiteSpace(node.Branch) ? "GENERAL" : node.Branch.ToUpperInvariant();
            detailName.text = node == null ? "No traits available" : NodeName(node);
            detailDescription.text = node?.Description ?? "";
            detailEffect.text = node == null ? "" : string.IsNullOrWhiteSpace(node.Stat) ? "Path access" :
                $"{WithSign(node.Value)}{(node.Mode == TraitModifierMode.Percent ? "%" : "")} {node.Stat}";
            detailCost.text = node == null ? "" : cost == 0 ? "Free" : $"Cost  {cost}";
            detailPrerequisites.text = FormatPreviewPrerequisites(preview, node);

            unlockButton.interactable = canUnlock;
            unlockButton.targetGraphic.color = canUnlock ? Mint : Graph;
            unlockCaption.color = canUnlock ? Background : Muted;
            unlockCaption.text = node == null ? "Catalog is empty"
                : !meetsPrerequisites ? "Requires earlier traits"
                : !canUnlock ? $"Need {cost - preview.Points} more points"
                : cost == 0 ? "Unlock free trait"
                : $"Unlock for {cost} {(cost == 1 ? "point" : "points")}";
        }

        private static string FormatPreviewPrerequisites(TraitProgress preview, TraitNode node)
        {
            if (node == null) return "";
            if ((node.Prerequisites?.Count ?? 0) == 0) return "No prerequisites";
            List<string> labels = new(node.Prerequisites.Count);
            foreach (string id in node.Prerequisites)
            {
                TraitNode requirement = preview.Find(id);
                labels.Add($"{(requirement == null ? id : NodeName(requirement))}  [required]");
            }
            return string.Join("\n", labels);
        }

        private void BuildHeader(RectTransform stage)
        {
            RectTransform header = TopBand(stage, "Header", 0, 0, 0, 106);
            RectTransform divider = Fill(header, "Header rule", Rule);
            Stretch(divider, 24, 0, 24, 105);

            RectTransform brandMark = At(header, "Atlas emblem", 25, 32, 48, 48);
            Surface(brandMark, new Color32(29, 66, 68, 255));
            TraitMapGraphic brandIcon = GraphicAt(brandMark, "Emblem", 0, 0, 48, 48);
            brandIcon.color = Mint;
            brandIcon.SetStaticIcon("core", 17);
            PlaceText(header, "FIELD GUIDE  /  BUILD PLANNER", 11, Mint, 90, 23, 365, 16, FontStyle.Bold);
            PlaceText(header, "Trait Atlas", 36, Ink, 88, 38, 480, 45, FontStyle.Bold);

            RectTransform points = TopRight(header, "Points counter", 151, 29, 192, 54);
            Surface(points, Card);
            PlaceText(points, "POINTS LEFT", 12, Muted, 14, 8, 106, 21, FontStyle.Bold);
            acquiredCount = PlaceText(points, "", 11, Muted, 14, 29, 128, 19);
            pointValue = PlaceText(points, "", 25, Mint, 139, 9, 43, 38, FontStyle.Bold, TextAnchor.MiddleRight);

            acquiredCount.name = "Acquired traits";
            pointValue.name = "Available points";
            pointValue.resizeTextForBestFit = true;
            pointValue.resizeTextMinSize = 12;
            pointValue.resizeTextMaxSize = 25;

            RectTransform resetRoot = TopRight(header, "Reset build", 24, 29, 112, 54);
            resetButton = MakeButton(resetRoot, "Reset", Card, Ink, out _);
        }

        private void BuildMap(RectTransform stage)
        {
            RectTransform map = Fill(stage, "Graph panel", Graph, true);
            Stretch(map, 24, 56, 375, 125);
            PlaceText(map, "Specialization map", 23, Ink, 19, 10, 390, 30, FontStyle.Bold);
            PlaceText(map, "Choose a trait to see its effect and requirements.", 12, Muted, 20, 42, 465, 16);

            RectTransform fitRoot = TopRight(map, "Fit map", 16, 12, 82, 31);
            fitButton = MakeButton(fitRoot, "Fit map", Card, Muted, out _);

            mapViewport = Fill(map, "Map viewport", Graph, false, true);
            Stretch(mapViewport, 2, 50, 2, 64);
            mapViewport.gameObject.AddComponent<RectMask2D>();
            mapPointer = mapViewport.gameObject.AddComponent<TraitMapPointer>();

            TraitMapGraphic grid = GraphicAt(mapViewport, "Grid", 0, 0, 1, 1);
            Stretch(grid.rectTransform);
            grid.color = new Color32(43, 62, 90, 197);
            grid.SetStaticGrid();

            mapRoot = Box(mapViewport, "Pan & zoom");
            mapRoot.anchorMin = mapRoot.anchorMax = new Vector2(0.5f, 0.5f);
            mapRoot.pivot = new Vector2(0.5f, 0.5f);
            mapRoot.anchoredPosition = Vector2.zero;
            mapRoot.sizeDelta = new Vector2(1037, 605);
            links = mapRoot.gameObject.AddComponent<TraitMapGraphic>();
            links.raycastTarget = false;
            authoringEmptyMap = Label(mapViewport, "Add traits to the catalog or import the workbook.", 16,
                Muted, FontStyle.Normal, TextAnchor.MiddleCenter);
            Stretch(authoringEmptyMap.rectTransform, 16, 16, 16, 16);

            RectTransform legend = BottomBand(map, "Map legend", 0, 0, 0, 48);
            RectTransform rule = Fill(legend, "Legend rule", Rule);
            Stretch(rule, 14, 47, 14, 0);
            LegendItem(legend, "Acquired", Mint, 20);
            LegendItem(legend, "Open path", Gold, 116);
            LegendItem(legend, "Locked", Faint, 218);
            RectTransform hint = TopRight(legend, "Map gesture hint", 16, 11, 218, 25);
            Text hintText = Label(hint, "Drag to pan   /   Scroll to zoom", 12, Muted, FontStyle.Normal, TextAnchor.MiddleRight);
            Stretch(hintText.rectTransform);
            RectTransform footer = BottomBand(stage, "Footer", 24, 13, 24, 25);
            PlaceText(footer, "TRAINING SIMULATION", 11, Faint, 2, 2, 290, 20, FontStyle.Bold);
        }

        private void LegendItem(RectTransform legend, string text, Color color, float x)
        {
            RectTransform swatch = At(legend, text + " marker", x, 19, 9, 9);
            Surface(swatch, color);
            PlaceText(legend, text, 12, Muted, x + 15, 11, 90, 25);
        }

        private Tile CreateAuthoredTile(TraitNode node)
        {
            RectTransform root = Box(mapRoot, node.Id);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(50, 50);

            Image frame = Surface(root, Rule, true);
            Button button = AddButton(root, frame);
            button.transition = Selectable.Transition.None;
            RectTransform inner = Fill(root, node.Id + " / Tile body", Card, true);
            Stretch(inner, 2, 2, 2, 2);
            var tile = new Tile
            {
                Id = node.Id,
                Button = button,
                Root = root,
                Frame = frame,
                Fill = inner.GetComponent<Image>(),
                Mark = Surface(At(root, node.Id + " / State marker", 36, 5, 7, 7), Muted),
                Caption = PlaceText(root, NodeName(node), 11, Muted, -35, 50, 120, 24,
                    FontStyle.Bold, TextAnchor.MiddleCenter),
                Icon = GraphicAt(root, node.Id + " / Placeholder icon", 4, 4, 42, 42)
            };
            tile.Caption.resizeTextForBestFit = true;
            tile.Caption.resizeTextMinSize = 9;
            tile.Caption.resizeTextMaxSize = 11;
            tile.Caption.name = node.Id + " / Trait name";
            tile.DataPosition = node.Position;
            tile.Root.anchoredPosition = node.Position;
            return tile;
        }

        private void BuildDetails(RectTransform stage)
        {
            RectTransform details = Fill(stage, "Trait details", Card, true);
            details.anchorMin = new Vector2(1, 0);
            details.anchorMax = new Vector2(1, 1);
            details.offsetMin = new Vector2(-356, 56);
            details.offsetMax = new Vector2(-24, -125);

            PlaceText(details, "TRAIT DETAILS", 12, Mint, 19, 12, 260, 28, FontStyle.Bold);
            RectTransform scrollArea = Box(details, "Details scroll area");
            Stretch(scrollArea, 13, 13, 13, 49);
            scrollArea.gameObject.AddComponent<RectMask2D>();
            Image hitSurface = Surface(scrollArea, Card, true);
            hitSurface.sprite = null;

            ScrollRect scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            scroll.viewport = scrollArea;
            RectTransform content = Box(scrollArea, "Trait information and build totals");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            scroll.content = content;
            detailContent = content;

            RectTransform detailIcon = At(content, "Trait emblem", 6, 5, 52, 52);
            detailIconFrame = Surface(detailIcon, Graph);
            detailGlyph = GraphicAt(detailIcon, "Trait emblem graphic", 0, 0, 52, 52);

            detailBranch = PlaceText(content, "", 11, Mint, 70, 1, 225, 20, FontStyle.Bold);
            detailName = PlaceText(content, "", 23, Ink, 70, 19, 225, 38, FontStyle.Bold);
            detailName.resizeTextForBestFit = true;
            detailName.resizeTextMinSize = 15;
            detailName.resizeTextMaxSize = 23;
            detailDescription = PlaceText(content, "", 14, Muted, 6, 68, 288, 78,
                FontStyle.Normal, TextAnchor.UpperLeft);
            detailDescription.resizeTextForBestFit = true;
            detailDescription.resizeTextMinSize = 11;
            detailDescription.resizeTextMaxSize = 14;
            PlaceText(content, "TRAIT EFFECT", 11, Faint, 6, 151, 278, 17, FontStyle.Bold);
            detailCost = PlaceText(content, "", 12, Muted, 175, 151, 120, 17, FontStyle.Bold, TextAnchor.MiddleRight);
            detailEffect = PlaceText(content, "", 19, Mint, 6, 170, 288, 30, FontStyle.Bold);
            PlaceText(content, "REQUIRES", 11, Faint, 6, 209, 278, 17, FontStyle.Bold);
            detailPrerequisites = PlaceText(content, "", 13, Muted, 6, 231, 288, 64,
                FontStyle.Normal, TextAnchor.UpperLeft);
            unlockButton = MakeButton(At(content, "Unlock selected trait", 6, 303, 292, 44),
                "Unlock", Mint, Background, out unlockCaption);

            totals = At(content, "Build statistics", 6, 367, 292, 170);
            RectTransform divider = At(totals, "Build effects rule", 0, 0, 291, 1);
            Surface(divider, Rule, false, false);
            PlaceText(totals, "BUILD STATS", 12, Ink, 0, 10, 290, 25, FontStyle.Bold);

            detailBranch.name = "Trait branch";
            detailName.name = "Selected trait name";
            detailDescription.name = "Trait description";
            detailCost.name = "Trait cost";
            detailEffect.name = "Trait modifier";
            detailPrerequisites.name = "Trait prerequisites";
            unlockCaption.name = "Unlock label";
        }

        private Button MakeButton(RectTransform root, string title, Color surface, Color ink, out Text caption)
        {
            Image image = Surface(root, surface, true);
            caption = Label(root, title, 14, ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(caption.rectTransform, 5, 1, 5, 1);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 10;
            caption.resizeTextMaxSize = 14;
            return AddButton(root, image);
        }

        private static Button AddButton(RectTransform root, Image image)
        {
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1, 1, 1, 0.83f);
            colors.pressedColor = new Color(1, 1, 1, 0.62f);
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            return button;
        }

        private Text PlaceText(Transform parent, string caption, int size, Color color, float x, float y,
            float width, float height, FontStyle style = FontStyle.Normal, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text text = Label(parent, caption, size, color, style, alignment);
            SetTopLeft(text.rectTransform, x, y, width, height);
            return text;
        }

        private Text Label(Transform parent, string caption, int size, Color color, FontStyle style = FontStyle.Normal,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = Box(parent, string.IsNullOrEmpty(caption) ? "Label" : caption).gameObject.AddComponent<Text>();
            label.font = authoringFont;
            label.text = caption;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.supportRichText = false;
            return label;
        }

        private static TraitMapGraphic GraphicAt(Transform parent, string name, float x, float y, float width, float height)
        {
            TraitMapGraphic graphic = At(parent, name, x, y, width, height).gameObject.AddComponent<TraitMapGraphic>();
            // A centered pivot keeps icons and the grid in their own drawing space.
            RectTransform rect = graphic.rectTransform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width * 0.5f, -y - height * 0.5f);
            graphic.raycastTarget = false;
            return graphic;
        }

        private RectTransform Fill(Transform parent, string name, Color color, bool soften = false, bool raycast = false)
        {
            RectTransform rect = Box(parent, name);
            Surface(rect, color, raycast, soften);
            return rect;
        }

        private Image Surface(RectTransform rect, Color color, bool raycast = false, bool soften = true)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            if (soften)
            {
                image.sprite = authoringRoundedSprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        private static RectTransform Box(Transform parent, string name)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform rect = Box(parent, name);
            SetTopLeft(rect, x, y, width, height);
            return rect;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static RectTransform TopRight(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform rect = Box(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static RectTransform TopBand(Transform parent, string name, float x, float y, float right, float height)
        {
            RectTransform rect = Box(parent, name);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(x, -y - height);
            rect.offsetMax = new Vector2(-right, -y);
            return rect;
        }

        private static RectTransform BottomBand(Transform parent, string name, float x, float y, float right, float height)
        {
            RectTransform rect = Box(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1, 0);
            rect.offsetMin = new Vector2(x, y);
            rect.offsetMax = new Vector2(-right, y + height);
            return rect;
        }

        private static void Stretch(RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

    }
}
#endif
