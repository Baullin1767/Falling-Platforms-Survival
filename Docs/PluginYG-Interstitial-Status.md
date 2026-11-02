# Plugin YG2 — Interstitial: фактическое состояние

Реализация и сборка: 20 октября 2026. Завершающая проверка: 21 октября 2026. Unity 6000.5.10f1, база YG2 v2.007, официальный InterstitialAdv v1.02.

**Этап Interstitial завершён для последовательной передачи в Rewarded:** Editor/Play Mode и WebGL-сборка проверены; реальная реклама на площадке ещё не проверена. Пройденные игровые тесты 21 октября повторно не запускались: изменены только этот отчёт и возвращён побочный флаг Unity Connect, код механики после сборки не менялся.

## Результат

Реализована реклама при Restart/Main Menu после GameOver. Начальный Start, обычный сброс забега и переход из паузы активного забега рекламу не запрашивают. Кнопки обеих панелей, Submit/R и GoMainMenu используют один шлюз GameManager. Низкоуровневый RestartRun сохранён для первого запуска и программного reset; пользовательские listeners на него больше не подписаны.

Первое действие фиксирует цель перехода, выключает обе пары кнопок и конкурирующие действия; второй Restart/Menu не меняет принятую цель. Commit выполняется после завершения callback-стека и входного кадра. Результат Failed/Unavailable/no-fill, отсутствие SDK и cooldown продолжают переход. Поздние callbacks и callbacks отключённого/уничтоженного владельца не повторяют Restart/LoadScene. OnDisable возвращает интерактивность UI и инвалидирует continuation.

Профиль и фиксация результата первой жизни остались ответственностью основы/GameManager.HandlePlayerDeath. Механики revive, рейтинга и покупок этим этапом не реализованы. Регистрация YGLeaderboardAdapter/YGPurchasesAdapter отключена. PlatformServices.Rewarded не регистрируется: начатая в черновике rewarded-часть YGAdsAdapter удалена до её полноценного последовательного внедрения. Сами черновики остальных адаптеров/Mechanics.js.txt не редактировались.

## Транспорт, cooldown и пауза

- Официальный v1.02 InterstitialAdvShow возвращает void, имеет ранние return без close, а глобальные Open/Close/Error не несут ID. ErrorInterAdv не очищает native state. Поэтому приложение использует небольшой отдельный мост к **тому же ysdk.adv.showFullscreenAdv**, уже инициализированному Plugin YG. База и vendor-исходники не изменялись. Штатный YG2.InterstitialAdvShow приложением для этих переходов не вызывается.
- WebGL callback несёт request ID и state=open/close/error; JS отбрасывает повторные terminal/open-after-terminal. C# InterstitialSession дополнительно проверяет ID/terminal. Старый close не меняет vendor cooldown: SetTimerInterAdv вызывается только после принятого session.Closed. Нативный мост не передаёт персональные данные.
- Editor имитирует исходы с настоящими loadAdv/durationAdv/testFailAds/enableInterAdv, без дефекта vendor-симуляции «сначала error, потом всё равно open». Это собственная имитация адаптера, а не доказательство реального SDK-показа. No-fill/сломанную доставку callbacks проверяют fake/JS-тесты.
- Конфигурация из существующего PlatformIntegration: interstitialEnabled=true, первая задержка 60 секунд и интервал 60 секунд. Дополнительно учитывается проверенный таймер модуля YG2.isTimerAdvCompleted. Локальный cooldown относится к попыткам; успешный close продлевает его от конца показа. Смена сцены/Restart его не сбрасывают. Ожидание SDK/cooldown ради отложенной рекламы отсутствует.
- Watchdog: 2 секунды без open, 120 секунд после open, realtime/unscaled. По timeout continuation завершается один раз, сервис interstitial помещается в quarantine до конца сеанса. Таймаут не является подтверждением закрытия native окна и не вызывает PauseGame(false).
- Новая причина PauseReason.AdOverlay принадлежит только этому транспорту. После timeout открытая реклама сохраняет эту причину; поздний open также ставит её, поздний terminal снимает. Platform/Focus/NativeFocus/Manual не снимаются рекламным кодом. Начальная реклама платформы по-прежнему обрабатывается основой через onPauseGame независимо от нашего request ID.
- Общий ExternalRequestGate получил **HasInFlightTransport** и **TrackTransport()**. После успешного TryAcquire адаптер получает отдельный transport guard; он живёт до реального terminal, даже если watchdog освободил обычный lease. При этом IsBusy=false разрешает навигацию, но TryAcquire отклоняет новые внешние запросы (rewarded/auth/purchase и т. п.). Поздний native terminal снимает guard, не повторяя continuation. Если terminal никогда не приходит, новые внешние операции остаются недоступны до нового сеанса; меню и перезапуск работают. Disposal guard идемпотентен.
- Только bootstrap основы применяет Time.timeScale/AudioListener/курсор и Gameplay API. PlayerController перестал принимать/накапливать touch/keyboard jump во время общей паузы, очищает buffered input и пропускает физический шаг при активной причине паузы. Это устраняет самопроизвольный прыжок после закрытия окна.
- Native bridge возвращает canvas focus через FocusGame/SetVisibility только после terminal, при видимом документе, реальном document.hasFocus() и снятой SDK isPausedGame. Если close пришёл до SDK resume, ждёт game_api_resume; также слушает window focus/visibilitychange. Не вызывает ResumeCallback принудительно и не забирает фокус у скрытой вкладки. Проверены разные порядки в JS; поведение браузера/iframe на площадке ещё требует проверки.

## Файлы этого этапа

Изменены существующие:

- `Assets/Scripts/Gameplay/GameManager.cs` — единый pending переход, клавиатурный путь, защита continuation/lifecycle.
- `Assets/Scripts/Gameplay/UIManager.cs` — новые привязки Restart, pending интерактивность, touch controls не включаются в GameOver при HidePause.
- `Assets/Scripts/Gameplay/PlayerController.cs` — блокировка/очистка ввода при общей паузе.
- `Assets/Scripts/Platform/PlatformServices.cs` — AdOverlay и независимый transport guard в существующем Requests.
- `Assets/Integrations/PluginYG/YGFoundationBootstrap.cs` — только AdsAdapter, без преждевременной регистрации рейтинга/покупок.

Добавлены/доведены черновики:

- `Assets/Scripts/Platform/InterstitialSession.cs` — SDK-независимый владелец cooldown, deadline, ID, lease, guard и callback.
- `Assets/Integrations/PluginYG/YGAdsAdapter.cs` — теперь только IAdsService; интеграция с модулем и Editor/WebGL транспортом.
- `Assets/Integrations/PluginYG/Interstitial.js.txt`, `Plugins/Interstitial.jslib` — tagged native bridge.
- `Assets/Integrations/PluginYG/Editor/YGInterstitialBuild.cs` — внедряет мост в итоговый index.html до завершающей защиты облака; при несовместимом шаблоне сборка падает явно. Шаблон Assets/WebGLTemplates не редактируется.
- `Assets/Integrations/PluginYG/Editor/YGInterstitialSmoke.cs` — воспроизводимый Editor-only Play Mode smoke, восстанавливающий временные настройки и тестовую клавиатуру.
- `Assets/Tests/EditMode/InterstitialTests.cs` — 15 новых проверок.
- `Tools/VerifyYGInterstitial.cjs` — проверка source/сгенерированного HTML, настоящего callback-кода и focus lifecycle.
- Этот документ. Unity создала .meta новых файлов Assets.

Сцены, prefab, vendor-плагин и настройки проекта этим этапом не редактировались. Чужие документы не менялись. Существующие пользовательские изменения сохранены; общий commit/откат не выполнялся.

## Фактические проверки

1. Editor-компиляция текущих скриптов завершена, Console перед тестами — 0 ошибок. Найденная CS1503 в новом тесте (OpenSceneMode вместо NewSceneMode) исправлена. Новый lifecycle-тест переведён с запрещённого Unity SendMessage в EditMode на явный вызов lifecycle через reflection; проверка поведения сохранена.
2. Фокусированный job `94b2990037b74a5ca6121b6072e2bcac`: **24/24 passed** — interstitial + FoundationTests + SkinServiceTests. После финальной правки OnDisable полный job ниже также подтвердил рекламные проверки.
3. Финальный полный EditMode job `9f302031e69d4769864c5e719b3ba70b`: **38 всего, 34 passed, 4 failed**, 10.365 s. Все **15 interstitial** и **9 foundation/skin** прошли. Четыре падения точно совпадают с отчётом основы:
   - MovingPlatform_MovesHorizontallyAndReportsDelta: x=0;
   - MovingPlatform_UsesRailWayLengthAsTravelBounds: x=0 вместо 1.5;
   - PlatformManager_HasConfiguredSpecialPlatformPrefabsAndWeights: fragilePlatformPrefab=null;
   - PlatformManagerResetPlatforms_UsesPrefabPool: spawn.y=-2.5760181 вместо >-2.
   Assertions исходных тестов не ослаблялись; эти файлы/игровые системы не изменялись. Полный набор не объявляется зелёным.
4. Финальный Play Mode smoke через MCP: **PASS** — initial reset, настоящая кнопка Restart, повторный клик и конкурирующий Main Menu, timeScale=0/AudioListener.pause, success, error без close, late callback и неизменный vendor cooldown, инъекция события клавиши R через Input System, возврат в MainMenuScene, GameplayStop, единственный bootstrap и отсутствие незавершённых сервисов. После smoke Console — **0 errors**. Play Mode выключен; исходная GameScene восстановилась без сохранения сценовых изменений.
5. Для smoke unfocused Editor временно исполнял кадры через Application.runInBackground=true. Тестовая клавиатура использовала IgnoreFocus/AllDeviceInputAlwaysGoesToGameView; эти временные настройки восстановлены в finally, тестовое устройство удалено. Первые попытки без подготовки YG-фокуса/Game View input routing не являлись успешными проверками; после исправления окружения финальный smoke прошёл. Runtime runInBackground возвращён в false перед выходом.
6. `node Tools/VerifyYGInterstitial.cjs` — **PASS**: success/no-fill/error/throw/unavailable/busy, повторные и поздние callbacks, close до SDK resume, скрытая вкладка, отсутствие фокуса, последующий focus и однократное восстановление.
7. `git diff --check` для затронутых игровых файлов/контрактов — без ошибок пробелов. Git status по Assets/Scenes и ProjectSettings после smoke — пустой.
8. **WebGL development build `build-b133f97f22`: succeeded**, `Builds/YGInterstitial-WebGL`, **192.790 s, 128.2 MB, 0 errors, 38 warnings**. Завершён 20 октября 2026 в **20:00:29 МСК**. Факт подтверждён сохранённым результатом MCP manage_build/status и сообщением `[MCP Build] Build succeeded` в Editor.log. Сборка включает последние изменения GameManager/PlayerController/InterstitialSession/адаптера и tagged JS (исходники старше итогового HTML); повторная сборка не требовалась. Это development-артефакт, не релизный архив.
9. Завершающая проверка 21 октября: `node Tools/VerifyYGInterstitial.cjs Builds/YGInterstitial-WebGL/index.html` — **PASS**, включая callbacks и восстановление фокуса; `node Tools/VerifyYGFoundation.cjs Builds/YGInterstitial-WebGL/index.html` — **PASS**, семь облачных сценариев, jslib flag и завершение авторизации. Проверен фактический сгенерированный HTML, содержащий оба postprocessor-изменения. Эти проверки не запускают настоящий SDK на площадке.
10. На завершающей проверке MCP editor/state: **idle**, is_compiling=false, is_domain_reload_pending=false, is_updating=false, ready_for_tools=true; **GameScene**, Play Mode/test run выключены. Console read_console(errors) — **0**. external_changes_dirty=true присутствует в snapshot; активного refresh/компиляции нет. В старом Editor.log после успешной сборки есть запросы Unity Connect с HTTP 401; это не ошибка WebGL-сборки и не результат SDK-теста.
11. Сборка поменяла только `ProjectSettings/UnityConnectSettings.asset: m_Enabled` с 1 на 0. До запуска сборки diff этого файла отсутствовал; побочное переключение возвращено в 1. Изменений сцен/ProjectSettings в итоговом diff этапа нет. Предупреждения сборки и исходные игровые дефекты не объявляются устранёнными.

## Ограничения и передача следующему этапу Rewarded

**Реальная реклама в настроенном черновике Яндекс Игр не проверена.** Cabinet пока не настроен. До публикации проверить настоящий fill/no-fill/error, мобильный/desktop ввод, focus/blur, закрытие до/после SDK resume и автоматическую стартовую рекламу. Watchdog не может отменить показ SDK: фактическое позднее открытие после timeout возможно; оно ставит внешнюю паузу, но нарушение допустимой задержки показа остаётся дефектом приёмки, а не считается исправленным таймаутом.

Фокус сознательно не форсируется при document.hasFocus=false: на реальной странице проверить, что браузер/SDK возвращает window focus без лишнего клика. При расхождении с iframe lifecycle исправлять мост на основании воспроизводимого SDK-теста, сохраняя защиту скрытой вкладки и авторитет SDK pause.

Следующему владельцу:

1. Зарегистрировать отдельный IRewardedService в существующем bootstrap/AdsAdapter только после реализации и тестов. Не возвращать прежний непроверенный reward-код механическим копированием.
2. Использовать PlatformServices.Requests.TryAcquire и независимый TrackTransport guard. Не ориентироваться только на YG2.nowAdsShow: он описывает штатные vendor-вызовы, а наше окно дополнительно контролируется Requests/AdOverlay. Навигация проверяет IsBusy; новые native окна проверяют TryAcquire, который также учитывает HasInFlightTransport.
3. Не освобождать rewarded lease/transport на раннем reward: reward и native terminal — отдельные события. Не очищать чужой AdOverlay/Platform; gateway не допускает параллельных native запросов даже после interstitial timeout.
4. **Дополнительный cooldown interstitial после rewarded ещё не подключён**, поскольку rewarded здесь отсутствует. Перед его регистрацией добавить в InterstitialSession/AdsService явное продление eligibleAt и вызвать на подтверждённом rewarded close/reward по выбранной политике. Не сбрасывать таймер ради получения показа. В текущем этапе общий cooldown гарантирован для обоих направлений Restart/Menu и между сценами.
5. Штатный SkipNextInterAdCall не управляет отдельным native bridge. Если после revive/отказа от рекламы нужна политика «пропустить следующий interstitial», реализовать её в общем сервисе приложения, не надеяться на vendor skip-флаг.
6. Оставить выбор Restart/Menu точкой финального отказа от revive; не показывать interstitial при открытии предложения revive. Убедиться, что новая reward-кнопка блокируется при GameManager.IsTransitionPending и не позволяет задним числом продолжить уже финализированный забег.
7. Не подключать рейтинг/покупки раньше их последовательных этапов. Сохранить cloud guard в YGFoundationBuild; новые build processors должны работать совместно на окончательном HTML. Проверять оба JS-скрипта по **фактически сгенерированному** index.html.

Остаются исходные четыре игровых дефекта и предупреждения шрифтов/metas из отчёта основы. Этот этап не объявляет проект готовым к релизу или всей монетизации.

**Следующий шаг:** последовательно внедрить Rewarded в соответствующем существующем чате, используя проверенный Requests/TrackTransport и сохраняя interstitial. Обязательно добавить продление его cooldown после rewarded (пункт 4 передачи), затем выполнить проверки совместной работы. Другие чаты этим этапом не запускались.
