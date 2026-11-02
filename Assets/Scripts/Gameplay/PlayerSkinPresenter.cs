using FallingPlatformsSurvival.Platform;
using UIModule.UI.Shop;
using UnityEngine;

namespace FallingPlatformsSurvival
{
    // Tint is independent of Animator's sprite curves: every animated frame keeps it.
    public sealed class PlayerSkinPresenter : MonoBehaviour
    {
        private SpriteRenderer target;
        private void OnEnable()
        {
            target = GetComponentInChildren<SpriteRenderer>(true);
            PlatformServices.Profile.Changed += Apply;
            Apply();
        }
        private void Apply()
        {
            var settings = IntegrationSettings.Current;
            if (target == null || settings == null) return;
            var skins = new SkinService(settings.skinDatabase, PlatformServices.Profile);
            skins.Initialize();
            var selected = skins.GetCurrentSkin();
            target.color = selected != null ? selected.tint : Color.white;
        }
        private void OnDisable() => PlatformServices.Profile.Changed -= Apply;
    }
}
