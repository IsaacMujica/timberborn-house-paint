using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using UnityEngine;

namespace HousePaint
{
    /// <summary>One open barrel per colour, with the paint in it on show.</summary>
    public sealed record HousePaintTanksSpec : ComponentSpec
    {
        /// <summary>The paint of a tank is a child of the finished model with this name and the colour's, as high as a full tank.</summary>
        [Serialize] public string PartPrefix { get; init; }

        [Serialize] public int BarrelsPerPaint { get; init; }
    }

    /// <summary>Raises and lowers the paint in the tanks.</summary>
    public sealed class Tanks : BaseComponent, IAwakableComponent, IExtension
    {
        private readonly Dictionary<Paint, (Transform Part, Vector3 Full)> _paints = new Dictionary<Paint, (Transform, Vector3)>();

        public int BarrelsPerPaint { get; private set; }

        public void Awake() => BarrelsPerPaint = GetComponent<HousePaintTanksSpec>().BarrelsPerPaint;

        public void Clear()
        {
            foreach (var paint in Paint.All) Show(paint, 0f);
        }

        /// <summary>Shows as much as fits, and gives back what is left for the next tanks.</summary>
        public float Show(Paint paint, float barrels)
        {
            if (_paints.Count == 0) FindPaints();
            if (!_paints.TryGetValue(paint, out var tank)) return barrels;
            var here = Mathf.Min(barrels, BarrelsPerPaint);
            var height = tank.Full.y * here / BarrelsPerPaint;
            if (tank.Part.localScale.y != height) tank.Part.localScale = new Vector3(tank.Full.x, height, tank.Full.z);
            if (tank.Part.gameObject.activeSelf != here > 0f) tank.Part.gameObject.SetActive(here > 0f);
            return barrels - here;
        }

        private void FindPaints()
        {
            var prefix = GetComponent<HousePaintTanksSpec>().PartPrefix;
            var parts = GetComponent<BuildingModel>().FinishedModel.GetComponentsInChildren<Transform>(true);
            foreach (var paint in Paint.All)
            {
                if (parts.FirstOrDefault(part => part.name == prefix + paint.Id) is { } found) _paints.Add(paint, (found, found.localScale));
            }
        }
    }
}
