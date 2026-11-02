# Причины исходных падений и предупреждений

Независимый read-only аудит 20 октября 2026. Ниже гипотезы/подтверждённые ссылки исходного состояния, которые нужно проверить после фактического исправления. Агент не запускал тесты и не менял Unity.

## Восстановление GUID после незавершённого merge

Проблема реальная: текущие пути плагина унаследовали GUID других ресурсов, а настоящие ресурсы получили новые GUID. Массово переписывать сцены не требуется.

| Файл | Требуемый GUID |
|---|---|
| Assets/Fonts/Bungee SDF.asset.meta | 2e31c18d42a94d04ab3a78d0393e7814 |
| Assets/PluginYourGames/Resources/SettingsYG2.asset.meta | 37572b0b8b0d7234ebb4741669323987 |
| Assets/Prefabs/FragilePlatform.prefab.meta | bca1177ed97d4ff58ef641ed8fa1c001 |
| Assets/PluginYourGames/Editor/PluginPrefs.json.meta | 08b0fbe06934d6f4280a282b7ed3b268 |
| Assets/PluginYourGames.meta | 5a42ec61785eb4a428b05d7530414adf |
| Assets/PluginYourGames/Example.meta | 04e611210e22b3349b57a677a9a3d4bf |
| Assets/PluginYourGames/Platforms/YandexGames/Scripts/Editor.meta | 4989f07c4cacf524ba83a7279d279395 |
| Assets/WebGLTemplates.meta | c139b8ece7732e04b8aec4f26ccd0fe9 |

В конфликтных meta оставить один корректный importer для соответствующего типа ресурса, убрать merge markers. Сначала сверить реальные текущие ссылки и дубликаты. У Bungee fileID шрифта 11400000, материала 6453485237370726136. Не удалять сами ресурсы. После refresh проверить через AssetDatabase, что исходный Bungee GUID разрешается в TMP_FontAsset, Fragile GUID в GameObject. TMP Settings и production-сцены/префабы должны иметь валидные font/material ссылки. Исправление нужно проверить, не считать эту таблицу уже выполненной работой.

## Четыре исходных GameplayTests

1. PlatformManager_HasConfiguredSpecialPlatformPrefabsAndWeights: GameScene ссылается на исходный FragilePlatform GUID, занятый конфликтным PluginPrefs.json.meta. Восстановление GUID должно устранить отсутствующий prefab; проверять повторным тестом и Editor.
2. MovingPlatform_MovesHorizontallyAndReportsDelta и MovingPlatform_UsesRailWayLengthAsTravelBounds: EditMode создаёт компонент, но не вызывает его Awake/OnEnable после задания полей. FixedUpdate возвращается при platform=null, rail не настроен. Корректно подготовить lifecycle или перенести runtime проверку в PlayMode. Сохранить assertions движения и правильного диапазона, не ослаблять ради успеха.
3. PlatformManagerResetPlatforms_UsesPrefabPool: абсолютное ожидание spawn.y > -2 устарело. Ground y=-5.23, scale.y=2.67, collider offset.y=-0.26482433, size.y=1.4315077; spawn=ground.bounds.max.y+1.45 даёт -2.5760181. Проверять положение относительно bounds, безопасное отсутствие пересечения и достижимость первой платформы, а не двигать authored Ground ради старого числа.

## Риск для владельца revive

MovingPlatform.FixedUpdate перемещает Transform даже после PlatformBehaviour.SetSimulationEnabled(false), поскольку выключение body.simulated само по себе не останавливает скриптовое перемещение. Проверить и корректно остановить движение платформ при Game Over/подготовке revive, не сломав обычное движение.
