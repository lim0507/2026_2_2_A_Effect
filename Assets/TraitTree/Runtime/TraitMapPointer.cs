using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SkillTree.Traits
{
    public sealed class TraitMapPointer : MonoBehaviour, IDragHandler, IScrollHandler
    {
        internal Action<Vector2> Pan;
        internal Action<PointerEventData> Zoom;

        public void OnDrag(PointerEventData eventData) => Pan?.Invoke(eventData.delta);
        public void OnScroll(PointerEventData eventData) => Zoom?.Invoke(eventData);
    }
}
