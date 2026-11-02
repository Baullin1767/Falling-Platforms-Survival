# Независимый аудит черновиков адаптеров

20 октября 2026. Аудит выполнен read-only перед последовательным внедрением. Перечисленное относится к исходным НЕ завершённым черновикам; владельцы механик должны исправить и проверить.

1. Mechanics.js.txt отправлял через unityInstance/myGameInstance, но шаблон хранит **ygGameInstance** (Assets/WebGLTemplates/YandexGames/index.html). Без исправления результат не доставляется и lease покупки зависает. Проверить фактическую доставку callbacks в WebGL, отсутствие экземпляра не считать доставкой.
2. YGLeaderboardAdapter освобождал submitRequest по таймауту 12 секунд, хотя native getPlayerEntry/setScore ещё выполняется. Старый низкий результат может перезаписать более высокий новый. Нужны native single-flight/очередь или карантин до фактического terminal, не только фильтр request ID.
3. Рейтинг не инвалидировал outstanding load/submit при начале смены identity, JS после await использовал глобальный текущий SDK/player. Нужны generation+identity у каждого запроса и проверка identity непосредственно перед setScore. Фильтрация C# ответа после записи уже не предотвращает запись чужому аккаунту.
4. YGPurchasesAdapter выдавал GrantSkin/PurchaseDelivered до освобождения lease без finally. Исключение persistence/subscriber или native bridge может оставить gate занят. Гарантировать cleanup terminal, изолировать ошибки подписчиков, сохранить возможность восстановления receipt.
5. Параллельные LoadCatalog очищали общий available при любом ответе, в том числе старом error. Нужны coalescing/latest-generation и отдельная защита callback закрытого окна.
6. SkinForProduct должен проверять уникальность productId И skinId, null skins, наличие бесплатного fallback, соответствие premium/free. Разные товары с одним skin.id нельзя разрешать к оплате.

Постоянные покупки без consume соответствуют выбранной модели Yandex SDK. Исходный auto-consume путь PluginYG не использовать для этих продуктов.
