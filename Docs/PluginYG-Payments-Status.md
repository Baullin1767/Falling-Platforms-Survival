# Plugin YG — постоянные покупки: состояние

21 октября 2026, МСК. Unity 6000.5.10f1, PluginYG2 v2.007, Payments v1.02. Последовательный этап после Interstitial, Rewarded и Leaderboard. Новые чаты/агенты не запускались; сообщения другим чатам не отправлялись.

**Покупки реализованы.** Этот статус заменяет подготовительный статус `PluginYG-Payments-Plan.md`. Кабинет ещё не настроен, реальных платежей и публикации не было. Ниже отделены результаты локальных проверок от внешней приёмки.

## Поведение

- Согласованный каталог: `skin_gold` → skin ID `gold`, `skin_violet` → `violet`. Оба — постоянные цветовые варианты существующего анимированного персонажа. `default/red/blue/neon` остаются бесплатными. Монеты и отключение рекламы не добавлялись.
- `IntegrationSettings.ValidateSkinCatalog` проверяет уникальность product ID и skin ID, null/пустые/невалидные записи, бесплатный default, запрет productId у free и отсутствие productId у premium. При ошибке покупки выключены. Дубли товаров SDK также не превращаются в рабочий каталог.
- SkinService проверяет право при загрузке и прямом выборе индекса, не выбирает закрытый скин по подложенному saved ID/индексу. Владение хранится по skin ID в существующем общем профиле, а не в изменяемом ScriptableObject. Перестановка списка не меняет права. После покупки выбор явный.
- ShopWindow получает сервис из общего bootstrap, показывает loading/restoring, unavailable/retry, busy и checking. Закрытые товары имеют явный Buy/Locked; owned — Select/Selected. Повторная оплата блокируется и в UI, и в сервисе. Название, форматированная цена и валюта приходят из SDK; production-цен в игре нет. `17 TEST`/`23 TEST` существуют только в Editor smoke и снимках проверки.
- Каталог коалесцируется в один запрос восстановления. Refresh ждёт новый snapshot и обновляет цены в открытом окне. Старый reply не очищает новую доступность; callback старого открытия не изменяет текущее окно. Новое обращение во время Checking завершается Failed, не оставляя окно в бесконечном loading.
- Постоянный YGPurchasesAdapter живёт на `YG Foundation`, независимо от ShopWindow. Запросы и grant начинаются только после SDK/profile readiness. При запуске и после смены профиля автоматически восстанавливается множество постоянных прав. Потерянная облачная запись восстанавливается по сохранённой платформой квитанции.
- Восстановление receipts не требует работающего каталога/цен: ошибка getCatalog, пустой/дублированный/невалидный каталог запрещает новые покупки, но подтверждённые receipts всё равно восстанавливают права. Неизвестные receipts не уничтожаются. Временное отсутствие каталога не отнимает уже сохранённый скин.
- PlayerSkinPresenter на Player prefab применяет tint через SpriteRenderer.color. Animator продолжает Idle/Jump/Landing и замену кадров, flipX и физика сохранены. Цвет применяется при spawn, повторном использовании Player, выборе и загрузке профиля. Превью показывает тот же персонаж/цвет; бесплатным цветовым вариантам также назначены явные tint.

## Проверенный API и безопасный native bridge

Прочитаны `Payments_yg.cs`, `Payments_info.cs`, `Payments_yandexPlatform.cs`, `Payments_interface.cs`, `Payments.jslib`, `ConsumePurchasesYG.cs` и `Scripts/Editor/CopyCode/Payments_js.js` установленного Payments 1.02. Его события возвращают string product ID, не token. Vendor JS вызывает consumePurchase без ожидания гарантированной записи права, а BuyPayments передаёт ID по старой сигнатуре. Этот маршрут **не используется приложением**.

Новый `Purchases.js.txt` работает с тем же `ysdk`/`player`, выполняет `getPayments({signed:false})`, `purchase({id})`, `getPurchases`, `getCatalog`. Постоянные покупки без consume поддерживает [официальный Yandex SDK](https://yandex.ru/dev/games/doc/ru/sdk/sdk-purchases). Ни один путь нового моста не вызывает consumePurchase. Перед оплатой дополнительно проверяются существующие receipts, чтобы повторно не списать средства за уже купленное право.

Каждый request/reply имеет request ID, action, product, generation, identity и authorization. Проверяется привязка профиля Loading → Ready; обычное Profile.Changed от выбора/рекорда/выдачи не перепривязывает старый snapshot к новому аккаунту. Buy и обработка reply обновляют context непосредственно перед операцией. JS проверяет текущий SDK/player reference, authorization, getUniqueID и generation до вызовов, после await и непосредственно перед purchase. При внезапной смене SDK identity профиль инвалидируется и читается заново через существующую основу, как в Leaderboard.

JS доставляет terminal через **ygGameInstance.SendMessage('YG Foundation', 'PaymentsResponse', ...)**. Если instance недоступен, terminal остаётся в очереди до повторной доставки. Старые `Mechanics.js.txt`/`Plugins/Mechanics.jslib` удалены; непроверенный адаптер полностью заменён. Vendor-файлы и три предыдущих bridge не правились.

`YGPurchasesBuild` заменяет только функцию InitPayments в конечном HTML на совместимый startup с обработкой reject getPayments/getCatalog/getPurchases. Известное зависание вложенных Promise штатного InitPayments устранено. При несовместимом шаблоне сборка прекращается BuildFailedException. Postprocessor имеет отдельный порядок перед тремя предыдущими bridges и завершающим cloud guard; исходный шаблон/vendor не редактируется.

## Terminal cleanup и границы гарантий

- Покупка получает `Requests.TryAcquire` и отдельный `TrackTransport` до native вызова. Успех/ошибка/отмена освобождают оба guard в terminal finally, включая исключение grant/persistence/подписчика. Ошибки пользовательских наблюдателей изолируются. ProfileService.SaveCurrent позволяет повторить сохранение права, уже попавшего в память до ошибки persistence.
- Watchdog 45 секунд сообщает Checking и завершает ожидающих catalog consumers с ошибкой. Он **не освобождает** lease/transport и не выдаёт товар: время не доказывает закрытие платёжного окна. Новый платёж запрещён до настоящего tagged terminal и сверки receipts. Если native Promise не завершится никогда, платёж остаётся в карантине до новой страницы. Это сознательное ограничение, а не фиктивная отмена таймером.
- Rejected purchase не выдаёт товар; поскольку сетевой reject может быть неоднозначным, после terminal выполняется getPurchases. Только подтверждённый receipt может восстановить право. Late response старого аккаунта не выдаёт товар текущему.
- SaveProgress по-прежнему означает очередь записи, **не durable cloud commit**. Модель не уничтожает receipt и повторяет идемпотентное объединение прав при запуске. Нет обещания exactly-once платежей, атомарности cloud+payment, серверной проверки или защиты клиента от подмены. Конкурентные cloud-записи могут конфликтовать; новый getPurchases восстанавливает постоянные права. Правила возврата/отзыва товаров этим этапом не вводились.
- Editor-симуляция использует `YG2.purchases` и явно локальные receipts `FPS_EditorPermanentPurchases_<identity>`. Это не реальные SDK-покупки. Smoke сохраняет/восстанавливает профиль, receipts и временные настройки; тестовые цены не записывались в production settings.

## Изменённые файлы

Новые runtime:

- `Assets/Scripts/Platform/PurchasesSession.cs` — состояние, tagged DTO, single-flight, coalesced catalog, grant/restore и cleanup.
- `Assets/Scripts/Gameplay/PlayerSkinPresenter.cs` — tint анимированного игрока.
- `Assets/Integrations/PluginYG/Purchases.js.txt`, `Plugins/Purchases.jslib`, `Editor/YGPurchasesBuild.cs` — native SDK bridge и startup patch.

Изменённые runtime/данные:

- `Assets/Integrations/PluginYG/YGPurchasesAdapter.cs`, `YGFoundationBootstrap.cs` — адаптер и регистрация четвёртого сервиса.
- `Assets/Scripts/Platform/IntegrationSettings.cs`, `PlatformServices.cs` — mapping validator, дополнительные DTO валюты, повторяемое сохранение и изоляция observer errors.
- `Assets/Scripts/UI/Shop/SkinService.cs`, `ShopSkinItemView.cs`, `Assets/Scripts/UI/Windows/ShopWindow.cs` — владение, карточки и магазин.
- `Assets/Data/ScriptableObjects/SkinDatabase.asset`, `Assets/Prefabs/Player.prefab`, `Assets/Prefabs/UI/ShopWindow.prefab`, `ShopSkinItemView.prefab`, `Assets/Scenes/MainMenuScene.unity` — визуал и authored UI. Сохранены существующие связи окон/сцен; сняты конфликтующие shop RectTransform layout overrides. GameScene/физика/ads/revive/ranking runtime этим этапом не переделывались.

Проверки/авторинг:

- `Assets/Tests/EditMode/PurchasesTests.cs`, `Tools/VerifyYGPurchases.cjs`.
- `Assets/Integrations/PluginYG/Editor/YGPurchasesUIAuthoring.cs`, `YGPurchasesSmoke.cs`.
- `YGInterstitialSmoke.cs`, `YGLeaderboardSmoke.cs` — прежние assertions отсутствия покупок заменены ожиданием четвёртого сервиса.
- Соответствующие .meta созданы Unity; meta удалённых черновиков также удалены. Игровая asmdef не ссылается на Assembly-CSharp; using YG остаётся вне Assets/Scripts.

## Фактические проверки

1. Editor compilation после refresh/domain reload: Console **0 errors**. Начальный полный EditMode job `5b366faea00b4e5eb113bb39e69185eb`: **99/99**, 17.958 s. После добавления защиты пустого каталога и observer scope окончательный полный job **`99f272285763465a98802b5b52f76a42`: 101/101 passed**, 14.307 s. Это все прежние 80 и 21 новых платежных cases; assertions старых тестов не ослаблялись.
2. Новый набор покрывает locked saved/direct выбор, reorder, mapping defects, дубли SDK, восстановление без каталога/цены, coalescing/новую цену после Refresh, повторную доставку, timeout guards, нового consumer после Checking, отмену, ошибки persistence/подписчиков, поздние tags/identity и смену scope внутри профильного observer.
3. После последних production-изменений последовательно прошли **Rewarded, Leaderboard, Interstitial и Purchases Play Mode smoke**. Проверены прежние pause/audio/input/restart/menu/revive/first-life/ranking сценарии с четырьмя зарегистрированными сервисами и одним bootstrap. Console после прогонов: **0 errors**.
4. Payments smoke: покупка при ни разу не открытом магазине, повторный клик, отмена без grant и cleanup, потерянный cloud snapshot → восстановление по receipt, старый Ready профиль при новом SDK identity, tint через Animator Jump/restart/default, закрытое/повторное открытие UI, старый catalog reply, busy/error.
5. Дополнительный `RunUI` прошёл через настоящие кнопки `ShopSkinItemView.ActionButton`: **Buy → SDK Editor simulation → право violet → Select → selectedSkinId/превью → анимированный Player**. В Console есть отдельное `PASS UI E2E`. Первые быстрые ScreenCapture из unfocused GameView имели неполный repaint; их не использовали для визуальной приёмки. Стабильные кадры пересняты после подготовки GameView, без изменения production UI ради снимка.
6. Просмотрены composited `Logs/PaymentsChecks/shop-desktop.png` (1920×1080), `shop-portrait.png` (720×1280), `shop-payment-busy.png`, `shop-selected-violet.png` и `shop-unavailable.png`. Заголовок, шесть карточек, SDK test price, status/Retry/Close помещаются. Busy capture показывает настоящее состояние тестового платежа; selected portrait подтверждает право при недоступном каталоге. GameView возвращён к исходному index 3; runInBackground возвращён в false.
7. Native VM `VerifyYGPurchases.cjs`: PASS — purchase({id}), отсутствие consume, локализованная цена, owned-before-charge, fresh-page restore, catalog/receipts errors, startup rejects, native single-flight, identity/generation на await, поздняя доставка Unity и jslib. Реальные iframe/сеть площадки этим не проверяются.
8. `git diff --check` по runtime/UI/prefab/сценовым файлам этапа — без trailing whitespace после нормализации пустых YAML-значений только затронутых ассетов. Массового commit/отката не было.

## Окончательная совместная WebGL-сборка

- **`Builds/YGPurchases-WebGL/`**, абсолютный путь `D:/Unity/_Projects/Falling-Platforms-Survival/Builds/YGPurchases-WebGL/`. Это окончательный development-билд всех четырёх механик, не публикация и не релизный архив.
- Финальный job **`build-9b98a9f576`: succeeded**, **0 errors / 1 warning**, 128.60 MB, 4.196 s (повторная сборка с кешем), завершён **21 октября 2026 в 13:29:56 МСК**. BuildReport подтвердил `Development`, IL2CPP и WebGL.
- Первая полная сборка `build-9d75af3f84` также создала рабочий артефакт: 176.482 s, 128.60 MB, но записала **1 exception / 11 warnings**. Исключение — `IOException: Win32 IO returned 1224` при vendor `DefineSymbols.cs:232` → File.WriteAllText(ModulesListYG2.txt), временный Windows file lock. Это не ошибка C#/JS компиляции. Обновление vendor define/module list отдельно в idle успешно завершилось; повторная сборка без изменения production-кода дала 0 errors. Vendor-файл ради обхода не менялся. Первая попытка не выдаётся за сборку без ошибок.
- На **окончательном** `index.html` пять независимых команд завершились **PASS, exit code 0**: `VerifyYGFoundation.cjs`, `VerifyYGInterstitial.cjs`, `VerifyYGRewarded.cjs`, `VerifyYGLeaderboard.cjs`, `VerifyYGPurchases.cjs`. Purchases проверяет точное совпадение внедрённого JS с текущим source и замену InitPayments. Cloud guard и три предыдущих bridge сохранены. В финальном framework.js есть FPS_PurchasesContext/FPS_PurchasesRequest.
- Единственное предупреждение последнего BuildReport: `Main Object Name 'Bungee-Regular SDF' does not match filename 'Bungee SDF'`. Полная компиляция первой попытки дополнительно показала существующие obsolete FindFirstObjectByType/UIManager/Leaderboard и demo API, UAC1001 в vendor LBPlayerDataYG.Data и крупные TMP IL2CPP методы. Кеш повторного билда не означает исправления этих предупреждений.
- Побочный build-переключатель `ProjectSettings/UnityConnectSettings.asset` восстановлен в проверенное исходное состояние, итоговый diff файла пуст. Другие настройки кабинета/платформы не менялись. Сцена возвращена в GameScene, Play Mode выключен. Исторический Console exception сохранён в Editor.log и описан здесь; после фиксации фактов Console очищена для заключительной проверки idle.
- Заключительная Console: **0 errors**. Editor idle, is_compiling=false, test run/Play Mode выключены, GameScene открыта; проверены meta новых Assets и отсутствие ConsumePurchasesYG в игровых prefab/сценах.

## Кабинет и передача общего отчёта

Пользователь должен создать приложение/подключить платежи и тестовые покупки, включить облако и добавить **skin_gold** и **skin_violet** с желаемыми ценами/локализованными описаниями. Инструкция — `Docs/PluginYG-Yandex-Setup.md`. Отсутствие каталога приводит к честному unavailable, без фиктивной production-цены.

До публикации в настоящем черновике проверить оплату обоих товаров, отмену, сеть, reload после списания до «Хорошо», закрытый магазин, повторный запуск/другое устройство, гостя/авторизацию/смену аккаунта, облако и одновременную работу рекламы/таблицы/покупки. Постоянные квитанции не консумировать через demo-компоненты или vendor BuyPayments/ConsumePurchases. Реальные платные операции/публикация этим чатом не выполнялись.

Для родительского общего отчёта: механика и общая локальная регрессия завершены; внешняя проверка кабинета остаётся явно непроверенной. Сохранить документы предыдущих этапов как историю, а показатели окончательной совместной сборки брать из раздела «Окончательная совместная WebGL-сборка» этого статуса.
