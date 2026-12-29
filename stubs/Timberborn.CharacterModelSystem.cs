// Only to compile without the game's own file: the two members we call, as the game's other assemblies reference them. Never shipped.
using Timberborn.BaseComponentSystem;
using UnityEngine;

namespace Timberborn.CharacterModelSystem
{
    public class CharacterAnimator : BaseComponent
    {
        public void SetBool(string name, bool value) => throw null;
    }

    public class CharacterModel : BaseComponent
    {
        public void LookToward(Vector3 position) => throw null;
    }
}
