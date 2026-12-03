using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SkillTree.Traits
{
    [DisallowMultipleComponent]
    public sealed partial class TraitTreeView : MonoBehaviour
    {
        [SerializeField] private TraitCatalog catalog;

        private static readonly Color32 Background = new(13, 21, 34, 255);
        private static readonly Color32 Graph = new(16, 27, 44, 255);
        private static readonly Color32 Card = new(24, 36, 55, 255);
        private static readonly Color32 Rule = new(49, 67, 90, 255);
        private static readonly Color32 Ink = new(235, 244, 255, 255);
        private static readonly Color32 Muted = new(156, 176, 201, 255);
        private static readonly Color32 Faint = new(103, 126, 154, 255);
        private static readonly Color32 Mint = new(101, 223, 195, 255);
        private static readonly Color32 Gold = new(220, 190, 117, 255);
        private static readonly string[] DefaultStats = { "Power", "Guard", "Focus", "Mobility", "Harvest" };

        [Header("Scene layout")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform mapViewport;
        [SerializeField] private RectTransform mapRoot;
        [SerializeField] private TraitMapPointer mapPointer;
        [SerializeField] private TraitMapGraphic links;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button fitButton;
        [SerializeField] private List<Tile> tileBindings = new();
        [SerializeField] private List<StatBinding> statBindings = new();

        [Header("Details panel")]
        [SerializeField] private Text pointValue;
        [SerializeField] private Text acquiredCount;
        [SerializeField] private TraitMapGraphic detailGlyph;
        [SerializeField] private Image detailIconFrame;
        [SerializeField] private Text detailBranch;
        [SerializeField] private Text detailName;
        [SerializeField] private Text detailDescription;
        [SerializeField] private Text detailEffect;
        [SerializeField] private Text detailCost;
        [SerializeField] private Text detailPrerequisites;
        [SerializeField] private Button unlockButton;
        [SerializeField] private Text unlockCaption;
        [SerializeField] private RectTransform detailContent;
        [SerializeField] private RectTransform totals;
        [SerializeField] private float detailsHeight;

        private static readonly string[] CjkFontNames = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" };
        private static string installedCjkFont;

        private readonly Dictionary<string, Tile> tiles = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(Tile from, Tile to)> edges = new();
        private readonly Dictionary<string, Text> statValues = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(Button button, UnityAction action)> listeners = new();

        private TraitProgress progress;
        private TraitNode selected;
        private Font font;
        private Font legacyFont;
        private bool ownsFont;
        private RectTransform unlockRect;
        private Vector2 defaultPrerequisiteSize;
        private Vector2 defaultUnlockPosition;
        private Vector2 defaultTotalsPosition;
        private Vector2 defaultContentSize;
        private float defaultRequirementHeight;
        private Vector2 lastViewportSize;
        private float zoom = 1f;
        private float fitScale = 1f;

        [Serializable]
        private sealed class Tile
        {
            public string Id;
            public Vector2 DataPosition;
            public RectTransform Root;
            public Image Frame;
            public Image Fill;
            public Image Mark;
            public Text Caption;
            public TraitMapGraphic Icon;
            public Button Button;
            [NonSerialized] public TraitNode Node;
            public Vector2 Center => Root.anchoredPosition;
        }

        [Serializable]
        private sealed class StatBinding
        {
            public string Key;
            public Text Value;
        }

        private bool HasSceneLayout =>
            canvas != null && mapViewport != null && mapRoot != null && mapPointer != null &&
            links != null && resetButton != null && fitButton != null &&
            pointValue != null && acquiredCount != null && detailGlyph != null && detailIconFrame != null &&
            detailBranch != null && detailName != null && detailDescription != null && detailEffect != null &&
            detailCost != null && detailPrerequisites != null && unlockButton != null && unlockCaption != null &&
            detailContent != null && totals != null;

        private void Awake()
        {
            if (catalog == null || !HasSceneLayout)
            {
                Debug.LogError("Trait Atlas requires a catalog and a saved UI layout. Check the TraitTreeView bindings in the Editor.", this);
                enabled = false;
                return;
            }

            progress = new TraitProgress(catalog);
            LoadFont();
            BindDetails();
            BindTiles();

            foreach (StatBinding stat in statBindings)
            {
                if (stat != null && stat.Value != null && !string.IsNullOrWhiteSpace(stat.Key))
                    statValues.TryAdd(stat.Key, stat.Value);
            }

            BindButton(resetButton, ResetBuild);
            BindButton(fitButton, FitMap);
            BindButton(unlockButton, UnlockSelected);
            mapPointer.Pan = delta => mapRoot.anchoredPosition += delta / canvas.scaleFactor;
            mapPointer.Zoom = ZoomMap;
            links.Paint = PaintLinks;

            Refresh();
        }

        private void BindDetails()
        {
            unlockRect = (RectTransform)unlockButton.transform;
            defaultPrerequisiteSize = detailPrerequisites.rectTransform.sizeDelta;
            defaultRequirementHeight = detailPrerequisites.rectTransform.rect.height;
            defaultUnlockPosition = unlockRect.anchoredPosition;
            defaultTotalsPosition = totals.anchoredPosition;
            defaultContentSize = detailContent.sizeDelta;
            if (defaultContentSize.y <= 0) defaultContentSize.y = detailsHeight;

            ApplyDataFont(detailBranch);
            ApplyDataFont(detailName);
            ApplyDataFont(detailDescription);
            ApplyDataFont(detailEffect);
            ApplyDataFont(detailPrerequisites);
        }

        private void BindTiles()
        {
            foreach (Tile tile in tileBindings)
            {
                if (tile?.Root == null) continue;

                TraitNode node = progress.Find(tile.Id);
                if (node == null || tile.Frame == null || tile.Fill == null || tile.Mark == null ||
                    tile.Caption == null || tile.Icon == null || tile.Button == null || !tiles.TryAdd(node.Id, tile))
                {
                    tile.Root.gameObject.SetActive(false);
                    continue;
                }

                tile.Node = node;
                tile.Caption.text = NodeName(node);
                ApplyDataFont(tile.Caption);
                tile.Icon.SetStaticIcon(IconFor(node), 15);
                BindButton(tile.Button, () => Select(node));

                if (selected == null || ((selected.Prerequisites?.Count ?? 0) > 0 && (node.Prerequisites?.Count ?? 0) == 0))
                    selected = node;
            }

            foreach (Tile tile in tiles.Values)
            {
                if (tile.Node.Prerequisites == null) continue;
                foreach (string id in tile.Node.Prerequisites)
                    if (id != null && tiles.TryGetValue(id, out Tile parent))
                        edges.Add((parent, tile));
            }

            if (tiles.Count != progress.Nodes.Count)
                Debug.LogWarning("Some traits have no saved scene tile. Synchronize the Trait Atlas layout in the Editor.", this);
        }

        private void BindButton(Button button, UnityAction action)
        {
            button.onClick.AddListener(action);
            listeners.Add((button, action));
        }

        private void Start()
        {
            Canvas.ForceUpdateCanvases();
            FitMap();
        }

        private void LateUpdate()
        {
            if (mapViewport.rect.size != lastViewportSize) FitMap();
        }

        private void OnDestroy()
        {
            foreach ((Button button, UnityAction action) in listeners)
                if (button != null) button.onClick.RemoveListener(action);

            if (progress != null)
            {
                if (mapPointer != null)
                {
                    mapPointer.Pan = null;
                    mapPointer.Zoom = null;
                }
                if (links != null) links.Paint = null;
            }

            if (ownsFont && font != null) Destroy(font);
        }

        private void ApplyDataFont(Text label)
        {
            if (label.font == null || label.font == legacyFont)
                label.font = font;
        }

        private void LoadFont()
        {
            legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (installedCjkFont == null) installedCjkFont = FindCjkFont();
            if (!string.IsNullOrEmpty(installedCjkFont))
            {
                font = Font.CreateDynamicFontFromOSFont(installedCjkFont, 16);
                ownsFont = font != null;
            }
            if (!ownsFont) font = legacyFont;
        }

        private static string FindCjkFont()
        {
            if (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer
                or RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer
                or RuntimePlatform.LinuxEditor or RuntimePlatform.LinuxPlayer)
            {
                string[] installed = Font.GetOSInstalledFontNames();
                foreach (string candidate in CjkFontNames)
                    if (Array.Exists(installed, name => string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase)))
                        return candidate;
            }

            return string.Empty;
        }

        private void Select(TraitNode node)
        {
            selected = node;
            Refresh();
        }

        private void UnlockSelected()
        {
            if (selected != null && progress.TryUnlock(selected.Id)) Refresh();
        }

        private void ResetBuild()
        {
            progress.Reset();
            Refresh();
        }

        private void Refresh()
        {
            pointValue.text = progress.Points.ToString(CultureInfo.InvariantCulture);
            pointValue.resizeTextForBestFit = true;
            pointValue.resizeTextMinSize = 12;
            pointValue.resizeTextMaxSize = 25;
            acquiredCount.text = $"{progress.UnlockedCount} / {progress.Nodes.Count} acquired";
            foreach (Tile tile in tiles.Values) PaintTile(tile);
            links.SetVerticesDirty();

            foreach (var entry in statValues)
            {
                TraitStatTotal total = progress.GetStatTotal(entry.Key);
                double value = total.ApplyTo(catalog.GetBaseStat(entry.Key));
                string current = value.ToString("0.##", CultureInfo.InvariantCulture);
                string bonus = FormatTotal(total);
                entry.Value.text = string.IsNullOrEmpty(bonus) ? current : $"{current}  ({bonus})";
                entry.Value.color = total.Add != 0d || total.Percent != 0d ? Mint : Muted;
            }

            if (selected == null)
            {
                detailBranch.text = string.Empty;
                detailName.text = "No traits available";
                detailDescription.text = string.Empty;
                detailCost.text = string.Empty;
                detailEffect.text = string.Empty;
                detailPrerequisites.text = string.Empty;
                detailGlyph.color = Color.clear;
                unlockButton.interactable = false;
                unlockCaption.text = "Catalog is empty";
                return;
            }

            Color branch = BranchTint(selected.Branch);
            detailIconFrame.color = Color.Lerp(Graph, branch, 0.22f);
            detailGlyph.color = branch;
            detailGlyph.SetStaticIcon(IconFor(selected), 18);
            detailBranch.color = branch;
            detailBranch.text = string.IsNullOrWhiteSpace(selected.Branch) ? "GENERAL" : selected.Branch.ToUpperInvariant();
            detailName.text = NodeName(selected);
            detailDescription.text = string.IsNullOrWhiteSpace(selected.Description) ? " " : selected.Description;
            detailEffect.text = string.IsNullOrWhiteSpace(selected.Stat) ? "Path access" :
                $"{WithSign(selected.Value)}{(selected.Mode == TraitModifierMode.Percent ? "%" : "")} {selected.Stat}";
            detailPrerequisites.text = FormatPrerequisites(selected);
            float textHeight = Mathf.Ceil(detailPrerequisites.preferredHeight) + 4;
            Vector2 expansion = Vector2.up * Mathf.Max(0, textHeight - defaultRequirementHeight);
            detailPrerequisites.rectTransform.sizeDelta = defaultPrerequisiteSize + expansion;
            unlockRect.anchoredPosition = defaultUnlockPosition - expansion;
            totals.anchoredPosition = defaultTotalsPosition - expansion;
            detailContent.sizeDelta = defaultContentSize + expansion;

            TraitState state = progress.GetState(selected);
            int cost = Mathf.Max(0, selected.Cost);
            detailCost.text = cost == 0 ? "Free" : $"Cost  {cost}";
            bool canUnlock = state == TraitState.Ready && progress.Points >= cost;
            unlockButton.interactable = canUnlock;
            unlockButton.targetGraphic.color = canUnlock ? Mint : Graph;
            unlockCaption.color = canUnlock ? Background : Muted;
            unlockCaption.text = state switch
            {
                TraitState.Unlocked => "Acquired",
                TraitState.Locked => "Requires earlier traits",
                _ when !canUnlock => $"Need {cost - progress.Points} more points",
                _ when cost == 0 => "Unlock free trait",
                _ => $"Unlock for {cost} {(cost == 1 ? "point" : "points")}"
            };
        }

        private void PaintTile(Tile tile)
        {
            TraitState state = progress.GetState(tile.Node);
            bool focused = ReferenceEquals(tile.Node, selected);
            Color branch = BranchTint(tile.Node.Branch);
            tile.Frame.color = focused ? Ink : state == TraitState.Unlocked ? Mint : state == TraitState.Ready ? branch : Rule;
            tile.Fill.color = Color.Lerp(Graph, branch, state == TraitState.Unlocked ? 0.38f : state == TraitState.Ready ? 0.20f : 0.055f);
            tile.Mark.color = state == TraitState.Unlocked ? Mint : state == TraitState.Ready ? Gold : Faint;
            tile.Caption.color = focused || state != TraitState.Locked ? Ink : Muted;
            tile.Icon.color = state == TraitState.Locked ? Color.Lerp(Faint, branch, 0.28f) : state == TraitState.Unlocked ? Ink : branch;
            tile.Icon.SetVerticesDirty();
        }

        private string FormatPrerequisites(TraitNode node)
        {
            if ((node.Prerequisites?.Count ?? 0) == 0) return "No prerequisites";
            List<string> list = new(node.Prerequisites.Count);
            foreach (string id in node.Prerequisites)
            {
                TraitNode requirement = progress.Find(id);
                string name = requirement != null ? NodeName(requirement) : id ?? "(missing ID)";
                list.Add($"{name}  [{(progress.IsUnlocked(id) ? "acquired" : "required")}]");
            }

            return string.Join("\n", list);
        }

        private static string FormatTotal(TraitStatTotal total)
        {
            if (total.Add == 0d) return total.Percent == 0d ? "" : WithSign(total.Percent) + "%";
            if (total.Percent == 0d) return WithSign(total.Add);
            return $"{WithSign(total.Add)} / {WithSign(total.Percent)}%";
        }

        private static string WithSign(double value) => value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
        private static string NodeName(TraitNode node) => string.IsNullOrWhiteSpace(node.Name) ? node.Id : node.Name;

        private static string IconFor(TraitNode node)
        {
            if (!string.IsNullOrWhiteSpace(node.Icon)) return node.Icon;
            return node.Branch?.Trim().ToLowerInvariant() switch
            {
                "strike" => "strike",
                "bastion" => "shield",
                "signal" => "focus",
                "drift" => "wing",
                "wild" => "leaf",
                _ => "core"
            };
        }

        private static Color32 BranchTint(string branch) => branch?.Trim().ToLowerInvariant() switch
        {
            "strike" => new Color32(255, 164, 130, 255),
            "bastion" => new Color32(229, 197, 119, 255),
            "signal" => new Color32(178, 160, 255, 255),
            "drift" => new Color32(121, 192, 255, 255),
            "wild" => new Color32(144, 221, 153, 255),
            _ => Mint
        };

        private void FitMap()
        {
            lastViewportSize = mapViewport.rect.size;
            if (lastViewportSize.x <= 0 || lastViewportSize.y <= 0) return;

            Vector2 center = Vector2.zero;
            fitScale = 1f;
            if (tiles.Count > 0)
            {
                Vector2 low = new(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 high = new(float.NegativeInfinity, float.NegativeInfinity);
                foreach (Tile tile in tiles.Values)
                {
                    low = Vector2.Min(low, tile.Center);
                    high = Vector2.Max(high, tile.Center);
                }

                Vector2 span = high - low;
                center = (low + high) * 0.5f;
                float scaleX = Mathf.Max(1, lastViewportSize.x) / Mathf.Max(1, span.x + 144);
                float scaleY = Mathf.Max(1, lastViewportSize.y) / Mathf.Max(1, span.y + 100);
                fitScale = Mathf.Min(scaleX, scaleY, 1.2f);
            }

            zoom = fitScale;
            mapRoot.localScale = new Vector3(zoom, zoom, 1);
            mapRoot.anchoredPosition = -center * zoom + new Vector2(0, 8);
        }

        private void ZoomMap(PointerEventData pointer)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewport, pointer.position, pointer.enterEventCamera, out Vector2 point))
                return;
            float next = Mathf.Clamp(zoom * Mathf.Pow(1.13f, Mathf.Clamp(pointer.scrollDelta.y, -4f, 4f)), fitScale * 0.55f, fitScale * 2.4f);
            mapRoot.anchoredPosition = point - (point - mapRoot.anchoredPosition) * (next / zoom);
            mapRoot.localScale = new Vector3(next, next, 1);
            zoom = next;
        }

        private void PaintLinks(VertexHelper vertices)
        {
            foreach ((Tile from, Tile to) in edges)
            {
                bool acquired = progress.IsUnlocked(from.Id);
                bool inspected = ReferenceEquals(selected, to.Node) || ReferenceEquals(selected, from.Node);
                if (acquired)
                {
                    TraitMapGraphic.Line(vertices, from.Center, to.Center, inspected ? 3.3f : 2.5f,
                        inspected ? Ink : Mint);
                }
                else
                {
                    TraitMapGraphic.DashedLine(vertices, from.Center, to.Center,
                        inspected ? Muted : TraitMapGraphic.LockedLinkColor);
                }
            }
        }
    }
}
