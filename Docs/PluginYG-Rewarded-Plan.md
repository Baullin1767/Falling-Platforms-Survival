# План RewardedAdv: одно продолжение забега

Дата: 20 октября 2026. Проект: `D:/Unity/_Projects/Falling-Platforms-Survival`, Unity 6000.5.10f1, база PluginYG v2.007.

**Статус: подготовка завершена; механика не реализована.** Этот этап создаёт только данный документ. Производственные скрипты, плагины, настройки, сцены и чужие документы не изменяются. Рабочее дерево содержит пользовательские изменения; не выполнять массовый commit, очистку или откат.

## 1. Условия начала реализации

Порядок общего внедрения: **база → interstitial → rewarded → leaderboard → purchases**. Базовый чат владеет импортом модулей, bootstrap, профилем, настройками SDK и общими pause/lifecycle-контрактами. Сейчас не создавать параллельную основу и не редактировать общие файлы.

Следующий шаг в этом же чате: прочитать `Docs/PluginYG-Foundation-Status.md`, проверить явную готовность основы, список созданных контрактов, фактические сигнатуры, результаты компиляции и оставшиеся ограничения. При подготовке плана этот файл отсутствовал. Затем убедиться, что этап interstitial завершил изменения общих файлов и передал владение. Наличие файла само по себе не означает готовность. Если основа ещё не готова — сообщить конкретную зависимость, не ждать бесконечно и не начинать производственные изменения.

Названия новых API ниже — **предлагаемые контракты**, а не утверждение, что они уже существуют. Перед реализацией перечитать актуальные общие файлы и переиспользовать эквиваленты основы/interstitial. Не переименовывать их ради совпадения с планом.

## 2. Проверенные источники и исходное состояние

Полностью прочитан `Docs/PluginYG-Review.md`. Статически изучены:

- `Assets/Scripts/Gameplay/GameManager.cs`, `UIManager.cs`, `PlayerController.cs`, `PlatformManager.cs`, `PlatformBehaviour.cs`, `MovingPlatform.cs`, `FragilePlatform.cs`, `SpringPlatform.cs`, `IPlatformLandingResponder.cs`, `CameraFollow2D.cs`, `DeathZoneFollower.cs`, `InfiniteVerticalBackground.cs`, `PointerHoldButton.cs`.
- `Assets/Scripts/Runtime/RuntimeSnapshot.cs`, `Assets/Scripts/FallingPlatformsSurvival.asmdef`.
- `Assets/Scenes/GameScene.unity`, `GameSceneSample.unity`, `ProjectSettings/EditorBuildSettings.asset`, `Physics2DSettings.asset`; сериализованные ссылки UI/камеры/death zone и параметры `Assets/Prefabs/Player.prefab`, `Platform.prefab`.
- `Assets/Tests/EditMode/GameplayTests.cs`, `Assets/Tests/EditMode/Editor/SkinServiceTests.cs`, `Assets/Tests/EditMode/FallingPlatformsSurvival.Tests.EditMode.asmdef`.
- `Assets/PluginYourGames/Scripts/Basic/YG2.cs`, `GamePause.cs`, `GameplayAPI.cs`, `Assets/PluginYourGames/Scripts/Other/PauseGameYG.cs`, `EventsYG2.cs`, `Assets/PluginYourGames/Resources/SettingsYG2.asset`, `Assets/PluginYourGames/Platforms/YandexGames/YandexGames.asset`, `Version.txt`.

Основная документация: [Rewarded Adv](https://max-games.ru/plugin-yg/doc/reward-ad/), [Pause Game](https://max-games.ru/plugin-yg/doc/pause-game/), просмотрены 20.10.2026. Документация RewardedAdv описывает вызов `YG2.RewardedAdvShow(string id, Action callback)` и альтернативное событие `onRewardAdv(string id)`. Отдельные события сообщают открытие, закрытие и ошибку; само закрытие не подтверждает награду. Упомянутый в документации Lock Timer ограничивает частоту просмотров и не заменяет наш отсчёт перед продолжением.

Важные ограничения проверки:

- На момент ревью `Modules` была пуста. При текущем чтении уже появилась папка `Authorization`: основа меняется параллельно. RewardedAdv при проверке ещё отсутствует. Проверить совместимость импортированного модуля с v2.007 обязан владелец базы; не импортировать его повторно в этом этапе.
- В установленном `YG2.cs` подтверждены `nowAdsShow`, `nowRewardAdv` и общие события рекламы. В условных секциях `EventsYG2.cs` видны предполагаемые обработчики RewardedAdv без аргументов для open/close/error и `string` для reward. Это **не проверка реализации отсутствующего модуля**.
- В установленном `PauseGameYG.cs` нет `SetState`, хотя актуальная документация его предлагает. Не писать такой вызов без проверки после импорта/изменений основы.
- `Basic.autoPauseGame=1`, `editEventSystem=1`; авто-пауза сохраняет и восстанавливает глобальные параметры и может конфликтовать с ручным управлением. Решение принадлежит общей основе.
- Unity MCP resource `mcpforunity://editor/state` вернул `no_unity_session`. Компиляция, Console, Play Mode, UI-скриншоты, тесты и реальная реклама **не проверены**. Не запускать тесты, открывающие сцены, параллельно работе базового чата. AGENTS.md в проекте и проверенных родительских каталогах не найден.

### Последствия текущего игрового кода

| Файл / API | Наблюдение | Требование к продолжению |
|---|---|---|
| `GameManager.RestartRun` | Обнуляет время, вызывает ResetPlatforms и ResetBG | Никогда не использовать для revive |
| `HandlePlayerDeath` | GameOver, выключение физики игрока, SetSimulationActive(false), показ UI | Сохранить первую смерть и мир, добавить отдельное состояние запроса/продолжения |
| `GameManager.Update` | Submit/R в GameOver сразу перезапускают | Блокировать и клавиатуру, и публичные переходы при запросе/отсчёте |
| `PlatformManager.Update` | RecyclePlatformsBelowThreshold вызывается даже при SimulationActive=false | Полная заморозка должна запрещать спавн и recycle |
| `MovingPlatform.FixedUpdate` | Перемещает transform без проверки SimulationActive | Выключения Rigidbody2D.simulated недостаточно |
| `PlatformBehaviour.Update` | Vanished продолжает recycle по времени; SetSimulationEnabled не очищает MovementDelta | Не допустить изменений мира и старого дельта-сдвига в подготовке revive |
| `PlayerController.ResetForRun` | Сбрасывает hasJumpedFromStartGround и буферы | Revive должен сохранить запрет повторного касания стартовой земли |
| `CameraFollow2D` | SmoothDamp, minimumY от начальной камеры, SnapToTarget сбрасывает dampVelocity | Явно заморозить follow и восстановить камеру в правильном порядке |
| `DeathZoneFollower` | Update следует за камерой, OnTriggerEnter вызывает смерть | Проверить фактические bounds после снапа камеры, до возвращения Playing |
| `UIManager.Bind` | RemoveAllListeners и привязки Restart/Menu; ShowGameplay явно не скрывает pausePanel | Добавить одну привязку rewarded, соблюдать guard переходов и итоговую паузу |
| `RuntimeSnapshot` | Только Waiting/Playing/GameOver; снимок не содержит всех данных физики | Расширить диагностические поля; текущий snapshot не является полным restore-снимком |

В build settings включены MainMenuScene и GameScene. GameSceneSample — заглушка; его не превращать в дополнительную игровую сцену.

## 3. Правила механики и продуктовое допущение

1. В Game Over показывать явную кнопку **«Продолжить за рекламу»**. Просмотр начинается только по нажатию. После одного успешного revive в этом забеге кнопка недоступна.
2. Резервировать единственный активный запрос синхронно до SDK-вызова. Повторные клики, Submit/R, Restart/Menu и другой рекламный показ не обходят guard.
3. Закрытие без reward, ошибка, отсутствие модуля/SDK, no-fill не воскрешают игрока и оставляют Game Over. Не считать неудачный просмотр использованным revive; повтор разрешать только после достоверного завершения прошлого запроса и освобождения общего шлюза.
4. Reward подтверждает право на revive; возобновление возможно только после окончания рекламы, снятия внешних причин паузы и короткого отсчёта «3, 2, 1». Во время рекламы countdown не идёт. Время выживания не растёт в GameOver, рекламе, отсчёте или любой паузе.
5. Revive сохраняет текущий run ID, прошедшее время, мир, прогресс генератора и визуальный скин. Лимит сбрасывается только при старте нового забега, включая переход через меню; не при rebinding UI или закрытии рекламы. Лимит не хранить как постоянное право в облаке.
6. **Продуктовое допущение, требующее согласования:** основной рейтинг учитывает первую жизнь. Зафиксировать `FirstLifeSurvivalTime` при первой смерти; после revive основной рекорд/рейтинг не улучшать. Общее время продолжать показывать как время этого забега. UI поясняет: «Продолжение не улучшает основной рейтинг». Это предложение, а не действующее правило игры или платформы.
7. Отмена/ошибка не запускают interstitial автоматически. После завершённого rewarded следующий переход Restart/Menu использует согласованную политику interstitial: не показывать два объявления подряд. Переиспользовать общий шлюз/cooldown, не менять глобальные настройки из GameManager.

## 4. Контракты и граница сборок

`Assets/Scripts/FallingPlatformsSurvival.asmdef` не может ссылаться на Assembly-CSharp, где находится YG. Интерфейсы/DTO и gameplay остаются в именованной сборке; YG-адаптер — вне `Assets/Scripts`, без собственного asmdef. Не добавлять `using YG` в gameplay и не перемещать исходники плагина.

### Общие сервисы, которые требуются от основы

- SDK readiness/capability, единый шлюз рекламы с владением запросом и освобождением один раз; отказ Busy до SDK-вызова.
- Причины паузы с независимым снятием: Manual, Platform/Focus, Ad, GameOver, ReviveCountdown. Для отсчёта нужно отличать собственную блокировку симуляции от внешней паузы, иначе timeScale=0 остановит countdown навсегда.
- Единый владелец Time.timeScale, AudioListener, курсора/EventSystem и GameplayStart/Stop. Механика сообщает желаемое состояние, не вызывает Resume/GameplayStart прямо из SDK callback.
- Bootstrap регистрирует сервис до Bind UI; безопасный unavailable-сервис при отсутствии модуля/нецелевом билде. Сброс статик при отключённом domain reload, отписка от SDK и scene lifetime.
- Сигнал результата первой жизни с run ID и признаком ranking eligibility; публикация/сохранение относится к основе и этапу leaderboard, rewarded лишь предоставляет данные.

Если эквивалентов ещё нет, предложить минимальное расширение после передачи владения; не добавлять второй PauseManager/AdsManager.

### Предлагаемый сервис рекламы

Разместить SDK-независимый контракт в `Assets/Scripts/Services/Ads/IRewardedAdService.cs` (или существующей папке контрактов основы):

```csharp
public interface IRewardedAdService
{
    bool CanRequest { get; } // Готовность к запросу, не гарантия наличия рекламы.
    bool TryShow(RewardedAdRequest request,
                 Action<RewardedAdResult> onCompleted);
    void DetachConsumer(RewardedRequestId requestId);
}
```

`RewardedAdRequest`: placement `revive`, уникальный request ID, run ID, scene generation. `RewardedAdResult`: те же идентификаторы, outcome (`Rewarded`, `ClosedWithoutReward`, `Error`, `Unavailable`, `Cancelled`, `TimedOut`), диагностическая причина. `Rewarded` означает подтверждённую награду **и достоверно завершённое рекламное окно**. Completion строго один раз. `TryShow=false` означает, что запрос не принят и callback не ожидается; принятый запрос может завершиться синхронно — GameManager обязан выставить guards заранее.

`DetachConsumer` инвалидирует потребителя, но не обещает закрыть реальную рекламу или освободить глобальный шлюз, пока окно ещё активно. Сервис должен жить дольше GameOverPanel и не терять close после выгрузки сцены. Он не содержит Rigidbody/Transform/UI ссылок и не выдаёт revive сам.

Адаптер: `Assets/Integrations/PluginYG/YGRewardedAdService.cs`. SDK-код оградить фактическим `RewardedAdv_yg`, fallback работает без него. Инъекцию добавить в **существующий** bootstrap основы, точное имя взять из Foundation-Status. Не создавать второй persistent объект YG2Instance.

### Предлагаемый GameManager API

Добавить после передачи владения в `Assets/Scripts/Gameplay/GameManager.cs`:

```csharp
public long RunId { get; }
public bool ReviveUsed { get; }
public bool CanRequestRevive { get; }
public float FirstLifeSurvivalTime { get; }
public bool IsRankingEligible { get; }
public RevivePhase RevivePhase { get; }
public void RequestRewardedRevive(); // Один вход для Button/другого UI.
private void HandleRewardedResult(RewardedAdResult result);
private bool TryPrepareRevive(out RevivePlacement placement);
private void BeginReviveCountdown(RevivePlacement placement);
private void CompleteRevive();
private void InvalidateReviveRequest();
```

`RevivePhase`: None, Requesting, AwaitingClose, Countdown, Committed, Failed. `GameRunState` расширить только при отсутствии эквивалентов основы: `RevivePending`, `ReviveCountdown`; не менять численные значения существующих enum, если они уже сериализуются. Если pending представляется отдельной фазой при GameOver, все переходы дополнительно проверяют фазу. Единственное место успешного commit устанавливает `ReviveUsed=true`; подтверждённое право резервируется заранее, чтобы повторный результат не начинал второй countdown.

При первой смерти атомарно сохранить first-life time/ranking result и заморозить мир. Повторные смерти игнорировать. Не создавать новую запись рейтинга на завершении продолженной жизни. RestartRun начинает новый run ID и сбрасывает flags/time; OnDisable/OnDestroy инвалидируют поколение запроса и countdown. Все публичные переходы, а не только кнопки, используют общий guard interstitial.

### Предлагаемые API физики и UI

| Файл | Изменения при реализации |
|---|---|
| `Assets/Scripts/Gameplay/PlatformManager.cs` | `bool TryPlanRevive(ReviveSafetyContext context, out RevivePlacement placement)`, `bool TryCommitReviveSupport(RevivePlacement placement)`, `void ReleaseReviveSupport()`. Полная заморозка spawn/recycle; snapshot/restore simulated-состояний активных тел без потери velocities. Не сбрасывать nextSpawnY, lastSpawnX, spawnedPlatformCount, normalPlatformsSinceLastSpecial |
| `Assets/Scripts/Gameplay/PlatformBehaviour.cs` | Read-only доступ к collider bounds/состоянию симуляции; явный simulation guard и очистка MovementDelta. Не оживлять Vanished/Recycling автоматически при снятии паузы |
| `Assets/Scripts/Gameplay/MovingPlatform.cs` | Проверять разрешение симуляции до изменения offset/transform; при остановке MovementDelta=0, при продолжении сохранить фазу движения |
| `Assets/Scripts/Gameplay/PlayerController.cs` | `PrepareRevive(Vector2 position, PlatformBehaviour support)`, `SetGameplayInputEnabled(bool enabled)`, `CommitRevive()`, доступ к world capsule geometry для проверки. Prepare очищает ввод/буферы, ставит позицию/rotation, нулевые скорости; физика и ввод остаются выключены до commit; не сбрасывает правило expired start ground |
| `Assets/Scripts/Gameplay/CameraFollow2D.cs` | `SetFollowingEnabled(bool)` и `SnapForRevive(Vector2 position)` либо эквивалент существующего API. Установка проверенной позиции и dampVelocity=0 без возврата к стартовой высоте |
| `Assets/Scripts/Gameplay/DeathZoneFollower.cs` | Read-only bounds/проверка `OverlapsPlayerBounds(Bounds bounds)`; Snap после камеры. Проверка входа только в Playing; не использовать постоянную неуязвимость как замену безопасной позиции |
| `Assets/Scripts/Gameplay/UIManager.cs` | `SetReviveOffer(ReviveOfferState state)`, `SetRunActionsInteractable(bool)`, `ShowReviveCountdown(int seconds)`, `HideReviveCountdown()`. Bind одной кнопки к RequestRewardedRevive без потери привязок interstitial; согласованное управление pausePanel/touch controls |
| `Assets/Scripts/Runtime/RuntimeSnapshot.cs` | Диагностика RunId, ReviveUsed, phase, FirstLifeSurvivalTime, eligibility и freeze; существующие consumers/конструкторы обновить совместимо |

Новые DTO `RevivePlacement`, `ReviveSafetyContext`, `ReviveOfferState` разместить в `Assets/Scripts/Gameplay/Revive/ReviveContracts.cs`. Настройки — `Assets/Scripts/Gameplay/Revive/ReviveSettings.cs` и `Assets/Settings/ReviveSettings.asset`, если в основе нет общего конфигурационного объекта: countdown=3 секунды, max successful revives=1, safety margin, countdown focus policy, ranking policy=FirstLifeOnly. Значения безопасности откалибровать по фактической геометрии.

## 5. Обработка SDK и защита от повторов

До написания адаптера перечитать **все** импортированные RewardedAdv C#/jslib, общие события рекламы и платформенную реализацию Yandex. В плане нельзя гарантировать текущий порядок reward/close/error или семантику callback по отсутствующему исходнику.

Проверить и записать в итоговом статусе:

1. Точные параметры `RewardedAdvShow`, open/close/error/reward; что происходит при busy, no-fill и исключении; когда меняются nowRewardAdv/nowAdsShow.
2. Как связан callback Action с конкретным показом и очищается ли он после ошибки; возможна ли повторная/поздняя доставка и вызов одновременно callback + onRewardAdv.
3. Порядок reward/close, SDK pause(false) и восстановления EventSystem, включая синхронную Editor simulation. На этой основе выбрать точку terminal settlement без произвольной задержки «подождать один кадр» как гарантии доставки.

Предпочтительный путь подтверждения — **один** request-scoped callback `RewardedAdvShow(id, callback)`, замыкающий immutable request/run/scene IDs. Альтернатива при доказанной необходимости — `onRewardAdv` с точной проверкой ID; уникальный ID вида `revive:<generation>:<request>` использовать только если импортированный модуль допускает произвольные строки. Если ID должен быть постоянным, глобальный сервис сериализует показы и проверяет поколение. Не награждать одновременно из callback и event. Не привязывать reward через EventsYG2 UnityEvent: этот wrapper теряет string ID.

Сервис ведёт `rewardConfirmed`, `closeConfirmed`, `settled`, owner token. Любой дубликат — no-op. Close без reward не выдаёт право. Reward до close лишь запоминается; физика остаётся остановленной. Если модуль допускает reward после close, закрытие хранится до гарантированной точки завершения доставки из исходников; поздний reward активного незавершённого запроса также принимается один раз. После terminal/cancel/invalidate любые callbacks старого поколения игнорируются и диагностируются; они не меняют новый run или сцену. Если контракт доставки установить нельзя, это нерешённый риск SDK, который нужно устранить до приёмки, а не маскировать таймером.

Request timeout считать по монотонному unscaled времени с учётом скрытой вкладки. Таймаут не доказывает закрытие рекламы: не снимать глобальный ad/platform pause и не разрешать второй показ по одному времени. Если открытие не подтвердилось и источник достоверно сообщает отсутствие окна — завершить ошибкой; при неизвестном состоянии отвязать consumer, оставить шлюз занятым до реального terminal/reconciliation. После внешнего закрытия вернуть Game Over и доступные переходы. Пользователь не должен оставаться без объяснения: статус «Не удалось завершить запрос рекламы». Не пытаться отменять рекламу несуществующим API.

Выгрузка сцены отключает consumer и countdown. Persistent adapter продолжает слушать terminal и освобождает только собственный lease. OnDisable/Dispose снимают подписки ровно один раз; уничтоженный GameManager никогда не вызывается. Callback из worker thread, если модуль такое допускает, переносится на Unity main thread до доступа к игре.

## 6. Безопасный respawn без сброса мира

### Подготовка до просмотра

При GameOver остановить simulation полностью и зафиксировать camera/death-zone poses. Кнопка доступна только если можно построить безопасный `RevivePlacement`. Запланировать/зарезервировать опору до запроса рекламы, не восстанавливать игрока заранее. За время рекламы мир не должен менять layout; перед commit повторить проверку и инвалидировать план при смене сцены/поколения.

Не использовать стартовый Ground и `CurrentPlatform` на момент смерти: игрок уже мог упасть, а платформа — исчезнуть. Выбирать только активную обычную неподвижную опору с валидным collider и Idle, либо создавать **резервную обычную опору** из отдельного экземпляра `Platform.prefab`, зарегистрированного у PlatformManager, защищённого от выдачи из пула/recycle. Не использовать Fragile/Spring/Moving как revive support. Обычная платформа сейчас сама не начинает collapse на landing — это подтверждено GameplayTests; не вводить разрушение без отдельного решения.

Начальный кандидат — район сохранённой камеры: центр игрока около `cameraY - verticalOffset`, X в пределах игрового horizontalBounds с учётом ширины игрока и платформы. Использовать фактическую геометрию, а не копировать масштабы transform как размеры collider: у Platform.prefab BoxCollider имеет размер около 3.37 × 0.223 до масштабирования, у Player — CapsuleCollider с offset и неединичным scale.

Проверки плана:

- Низ capsule и верх support находятся выше фактического `deathZone.bounds.max.y` с запасом; capsule не пересекает trigger ни до, ни после снапа камеры. Сейчас offset зоны=-7 и высота=2, камера orthographicSize=7.5, verticalOffset=1.75 — только начальные ориентиры, не универсальные константы.
- Позицию центра вычислять из world capsule offset/extent так, чтобы стопы были на support top + skin gap, а не `+1.45` из старта. Gap меньше groundCheckDistance и достаточно велик против пересечения. Учитывать PlatformEffector2D и подход сверху.
- Capsule не пересекает соседние solids; опора полностью помещается в границах; путь первого прыжка доступен. Проверки пересечений используют сохранённую геометрию либо явно синхронизированные запросы: выключенные simulated тела могут отсутствовать в Physics2D queries.
- Есть достижимая следующая платформа. Если нужно, добавить ограниченный набор обычных промежуточных опор с проверкой расстояний/коллизий, не перестраивая весь мир и не сбрасывая генератор. Для оценки брать фактические jumpForce/moveSpeed/gravityScale: Player.prefab имеет jumpForce=20, тогда как дефолт поля в скрипте=14. Учитывать запас к теоретической баллистике; окончательно подтвердить прыжком в Play Mode.
- Поиск ограничен числом кандидатов; при невозможности показать недоступность до рекламы. Резервные объекты создавать/активировать транзакционно, rollback убирает только их. Не перемещать произвольно существующие платформы и не использовать бесконечный цикл поиска.

### Порядок восстановления

1. Получить результат Rewarded с совпадающими run/request/scene IDs. Резервировать rewardConsumed для этого запроса, удерживать GameOver/Countdown pause. Повторный callback уже не может войти сюда.
2. Повторно проверить placement и commit резервной опоры. Игрок пока с simulated=false/input=false. При техническом отказе оставить Game Over с явной диагностикой, не запускать повторную рекламу для уже подтверждённого права; сохранить право на локальный повтор подготовки в том же run, без второй награды.
3. `PlayerController.PrepareRevive`: очистить keyboard/touch/jump buffer/coyote, CurrentPlatform и скорости; rotation=identity, gravity/bodyType/collider согласно нормальному состоянию игрока, animator Jump в корректное состояние. Сохранить startGroundCollider/death callback и запрет возвращения на истёкшую стартовую землю. Не применять полный ResetForRun.
4. Установить камеру в проверенный pose, сбросить dampVelocity; снапнуть DeathZoneFollower; выполнить `Physics2D.SyncTransforms()` (autoSyncTransforms сейчас выключен). Проверить bounds/overlaps ещё раз. Background не возвращать через ResetBG: сохраняется камера близко к прежней высоте; проверить отсутствие шва после снапа.
5. Показать отсчёт на замороженном мире. Тикать unscaledDeltaTime только при закрытой рекламе и отсутствии Manual/Platform/Focus пауз; собственный Countdown hold не препятствует тикам. Потеря фокуса сохраняет оставшееся время, возврат продолжает его. Ввод от SDK/кнопки просмотра не попадает в jump buffer.
6. При нуле и отсутствии внешних пауз: восстановить только действительно активную физику платформ с сохранёнными скоростями/фазами; не включать vanished; сбросить stale MovementDelta. Включить физику игрока и контролируемое заземление на support, затем Playing/input/HUD. Снять только собственные GameOver/Countdown holds; итоговый timeScale и Gameplay API вычисляет основа.
7. Поддерживать опору не менее начального защищённого интервала **игрового** времени и до выхода игрока с неё. Не удалять под ногами/при паузе; затем передать обычным правилам recycle. Новый RestartRun/выгрузка освобождают reservation и резервные объекты. Не оставлять дубликаты между забегами.

Смерть не блокировать бессрочной неуязвимостью: безопасность доказывается геометрией и реальным первым физическим шагом. Старые trigger callbacks во время подготовки игнорируются по фазе; после commit нормальная смерть снова доступна.

## 7. UI и сцена

Изменения выполнять позже только в `Assets/Scenes/GameScene.unity`, сохранив существующие пользовательские ссылки, элементы и оформление. Точки привязки проверены по YAML:

- `UIRoot` имеет UIManager (`fileID 1965250551`), один Canvas и существующий EventSystem. `GameOverPanel` — объект `1270015320`, ссылка UIManager.gameOverPanel. Панель паузы названа `PauseePanel`; внутри неё есть `GameOverCard`, поэтому **не выбирать контейнер по похожему имени**.
- Кнопка рестарта GameOver определяется ссылкой UIManager.restartButton (`1316716373`), а не глобальным `Find("RestartButton")`: в сцене имена дублируются. Menu также брать из сериализованной ссылки.
- Добавить в настоящий GameOverPanel `ContinueRewardedButton` (Button + label «Продолжить за рекламу»), `ReviveStatusText` и пояснение FirstLifeOnly. Сохранить доступность Restart/Menu до запроса. При необходимости увеличить/перестроить карточку под три действия, не наложить кнопку на FinalTimeText/RestartHintText.
- Добавить отдельный `ReviveCountdownOverlay` последним sibling UIRoot поверх HUD; он блокирует игровые raycast, но не отключает EventSystem всего проекта. Ссылки UIManager: rewarded button, status text, overlay, countdown label. В Awake/validation проверить назначение.
- Состояния: loading SDK/занято — disabled с объяснением; available — кнопка; Requesting — «Ожидание рекламы…», все переходы/горячие клавиши заблокированы; error/no reward — Game Over и короткий статус, переходы снова доступны после terminal; used — скрыть кнопку либо показать «Продолжение использовано»; countdown — только отсчёт, без touch/pause/restart действий.
- Выбор EventSystem не должен автоматически активировать Restart от того же Submit, который нажал rewarded. После результата очистить selection и выбрать доступное действие в следующий безопасный UI цикл; по завершении countdown снять selection. PointerHoldButton очищает held-input также при потере фокуса/отключении controls.
- ShowGameplay/HidePause не должны включать touch controls поверх Manual/Platform/Countdown pause. Блокировать запросы Pause/Resume в неподходящей фазе; внешние паузы всё равно учитываются.
- В текущем PointerHoldButton уже есть Release на PointerUp/PointerExit/OnDisable, но отдельного обработчика focus loss нет. Использовать отключение controls и централизованный сброс ввода основы; при необходимости дополнить `Assets/Scripts/Gameplay/PointerHoldButton.cs`, не полагаться на PointerUp после скрытия вкладки.
- Проверить desktop/mobile, горизонтальный/узкий экран, gamepad navigation, читаемость кириллицы и fallback шрифта. Основной UI сейчас английский; требуемая новая подпись русская, полную локализацию не включать в объём. При наличии локализации основы использовать её ключи.

Не добавлять второй Canvas/EventSystem/Player/PlatformManager. `MainMenuScene.unity`, Player.prefab и обычный Platform.prefab не требуют изменений по умолчанию; резервный экземпляр конфигурировать менеджером. Если понадобится отдельный prefab опоры, создать `Assets/Prefabs/ReviveSupport.prefab` как вариант обычного, без специальных responders, и явно включить его в проверку/ссылки.

## 8. Последовательность реализации и перечень файлов

| Шаг | Файлы / действия | Проверяемый результат |
|---|---|---|
| 0 | Foundation-Status, итог interstitial, свежие контракты и git diff | Владение передано; известны ограничения, модули и реальные API |
| 1 | Импортированный `Assets/PluginYourGames/Modules/RewardedAdv/**` только читать; проверить C#/jslib/Yandex | Записан точный порядок и сигнатуры callbacks, не угаданные по сайту |
| 2 | `Assets/Scripts/Services/Ads/IRewardedAdService.cs`, DTO рядом; существующий bootstrap; `Assets/Integrations/PluginYG/YGRewardedAdService.cs` | SDK boundary, single-flight, один completion, fallback без модуля |
| 3 | `Assets/Scripts/Gameplay/Revive/ReviveContracts.cs`, `ReviveSettings.cs`; PlatformManager/Behaviour/MovingPlatform | Полная заморозка, детерминированный план опоры и безопасный commit без reset |
| 4 | PlayerController, CameraFollow2D, DeathZoneFollower, GameManager, RuntimeSnapshot | Отдельная транзакция revive, сохранённое время/мир, лимит и ranking flags |
| 5 | UIManager, `Assets/Scenes/GameScene.unity`, при необходимости ReviveSettings.asset/ReviveSupport.prefab | Кнопка, состояния, отсчёт, ссылки и защита всех входов |
| 6 | Тесты ниже, Editor/WebGL сборка и черновик платформы | Протокол приёмки с фактическими pass/fail и ограничениями |

Не править файлы плагина ради механики. Если в SDK обнаружен дефект, отдельно описать минимальное исправление/версию и согласовать с владельцем основы. Не повторять импорт модулей и не менять настройки проекта скрытно. Окончательные новые пути могут объединяться с эквивалентами основы; перечень фактически изменённых файлов записать по окончании реализации в отдельный статус, не редактируя ревью/чужие планы.

## 9. Проверки при реализации

План содержит обязательные проверки механики; на подготовительном этапе они **не запускались**.

### EditMode: логика запросов и инварианты

Добавить `Assets/Tests/EditMode/RewardedReviveTests.cs` с fake IRewardedAdService/clock/pause/gateway и `RevivePlacementTests.cs` для геометрии. Использовать существующий tests asmdef; он не ссылается на Assembly-CSharp, поэтому прямые тесты YG-адаптера сюда не помещать. SDK-интеграцию проверять отдельным Editor harness вне этой сборки либо через интерфейс и Play Mode smoke.

| Сценарий | Ожидаемая проверка |
|---|---|
| 10 быстрых кликов/Submit/R | Один принятый запрос, ни одного Restart/scene load |
| Синхронный completion внутри TryShow | Guard уже установлен; один commit |
| Reward → close, дубликаты reward/close | До close игрок мёртв; после одна подготовка/countdown/commit |
| Close без reward, error/no-fill/unavailable/busy | GameOver, time/world неизменны, ReviveUsed=false |
| Чужой ID, старый request/run/scene generation | Никакого изменения текущей игры |
| Допустимый SDK порядок close → reward | Корректный settlement по проверенному контракту, без выдачи из close |
| Callback и onRewardAdv на один показ | Активен единственный канал выдачи; нет двойного revive |
| Reward без close/таймаут | Не начинается игра; таймер не снимает platform pause/занятость шлюза |
| Disable/destroy/scene unload/new run во время запроса | Поздний callback не трогает объект/новый забег; нет утечки подписок |
| Второй GameOver после revive | CanRequestRevive=false, SDK не вызывается |
| Неудачный просмотр, затем успешный повтор | Один успешный revive, первая ошибка лимит не тратит |
| Новый RestartRun/меню→новая игра | Новый run ID, лимит снова 1, старые callbacks не засчитываются |
| Не удалось commit после confirmed reward | GameOver, сохранённое локальное право, без повторной рекламы/двойной награды |
| Первая смерть + revive + вторая смерть | FirstLifeSurvivalTime неизменно; один результат первой жизни; основной best не улучшается второй жизнью |
| План опоры: offsets/scales, near bounds, vanished/all falling, нет пути | Валидная capsule/support/route либо bounded failure до показа |

Сохранить смысл существующих GameplayTests: один player/canvas/EventSystem, prefab pooling, default landing без collapse, fragile/spring/moving, Restart сбрасывает забег. Учитывать новые readiness/transition API основы: в тестах подставлять fake сервисы вместо обхода реальных guards. SkinServiceTests запускать как регрессию вместе с актуальными изменениями базы, не переписывать ради rewarded.

### PlayMode: физика, UI, lifecycle

Добавить `Assets/Tests/PlayMode/RewardedRevivePlayModeTests.cs` и `Assets/Tests/PlayMode/FallingPlatformsSurvival.Tests.PlayMode.asmdef` при отсутствии эквивалента (references: gameplay и TestAssemblies; никаких ссылок на UnityEditor в runtime-тестах).

- Смерть от DeathZone и повторного касания стартовой земли. После revive capsule вне trigger, опора существует, simulated включается, первый FixedUpdate не убивает игрока, следующий прыжок достижим. Ground-rule после revive сохраняется.
- В момент смерти есть Moving, Falling и Vanished платформы. За GameOver/рекламу/3 секунды countdown positions/velocities/timers/pool counts не дрейфуют; после resume движущаяся платформа не переносит игрока старым delta. Не оживляются исчезнувшие colliders.
- Поддержка не удаляется под стоящим игроком; после прыжка корректно освобождается. Несколько Restart не накапливают резервные объекты.
- При времени забега T после revive остаётся T, затем растёт только от активной симуляции; генератор/мир не ResetPlatforms, фон не ResetBG. Камера и зона не скачут на начало.
- Ручная пауза, focus loss, platform pause, реклама, countdown: проверить наложения и снятие в разном порядке. Закрытие рекламы не снимает чужую паузу. Возврат фокуса не делает GameplayStart в GameOver/countdown. Во время countdown blur сохраняет остаток, Manual Resume снимает лишь Manual.
- AudioListener/cursor/EventSystem возвращаются к итоговому состоянию основы; кнопки после no-reward работают. При нажатых touch/keyboard во время рекламы не происходит автоматического прыжка/движения после countdown.
- Ошибка и завершение callbacks после скрытия GameOverPanel, disable компонента, выгрузки сцены, отключённого domain reload: без MissingReferenceException/дублированных подписок.
- Rewarded не конфликтует с interstitial на Restart/Menu; нет двух параллельных объявлений и неожиданной рекламы сразу после revive.
- Сериализованные ссылки и внешний вид: реальные desktop/mobile скриншоты GameOver available/loading/error/used/countdown; кириллица, navigation и размер третьей кнопки.

### Editor/WebGL и реальная платформа

После освобождения редактора: дождаться компиляции, проверить текущую Console, выполнить актуальные EditMode/PlayMode suites; затем WebGL build с выбранной YandexGames конфигурацией основы и проверкой отсутствия missing references/JS symbols. Editor simulation проверить с успешным reward, early close, ошибкой и задержанным open. Если симулятор не даёт отдельный no-reward, это проверить fake-сервисом и в браузере, не считать успех симуляции достаточным.

Загрузить WebGL в черновик Яндекс Игр и провести фактические показы: завершённый просмотр → одно продолжение; закрытие до reward/ошибка/no-fill → GameOver; desktop/mobile focus loss; отмена/поздняя загрузка; переходы меню и повторный забег. Зафиксировать события с request/run IDs и время, не логировать персональные данные. Открытие рекламы не гарантировано даже при SDK-ready; UI должен корректно переживать отсутствие доступного показа.

## 10. Внешняя конфигурация и итоговая приёмка

- От основы требуются совместимый RewardedAdv, корректные define symbols/платформа, WebGL template и реальная готовность SDK. Проверить, что общая политика авто-паузы и EventSystem реализована именно для установленной версии.
- В кабинете Яндекс Игр нужен существующий game ID и доступ к черновику/тестовому размещению. В проекте не обнаружен подтверждённый рабочий ID; не выдумывать значение и не отмечать внешний тест пройденным без фактического запуска.
- `revive` — внутренний placement/reward ID приложения, не product ID покупки и не имя leaderboard. Документация вызова использует строковый ID; необходимость дополнительных настроек площадки уточнить по фактическому SDK/кабинету, не обещать отдельный рекламный блок без проверки.
- В конфигурации механики зафиксировать FirstLifeOnly как продуктовое допущение, countdown и запас безопасности. Внешний лидерборд/каталог покупок здесь не создавать. Согласовать подавление немедленного interstitial с ранее внедрённой общей политикой.
- Готовность механики подтверждается только: compile Editor/WebGL, успешными тестами лимита/однократности/lifetime/геометрии/пауз, корректной сценой и фактическим WebGL-показом в черновике. Недоступные внешние проверки перечислить отдельно со статусом «не проверено».

**Следующее действие:** после проверки готовности `Docs/PluginYG-Foundation-Status.md` и завершения interstitial продолжить реализацию по этому плану **в этом же чате**. Сейчас готов только план; кнопка, revive и адаптер RewardedAdv ещё не внедрены.
