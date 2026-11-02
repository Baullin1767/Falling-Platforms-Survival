# Plugin YG — Leaderboard + Authorization: состояние

21 октября 2026 (МСК). Unity 6000.5.10f1, PluginYG2 v2.007, Leaderboards v1.01, Authorization v1.023. Последовательный этап после Interstitial и Rewarded. Другие чаты/агенты не запускались и не уведомлялись.

**Механика реализована.** Проверки Editor, Play Mode и WebGL описаны ниже; настоящий SDK в кабинете Яндекс Игр ещё не проверен. Этот документ дополняет исторический `PluginYG-Leaderboard-Plan.md` и заменяет его подготовительный статус.

## Поведение

- Удалён `mockEntries`. Существующее окно меню загружает реальные данные через ILeaderboardService. Есть loading, успешный пустой ответ, error, Retry, гостевая подсказка, Sign in, личный best и статус его публикации. Ошибка SDK/сети/настройки не считается пустой таблицей.
- Техническое имя уже задано в существующем `Assets/Resources/PlatformIntegration.asset`: **survival_time_ms**, тип **numeric**, сортировка **по убыванию**, decimal offset **3**. Миллисекунды передаются как int, без time-конвертера. Создавать ещё один конфигурационный asset не понадобилось.
- `SurvivalScore` переводит секунды в миллисекунды через floor, ограничивает конечное положительное значение int.MaxValue до приведения; NaN/infinity/отрицательное дают 0 и не публикуются. Единый invariant formatter `12.345 s` используется строками таблицы, HUD, GameOver и личным best; минуты не оборачиваются. Максимум — `2147483.647 s`. Исходный float таймера сохранён: единицы хранения не обещают точности float до миллисекунды на многосуточных забегах.
- Persistent YGLeaderboardAdapter подписан на **GameManager.CompetitiveRunEnded**, включая смену сцен. Профильный best и очередь дают восстановление публикации после перезапуска. Событие приходит только на первой смерти; вторую смерть после revive адаптер не слушает через ShowGameOver/общий таймер. RunId не используется как глобальный идентификатор.
- До готовности SDK/профиля отправка запрещена. Результаты объединяются через max, включая первый поздний профиль; офлайн-улучшение своего аккаунта объединяется с загруженным best. Очереди разных identity изолированы. Гостевой результат не переносится автоматически другому аккаунту при входе.
- Лидерборд публикуется в PlatformServices только после инициализации и валидной привязки профиля. Компонент существует раньше для захвата первой жизни при задержанном SDK. Purchases по-прежнему не регистрируется.
- Обычное событие Profile.Changed от RecordBest/SelectSkin не может перепривязать старый snapshot к новому SDK identity. Привязка меняется только после наблюдаемого состояния Loading → Ready; при внезапной смене SDK аккаунта адаптер запрещает свои операции и вызывает существующие BeginProfileReload/LoadProgress. Явная авторизация использует только готовый сервис базы с его lease и перезагрузкой профиля.

## Нативный транспорт и подтверждение рекорда

Официальные `LB_yg.cs`/`LB_yandexPlatform.cs`, `UtilsLB.cs`, `Scripts/Editor/CopyCode/LB_js.js`, Authorization и Storage прочитаны. Штатная запись void не даёт подтверждения, чтение использует глобальный нетегированный callback, а JS не доставляет отдельный результат ошибки. Поэтому приложение использует отдельный мост к **тому же ysdk.leaderboards**, без переноса плагина, нового SDK instance или правок vendor-файлов.

Проверены актуальные [сигнатуры SDK](https://yandex.ru/dev/games/doc/ru/sdk/sdk-leaderboard) и [документация PluginYG](https://max-games.ru/plugin-yg/doc/lb/). В частности, тип описания находится в `description.score_format.type`, а не в использованном старым черновиком `description.type`.

- Каждый запрос/ответ содержит request ID, action, board, identity и generation. C# сверяет весь тег. Нативный код также проверяет generation, готовность, SDK/player reference, authorization и getUniqueID, включая проверку **непосредственно перед setScore после всех await**.
- Начальная синхронизация личного серверного best выполняется и при локальном best=0. Эта нулевая попытка читает own entry и никогда не вызывает setScore(0). Игрок вне top-10 также имеет отдельную сверку собственного результата.
- Перед каждой потенциальной записью читается getPlayerEntry. Только `LEADERBOARD_PLAYER_NOT_PRESENT` означает отсутствие строки; другие ошибки прекращают попытку. Более высокий либо равный серверный рекорд не заменяется меньшим.
- После успешного setScore выполняется повторный getPlayerEntry; успех подтверждается только значением ≥ отправленного. Void-вызов, начало Promise, timeout и устаревшее чтение не являются подтверждением. Более высокий remote best также записывается в текущий профиль через существующий RecordBest.
- Один запрос в полёте в C# и один в JS. C# timeout 45 секунд завершает ожидание UI с ошибкой, но **не освобождает native single-flight**. Новый высокий результат ждёт terminal старой записи. Поздний старый reply может освободить только свой запрос и не подтверждает новое поколение/другого игрока.
- Если Unity instance временно недоступен, JS сохраняет terminal и повторяет доставку через **ygGameInstance.SendMessage('YG Foundation', ...)**; отсутствие instance не считается доставкой. Некорректный/чужой ответ не снимает защиту.
- Нативные интервалы считаются по monotonic performance.now: минимум 1.05 секунды между любыми leaderboard-вызовами, 5.05 секунды между own-entry, 15.05 секунды между getEntries/описаниями. Валидированное описание кешируется на страницу. Это учитывает отдельные лимиты чтения, а не только setScore.
- Автоповторы записи ограничены тремя попытками с backoff; после исчерпания — статус «upload unconfirmed» и явный Refresh/Retry либо новое получение профиля/сеанс. Открытие окна может начать новую ограниченную серию. Каждому принятому consumer даётся terminal; при лимите 32 ожидающих чтения следующий получает Unavailable, а не теряется.

Рейтинговый запрос не открывает внешнее окно и не ставит игровую паузу. Общие guards, lifecycle, interstitial/rewarded bridges, SuppressAfterRewarded и облачный postprocessor сохранены.

## Окно и авторинг

Show/Hide/disable/destroy, смена сервиса и scope инвалидируют поколение UI. Поздний ответ закрытого окна, предшествующего открытия или аккаунта игнорируется. Повторный Show уже открытого окна и повторный Initialize не дублируют подписки/запросы. Auth callback также привязан к попытке текущего открытия. Диалог не открывается автоматически; отмена оставляет гостя, а загрузку запускает готовность профиля.

TMP nicknames выводятся с richText=false и ellipsis; пропущенные/анонимные имена получают нейтральный текст. Серверные ранги сохраняются, включая места вне top. Аватары не добавлялись.

Обновлены существующие LeaderboardWindow/LeaderboardItemView prefab, сохранён маршрут MainMenuController → WindowsManager. В окне authored Text со встроенным LegacyRuntime.ttf, Status/Guest/PersonalBest и две кнопки; runtime-генератора UI нет. Удалён конфликтующий root VerticalLayoutGroup, сохранена прокрутка Content. В MainMenuScene сняты только layout overrides трёх RectTransform (Title/LeaderboardScroll/CloseButton); ссылки/шрифты/остальные UI не сбрасывались. GameScene этим этапом не авторилась; её изменения предыдущего Rewarded сохранены.

## Файлы этапа

Новые:

- `Assets/Scripts/Platform/LeaderboardSession.cs` — формат, SDK-независимые запросы/ответы/status, очередь, single-flight и retry.
- `Assets/Integrations/PluginYG/Leaderboard.js.txt`, `Plugins/Leaderboard.jslib`, `Editor/YGLeaderboardBuild.cs` — tagged SDK bridge и отдельный postprocessor.
- `Assets/Integrations/PluginYG/Editor/YGLeaderboardUIAuthoring.cs`, `Editor/YGLeaderboardSmoke.cs` — явный авторинг и воспроизводимый smoke.
- `Assets/Tests/EditMode/LeaderboardTests.cs`, `Tools/VerifyYGLeaderboard.cjs`, этот документ; соответствующие .meta созданы Unity.

Изменены:

- `Assets/Integrations/PluginYG/YGLeaderboardAdapter.cs` — полностью заменён непроверенный черновик.
- `Assets/Integrations/PluginYG/YGFoundationBootstrap.cs` — добавление leaderboard component; покупки отсутствуют.
- `Assets/Scripts/Gameplay/GameManager.cs` — только использование безопасной SurvivalScore-конвертации первой жизни.
- `Assets/Scripts/Gameplay/UIManager.cs`, `Assets/Scripts/UI/Leaderboard/LeaderboardItemView.cs` — единый формат времени/безопасный ник.
- `Assets/Scripts/UI/Windows/LeaderboardWindow.cs`, `Assets/Prefabs/UI/LeaderboardWindow.prefab`, `Assets/Prefabs/UI/LeaderboardItemView.prefab`, `Assets/Scenes/MainMenuScene.unity` — окно и его существующий экземпляр.
- `Assets/Integrations/PluginYG/Editor/YGInterstitialSmoke.cs` — финальная проверка этапа теперь требует зарегистрированный YGLeaderboardAdapter и отсутствие Purchases вместо старого Leaderboard==null.

Игровая asmdef не ссылается на Assembly-CSharp, using YG остаётся в Integrations. Общий профиль/платёжные контракты, настройки рекламы, vendor модули и WebGL template не переделывались. Старый `Mechanics.js.txt` и `Plugins/Mechanics.jslib` **не устанавливаются этим этапом**: новый рейтинг использует свои FPS_LeaderboardContext/FPS_LeaderboardRequest. Черновые Payments и FPSNative остаются предметом следующего этапа, их не подключать копированием.

## Фактические проверки

- Editor compilation после Refresh/domain reload — 0 Console errors. Первая попытка compile до импорта нового файла дала CS0246 для ILeaderboardStatus; force AssetDatabase refresh импортировал файл и устранил ошибку, без обхода границы сборок.
- Первый полный EditMode job `28a4ba49e45341a6af40d310cd2c1cce`: 79/79. После исправления layout целевой job `b1d32513b53d47e583459a993e4b3a1d`: 21/21. После добавления проверки офлайн-слияния последний полный job **`39884b07883d48a090ea98b302ffc0be`: 80/80 passed**, 15.692 s. В том числе 22 новых leaderboard cases и все 58 предыдущих gameplay/foundation/skin/ads/rewarded. Последующая правка относится только к привязке профиля в адаптере; она отдельно проверена финальным Play Mode smoke и Editor/WebGL компиляцией, shared domain/UI/игровые файлы после полного набора не менялись.
- Leaderboard Play Mode smoke **PASS**, в том числе на окончательном adapter с profile identity binding: реальная регистрация и CompetitiveRunEnded, профильный best, Editor submission, меню/окно/retry/loading/empty/error, guest auth entry, старое открытие и старое scope, формат ms/безопасный ник, один bootstrap, отсутствие Purchases. Проверка старого Ready snapshot с новым SDK identity не разрешила публикацию.
- Дополнительно нажата настоящая SignInButton через готовую Authorization основы после гостевой перезагрузки: **authorized=True, Profile=Ready, Requests.IsBusy=False**, рейтинг возобновил синхронизацию. Это Editor auth simulation, не диалог площадки.
- Rewarded Play Mode smoke **PASS** после подключения leaderboard: реальная реклама-симуляция/gate, сохранённый run, физика/опора/прыжок, независимые паузы, первая жизнь и запрет второй записи после revive, reset/cancel/stale callbacks, moving freeze.
- Interstitial Play Mode smoke **PASS** после актуализации ожидаемой регистрации: initial reset, настоящие кнопки/двойной клик, pause/audio, success/error/late callback, keyboard R, Main Menu, singleton. Предыдущий прогон дошёл до старого stage assertion Leaderboard==null и не считается pass; runtime проверки до assertion не падали.
- Composited ScreenCapture UI просмотрены: `Logs/LeaderboardChecks/leaderboard-desktop.png` — 1920×1080; `leaderboard-portrait-guest.png` — 720×1280. Время, гостевая подсказка, Retry/Sign in/Close помещаются. Первый `leaderboard-ui.png` выявил конфликт layout и является промежуточным, не финальной визуальной приёмкой. Выбор GameView и runInBackground после QA восстановлены.
- `node Tools/VerifyYGLeaderboard.cjs` — PASS с exit code 0: metadata, max/equal/zero sync, network error против no-entry, readback confirmation, unresolved native write/busy, identity и generation перед write, чужой own-entry, guest, поздний load, интервалы чтения/записи, отложенная доставка Unity и jslib. Ранняя версия fixture имела необработанный reject до фактического старта held-read; fixture исправлена и окончательный прогон действительно ждёт старт native-вызова.
- Первая WebGL development сборка `build-b7af60c264`: succeeded, 64.692 s, 128.55 MB, 0 errors / 11 warnings. После неё усилена привязка профиля к identity; поэтому эта сборка не является окончательным артефактом.

- **Финальная WebGL development сборка `build-a121ecc73f`: succeeded**, `Builds/YGLeaderboard-WebGL`, **58.607 s, 128.55 MB, 0 errors / 10 warnings**, завершена **21 октября 2026 в 02:03:59 МСК**. IL2CPP output содержит awaitingProfile/profileAuthorized/profileIdentity и проверку привязки в актуальном Assembly-CSharp.cpp. Это development-артефакт, не релизный архив и не публикация на площадке.
- На **окончательном** `Builds/YGLeaderboard-WebGL/index.html` четыре отдельных команды вернули PASS и exit code 0: `VerifyYGLeaderboard.cjs`, `VerifyYGFoundation.cjs`, `VerifyYGInterstitial.cjs`, `VerifyYGRewarded.cjs`. Leaderboard проверка также сравнила внедрённый JS с source после нормализации переводов строк. Все четыре postprocessor работают совместно, cloud guard не перетёрт.
- В итоговом framework.js присутствуют FPS_LeaderboardContext/FPS_LeaderboardRequest, FPS_CloudLoadState/FPS_Authorize и оба рекламных dispatch. Предупреждения BuildReport: прежнее имя Bungee; obsolete FindFirstObjectByType в адаптере; obsolete demo API плагина; UAC1001 в vendor LBPlayerDataYG.Data; три сообщения IL2CPP о крупных TMP методах. Ошибок компиляции нет; предупреждения не выдаются за исправленные.
- Финальная Console — **0 errors**. Editor idle, is_compiling=false, GameScene открыта, Play Mode/test run выключены. `git diff --check` по изменённым runtime/UI/сценовым файлам — без trailing whitespace. Новые YAML-пустые значения после авторинга нормализованы; чужие файлы массово не переформатировались. Unity создала все meta новых Assets.
- Сборка переключила только `ProjectSettings/UnityConnectSettings.asset: m_Enabled` из 1 в 0; после подтверждения точного diff значение возвращено в 1. ProjectSettings в итоговый diff этапа не входят. Существующие редакторские simulation saves и пользовательские изменения не удалялись.

## Границы гарантии и настройка кабинета

1. **Кабинет не создан; реальная серверная запись, guest/auth и сеть на площадке не проверены.** Создать таблицу `survival_time_ms`: numeric, descending, decimal offset 3, отображаемое название с пояснением «время первой жизни, секунды». Проверить 12345 → 12.345 секунды, больший/меньший результат, собственное место вне top и перезапуск браузера. Неверный/отсутствующий ID в кабинете даст честный Error и ограниченные retry, а не mock.
2. Read-before-write и single-flight защищают от меньшего результата внутри клиента и от уже прочитанного большего remote best. SDK не предоставляет здесь compare-and-set: два одновременно играющих устройства всё ещё могут соревноваться между чтением и записью. Обещания глобальной атомарности max нет. Начатый нативный setScore нельзя отменить постфактум; после смены scope его reply не применяется.
3. Если native Promise навсегда не завершился, timeout не делает вид, что запись отменена. Рейтинговая очередь остаётся в quarantine до terminal/новой страницы; игра, меню и реклама продолжают работать. Retry показывает ошибку вместо бесконечного loading.
4. Pending восстанавливается из best текущего общего профиля, но штатный SaveProgress не подтверждает durable cloud commit. Результат, полученный до готовности/при полной недоступности профиля, до успешного объединения хранится в памяти. Закрытие страницы раньше доступного сохранения не гарантирует его восстановление.
5. Editor хранит собственную явно обозначенную симуляцию score и при наличии использует matching listLBSim. Она не доказывает доступ к таблице/успешную запись в Яндекс Играх. В production вымышленных строк нет.

## Передача Purchases

**Этап готов к последовательной передаче Purchases**, затем общей приёмке. Purchases здесь не реализованы и не зарегистрированы. Настройки `skin_gold`/`skin_violet`, владение, цены/валюта, restore/token/no-consume и публичный каталог остаются ответственностью следующего владельца.

Сохранить profile Loading/Ready и identity binding, общий Requests.TryAcquire/TrackTransport для внешних окон, оба ads bridges/cooldown и cloud guard. Новый платежный processor должен сосуществовать со всеми четырьмя текущими postprocessors; проверять **окончательный** HTML всеми четырьмя скриптами перед добавлением пятого. Не брать `FPSNative.send` из старого Mechanics.js без исправления ygGameInstance и доставки, не регистрировать черновик YGPurchasesAdapter без аудита.

Пользовательские изменения сохранены; массового commit/отката и правок чужих документов не было.
