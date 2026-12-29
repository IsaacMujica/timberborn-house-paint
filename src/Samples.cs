using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Common;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.TemplateSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A studio with the work of its visitors on the walls and easels. These pictures are only for show.</summary>
    public sealed record HousePaintSamplesSpec : ComponentSpec
    {
        /// <summary>The empty children of the finished model where a picture hangs, by the start of their names.</summary>
        [Serialize] public string FrameKeyword { get; init; }

        [Serialize] public float PictureWidth { get; init; }

        [Serialize] public float PictureHeight { get; init; }
    }

    /// <summary>Starts with random pictures. Each visitor who leaves has made one of them new.</summary>
    public sealed class Samples : BaseComponent, IInitializableEntity
    {
        private readonly PictureSheets _sheets;
        private readonly IRandomNumberGenerator _random;
        private readonly List<PictureFrame> _frames = new List<PictureFrame>();
        private List<PictureKind> _kinds;

        public Samples(PictureSheets sheets, IRandomNumberGenerator random)
        {
            _sheets = sheets;
            _random = random;
        }

        public void InitializeEntity()
        {
            var spec = GetComponent<HousePaintSamplesSpec>();
            var building = GetComponent<TemplateSpec>().TemplateName;
            _kinds = PictureKind.All.Where(kind => building.EndsWith("." + kind.Faction, StringComparison.Ordinal)).ToList();
            var size = new Vector2(spec.PictureWidth, spec.PictureHeight);
            _frames.AddRange(PictureFrame.Spots(this, spec.FrameKeyword).Select(spot => new PictureFrame(spot, this, size, _sheets)));
            foreach (var frame in _frames) ShowAny(frame);
            GetComponent<Enterable>().EntererRemoved += (_, __) => ShowAny(_frames[_random.Range(0, _frames.Count)]);
        }

        private void ShowAny(PictureFrame frame) =>
            frame.Show(new Hanging(_kinds[_random.Range(0, _kinds.Count)], _random.Range(0, PictureKind.Designs), 0f));
    }
}
