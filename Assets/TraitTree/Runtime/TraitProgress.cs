using System;
using System.Collections.Generic;

namespace SkillTree.Traits
{
    public enum TraitState { Locked, Ready, Unlocked }

    public readonly struct TraitStatTotal
    {
        public readonly double Add;
        public readonly double Percent;

        public TraitStatTotal(double add, double percent)
        {
            Add = add;
            Percent = percent;
        }

        /// <summary>Apply flat bonuses, then percentage-point bonuses, to a base stat.</summary>
        public double ApplyTo(double baseValue) => (baseValue + Add) * (1d + Percent / 100d);
    }

    public sealed class TraitProgress
    {
        private readonly Dictionary<string, TraitNode> byId = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<TraitNode> nodes = new();
        private readonly HashSet<string> unlocked = new(StringComparer.OrdinalIgnoreCase);
        private readonly int startingPoints;

        public IReadOnlyList<TraitNode> Nodes => nodes;
        public int Points { get; private set; }
        public int UnlockedCount => unlocked.Count;

        public TraitProgress(TraitCatalog catalog)
        {
            startingPoints = Math.Max(0, catalog.StartingPoints);
            Points = startingPoints;
            if (catalog.Traits == null) return;

            foreach (TraitNode node in catalog.Traits)
            {
                if (node == null || string.IsNullOrWhiteSpace(node.Id) || byId.ContainsKey(node.Id)) continue;
                byId.Add(node.Id, node);
                nodes.Add(node);
            }
        }

        public bool IsUnlocked(string id) => id != null && unlocked.Contains(id);

        public TraitNode Find(string id) => id != null && byId.TryGetValue(id, out TraitNode node) ? node : null;

        public TraitState GetState(TraitNode node)
        {
            if (node == null || !ReferenceEquals(node, Find(node.Id))) return TraitState.Locked;
            if (IsUnlocked(node.Id)) return TraitState.Unlocked;
            if (node.Prerequisites != null)
            {
                foreach (string id in node.Prerequisites)
                {
                    if (!IsUnlocked(id)) return TraitState.Locked;
                }
            }

            return TraitState.Ready;
        }

        public bool TryUnlock(string id)
        {
            TraitNode node = Find(id);
            if (GetState(node) != TraitState.Ready) return false;
            int cost = Math.Max(0, node.Cost);
            if (Points < cost) return false;
            Points -= cost;
            unlocked.Add(node.Id);
            return true;
        }

        public void Reset()
        {
            unlocked.Clear();
            Points = startingPoints;
        }

        public TraitStatTotal GetStatTotal(string stat)
        {
            double add = 0d;
            double percent = 0d;
            foreach (TraitNode node in nodes)
            {
                if (!IsUnlocked(node.Id) || !string.Equals(node.Stat, stat, StringComparison.OrdinalIgnoreCase)) continue;
                if (node.Mode == TraitModifierMode.Percent) percent += node.Value;
                else add += node.Value;
            }

            return new TraitStatTotal(add, percent);
        }
    }
}
