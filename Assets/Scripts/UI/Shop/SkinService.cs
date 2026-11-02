using System.Collections.Generic;
using UIModule.Data.ScriptableObjects;
using UIModule.UI.Services;
using FallingPlatformsSurvival.Platform;

namespace UIModule.UI.Shop
{
    public sealed class SkinService
    {
        public const string SelectedSkinIndexKey = "selected_skin_index";

        private readonly SkinDatabaseSO database;
        private readonly ISaveService saveService;
        private readonly IProfileService profile;

        private int currentSkinIndex = -1;

        public SkinService(SkinDatabaseSO skinDatabase, ISaveService persistence)
        {
            database = skinDatabase;
            saveService = persistence;
        }

        public SkinService(SkinDatabaseSO skinDatabase, IProfileService persistence)
        {
            database = skinDatabase;
            profile = persistence;
        }

        public void Initialize()
        {
            if (profile != null)
            {
                var skins = GetAllSkins();
                currentSkinIndex = -1;
                var selectedId = profile.Snapshot.selectedSkinId;
                for (int i = 0; i < skins.Count; i++)
                    if (skins[i] != null && skins[i].id == selectedId && IsUnlocked(i)) currentSkinIndex = i;
                if (currentSkinIndex < 0) currentSkinIndex = ResolveValidatedIndex(-1);
                return;
            }
            currentSkinIndex = ResolveValidatedIndex(saveService.GetInt(SelectedSkinIndexKey, 0));

            if (HasAnySkins())
            {
                SaveCurrentIndex();
            }
        }

        public int GetCurrentSkinIndex()
        {
            return currentSkinIndex;
        }

        public void SetCurrentSkinIndex(int index)
        {
            if (profile != null)
            {
                if (IsUnlocked(index) && profile.SelectSkin(GetAllSkins()[index].id, GetAllSkins()[index].unlocked))
                    currentSkinIndex = index;
                return;
            }
            currentSkinIndex = ResolveValidatedIndex(index);

            if (HasAnySkins())
            {
                SaveCurrentIndex();
            }
        }

        public SkinData GetCurrentSkin()
        {
            var skins = GetAllSkins();

            if (currentSkinIndex < 0 || currentSkinIndex >= skins.Count)
            {
                return null;
            }

            return skins[currentSkinIndex];
        }

        public IReadOnlyList<SkinData> GetAllSkins()
        {
            return database != null && database.skins != null
                ? database.skins
                : System.Array.Empty<SkinData>();
        }

        private bool HasAnySkins()
        {
            return GetAllSkins().Count > 0;
        }

        private int ResolveValidatedIndex(int index)
        {
            var skins = GetAllSkins();

            if (skins.Count == 0)
            {
                return -1;
            }

            if (!IsUnlocked(index))
            {
                for (int i = 0; i < skins.Count; i++) if (IsUnlocked(i)) return i;
                return -1;
            }

            return index;
        }

        public bool IsUnlocked(int index)
        {
            var skins = GetAllSkins();
            if (index < 0 || index >= skins.Count || skins[index] == null || string.IsNullOrEmpty(skins[index].id)) return false;
            // Duplicate IDs must never make a locked item selectable via a different row.
            int matches = 0;
            foreach (var item in skins) if (item != null && item.id == skins[index].id) matches++;
            if (matches != 1) return false;
            return skins[index].unlocked || (profile != null && profile.CanWrite && profile.Owns(skins[index].id));
        }

        private void SaveCurrentIndex()
        {
            saveService.SetInt(SelectedSkinIndexKey, currentSkinIndex);
            saveService.Save();
        }
    }
}
