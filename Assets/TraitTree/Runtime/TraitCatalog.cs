using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkillTree.Traits
{
    public enum TraitModifierMode { Add, Percent }

    [Serializable]
    public sealed class TraitNode
    {
        public string Id;
        public string Name;
        public string Branch;
        [TextArea(2, 5)] public string Description;
        [Min(0)] public int Cost;
        public List<string> Prerequisites = new();
        public Vector2 Position;
        public string Stat;
        public TraitModifierMode Mode;
        public float Value;
        public string Icon;
    }

    [CreateAssetMenu(fileName = "TraitCatalog", menuName = "Trait Tree/Trait Catalog")]
    public sealed class TraitCatalog : ScriptableObject
    {
        [Min(0)] public int StartingPoints = 16;
        [Header("Base stats")]
        public float BasePower = 10;
        public float BaseGuard = 10;
        public float BaseFocus = 10;
        public float BaseMobility = 10;
        public float BaseHarvest = 10;

        [Header("Specialization map")]
        public List<TraitNode> Traits = new();

        public double GetBaseStat(string stat) => stat?.Trim().ToLowerInvariant() switch
        {
            "power" => BasePower,
            "guard" => BaseGuard,
            "focus" => BaseFocus,
            "mobility" => BaseMobility,
            "harvest" => BaseHarvest,
            _ => 0
        };
    }
}
