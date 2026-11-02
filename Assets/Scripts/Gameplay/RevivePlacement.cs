using System.Collections.Generic;
using UnityEngine;

namespace FallingPlatformsSurvival
{
    public sealed class RevivePlacement
    {
        public PlatformBehaviour Support;
        public Vector2 PlayerPosition;
        internal readonly List<PlatformBehaviour> Added = new();
    }
}
